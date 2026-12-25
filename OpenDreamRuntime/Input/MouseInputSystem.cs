using System.Text;
using OpenDreamRuntime.Map;
using OpenDreamRuntime.Objects;
using OpenDreamRuntime.Objects.Types;
using OpenDreamShared.Dream;
using OpenDreamShared.Input;
using OpenDreamShared.Rendering;

namespace OpenDreamRuntime.Input;

internal sealed partial class MouseInputSystem : SharedMouseInputSystem {
    [Dependency] private AtomManager _atomManager = default!;
    [Dependency] private DreamManager _dreamManager = default!;
    [Dependency] private DreamRefManager _refManager = default!;
    [Dependency] private IDreamMapManager _mapManager = default!;

    public override void Initialize() {
        base.Initialize();

        SubscribeNetworkEvent<AtomPressedEvent>(OnAtomPressed);
        SubscribeNetworkEvent<AtomClickedEvent>(OnAtomClicked);
        SubscribeNetworkEvent<AtomDraggedEvent>(OnAtomDragged);
        SubscribeNetworkEvent<StatMouseEvent>(OnStatMouse);
        SubscribeNetworkEvent<MouseEnteredEvent>(OnMouseEntered);
        SubscribeNetworkEvent<MouseExitedEvent>(OnMouseExited);
        SubscribeNetworkEvent<MouseMoveEvent>(OnMouseMove);
        SubscribeNetworkEvent<MouseWheelEvent>(OnMouseWheel);
    }

    private void OnAtomPressed(AtomPressedEvent e, EntitySessionEventArgs sessionEvent) {
        if (!_dreamManager.TryGetConnectionBySession(sessionEvent.SenderSession, out var connection))
            return;
        if (_dreamManager.GetFromClientReference(connection, e.Atom) is not DreamObjectAtom atom)
            return;

        if (_atomManager.GetEnabledMouseEvents(atom).HasFlag(AtomMouseEvents.Down))
            CallMouseProc(connection, "MouseDown", atom, GetLocation(atom), e.ControlId, ConstructClickParams(e.Params));

        // As in BYOND, a double-click counts from the second press. Its MouseUp() and Click() are yet to come.
        if (e.DoubleClick && !atom.Deleted)
            CallMouseProc(connection, "DblClick", atom, GetLocation(atom), e.ControlId, ConstructClickParams(e.Params));
    }

    private static void CallMouseProc(DreamConnection connection, string procName, DreamObjectAtom atom, DreamValue location, string controlId, string clickParams) {
        connection.Client?.SpawnProc(procName, usr: connection.Mob,
            new DreamValue(atom),
            location,
            new DreamValue(controlId),
            new DreamValue(clickParams)).Dispose();
    }

    /// <summary>
    /// Calls MouseUp(), which comes before the Click() or MouseDrop() and goes to what is under the mouse by then.
    /// That may be nothing: /client/MouseUp() always follows /client/MouseDown().
    /// </summary>
    private void HandleMouseUp(DreamConnection connection, MouseOver release) {
        var atom = GetAtom(connection, release);
        if (atom != null && !_atomManager.GetEnabledMouseEvents(atom).HasFlag(AtomMouseEvents.Up))
            return;

        connection.Client?.SpawnProc("MouseUp", usr: connection.Mob,
            new DreamValue(atom),
            GetLocation(atom),
            GetControl(release),
            new DreamValue(ConstructClickParams(release))).Dispose();
    }

    private void OnAtomClicked(AtomClickedEvent e, EntitySessionEventArgs sessionEvent) {
        if (!_dreamManager.TryGetConnectionBySession(sessionEvent.SenderSession, out var connection))
            return;
        var atom = _dreamManager.GetFromClientReference(connection, e.ClickedAtom) as DreamObjectAtom;

        // The MouseDown() may have made the atom let the mouse through. The mouse was dragged over something else then.
        if (atom != null && e.Moved && e.Release.ControlId != null && !CatchesMouse(connection, e.ClickedAtom)) {
            HandleMouseDrag(connection, atom, e.Release.ControlId, e.Release);
            HandleMouseDrop(connection, e.ClickedAtom, e.Release.ControlId, e.Release);
            return;
        }

        HandleMouseUp(connection, GetOverNow(connection, e.Release));
        if (atom is { Deleted: false })
            CallMouseProc(connection, "Click", atom, GetLocation(atom), e.ControlId, ConstructClickParams(e.Params));
    }

    private void OnAtomDragged(AtomDraggedEvent e, EntitySessionEventArgs sessionEvent) {
        if (!_dreamManager.TryGetConnectionBySession(sessionEvent.SenderSession, out var connection))
            return;

        if (e.Dropped)
            HandleMouseDrop(connection, e.SrcAtom, e.SrcControlId, e.Over);
        else if (_dreamManager.GetFromClientReference(connection, e.SrcAtom) is DreamObjectAtom src)
            HandleMouseDrag(connection, src, e.SrcControlId, e.Over);
    }

    private void HandleMouseDrag(DreamConnection connection, DreamObjectAtom src, string srcControlId, MouseOver mouseOver) {
        if (_atomManager.GetEnabledMouseEvents(src).HasFlag(AtomMouseEvents.Drag))
            HandleDrag(connection, "MouseDrag", src, srcControlId, GetOverNow(connection, mouseOver));
    }

    private void HandleMouseDrop(DreamConnection connection, ClientObjectReference srcAtom, string srcControlId, MouseOver release) {
        release = GetOverNow(connection, release);
        HandleMouseUp(connection, release);
        if (_dreamManager.GetFromClientReference(connection, srcAtom) is DreamObjectAtom src)
            HandleDrag(connection, "MouseDrop", src, srcControlId, release);
    }

    private void HandleDrag(DreamConnection connection, string procName, DreamObjectAtom src, string srcControlId, MouseOver mouseOver) {
        var over = GetAtom(connection, mouseOver);

        connection.Client?.SpawnProc(procName, usr: connection.Mob,
            new DreamValue(src),
            new DreamValue(over),
            GetLocation(src), // TODO: Location can be a skin element
            GetLocation(over),
            new DreamValue(srcControlId),
            GetControl(mouseOver),
            new DreamValue(ConstructClickParams(mouseOver))).Dispose();
    }

    /// <summary>
    /// What the mouse is over by now. The client may not know yet that the atom under it was hidden or deleted, or that a
    /// screen object there catches the mouse now, such as by the MouseDown() that its click or drag began with.
    /// </summary>
    private MouseOver GetOverNow(DreamConnection connection, MouseOver over) {
        if (over.Stack == null)
            return over;

        foreach (var found in over.Stack.AsSpan(0, Math.Min(over.Stack.Length, MaxStackSize))) {
            // The client can't tell which pixels of a hidden one would catch the mouse. With mouse_opacity = 2 they all do.
            if (!CatchesMouse(connection, found.Atom, onlyOpaque: found.LetsMouseThrough))
                continue;

            var seen = over.Params;
            var clickParams = new ClickParams(seen.ScreenLoc, seen.Right, seen.Middle, seen.Shift, seen.Ctrl, seen.Alt, found.IconX, found.IconY);
            return new MouseOver(found.Atom, over.ControlId, clickParams);
        }

        return over;
    }

    /// <summary>
    /// Whether an atom can be under a client's mouse
    /// </summary>
    /// <param name="onlyOpaque">Only if all of it catches the mouse</param>
    private bool CatchesMouse(DreamConnection connection, ClientObjectReference reference, bool onlyOpaque = false) {
        if (_dreamManager.GetFromClientReference(connection, reference) is not DreamObjectAtom atom ||
            !_atomManager.TryGetAppearance(atom, out var appearance))
            return false;

        var seeInvisibility = TryComp(connection.Mob?.Entity, out DreamMobSightComponent? sight) ? sight.SeeInvisibility : sbyte.MaxValue;
        var catches = onlyOpaque ? appearance.MouseOpacity == MouseOpacity.Opaque : appearance.MouseOpacity != MouseOpacity.Transparent;
        return catches && appearance.Invisibility <= seeInvisibility;
    }

    private DreamObjectAtom? GetAtom(DreamConnection connection, MouseOver over) {
        return over.Atom != null
            ? _dreamManager.GetFromClientReference(connection, over.Atom.Value) as DreamObjectAtom
            : null;
    }

    private static DreamValue GetControl(MouseOver over) {
        return over.ControlId != null ? new(over.ControlId) : DreamValue.Null;
    }

    /// <summary>
    /// The location argument of the mouse procs: the atom's turf, or null for a screen object
    /// </summary>
    private DreamValue GetLocation(DreamObjectAtom? atom) {
        if (atom == null)
            return DreamValue.Null;

        var position = _atomManager.GetAtomPosition(atom);
        _mapManager.TryGetTurfAt((position.X, position.Y), position.Z, out var turf);
        return new(turf);
    }

    private void OnStatMouse(StatMouseEvent e, EntitySessionEventArgs sessionEvent) {
        using var value = _refManager.LocateRef(e.AtomRef);
        if (!value.TryGetValueAsDreamObject<DreamObjectAtom>(out var atom))
            return;

        if (!_dreamManager.TryGetConnectionBySession(sessionEvent.SenderSession, out var connection))
            return;
        var enabled = _atomManager.GetEnabledMouseEvents(atom);
        var clickParams = ConstructClickParams(e.Params, false, false);

        if (e.Action is StatMouseAction.Press or StatMouseAction.DoubleClick) {
            if (enabled.HasFlag(AtomMouseEvents.Down))
                Call("MouseDown");
            if (e.Action == StatMouseAction.DoubleClick)
                Call("DblClick");
        } else {
            if (enabled.HasFlag(AtomMouseEvents.Up))
                Call("MouseUp");
            if (e.Action == StatMouseAction.Click)
                Call("Click");
        }

        void Call(string procName) {
            if (!atom.Deleted)
                CallMouseProc(connection, procName, atom, new DreamValue(e.Panel), e.ControlId, clickParams);
        }
    }

    private void OnMouseEntered(MouseEnteredEvent e, EntitySessionEventArgs sessionEvent) {
        if (!_dreamManager.TryGetConnectionBySession(sessionEvent.SenderSession, out var connection))
            return;
        var atom = _dreamManager.GetFromClientReference(connection, e.Atom);
        if (atom is not DreamObjectAtom)
            return;
        if (!_atomManager.GetEnabledMouseEvents(atom).HasFlag(AtomMouseEvents.Enter))
            return;

        using var loc = atom.GetVariable("loc");
        atom.SpawnProc("MouseEntered", usr: connection.Mob,
            loc,
            DreamValue.Null,
            new DreamValue(ConstructClickParams(e.Params))).Dispose();
    }

    private void OnMouseExited(MouseExitedEvent e, EntitySessionEventArgs sessionEvent) {
        if (!_dreamManager.TryGetConnectionBySession(sessionEvent.SenderSession, out var connection))
            return;
        var atom = _dreamManager.GetFromClientReference(connection, e.Atom);
        if (atom is not DreamObjectAtom)
            return;
        if (!_atomManager.GetEnabledMouseEvents(atom).HasFlag(AtomMouseEvents.Exit))
            return;

        using var loc = atom.GetVariable("loc");
        atom.SpawnProc("MouseExited", usr: connection.Mob,
            loc,
            DreamValue.Null,
            new DreamValue(ConstructClickParams(e.Params))).Dispose();
    }

    private void OnMouseMove(MouseMoveEvent e, EntitySessionEventArgs sessionEvent) {
        if (!_dreamManager.TryGetConnectionBySession(sessionEvent.SenderSession, out var connection))
            return;
        var atom = _dreamManager.GetFromClientReference(connection, e.Atom);
        if (atom is not DreamObjectAtom)
            return;
        if (!_atomManager.GetEnabledMouseEvents(atom).HasFlag(AtomMouseEvents.Move))
            return;

        using var loc = atom.GetVariable("loc");
        atom.SpawnProc("MouseMove", usr: connection.Mob,
            loc,
            DreamValue.Null,
            new DreamValue(ConstructClickParams(e.Params))).Dispose();
    }

    private void OnMouseWheel(MouseWheelEvent e, EntitySessionEventArgs sessionEvent) {
        if (!_dreamManager.TryGetConnectionBySession(sessionEvent.SenderSession, out var connection))
            return;
        var atom = e.Atom != null
            ? _dreamManager.GetFromClientReference(connection, e.Atom.Value) as DreamObjectAtom
            : null;

        if (atom == null) { // BYOND still calls it, with only the delta and the modifier keys
            connection.Client?.SpawnProc("MouseWheel", usr: connection.Mob,
                DreamValue.Null,
                new DreamValue(e.Delta.X),
                new DreamValue(e.Delta.Y),
                DreamValue.Null,
                DreamValue.Null,
                new DreamValue(ConstructWheelParams(e.Params, false))).Dispose();
            return;
        }

        var position = _atomManager.GetAtomPosition(atom);
        _mapManager.TryGetTurfAt((position.X, position.Y), position.Z, out var turf);

        connection.Client?.SpawnProc("MouseWheel", usr: connection.Mob,
            new DreamValue(atom),
            new DreamValue(e.Delta.X),
            new DreamValue(e.Delta.Y),
            new DreamValue(turf),
            new DreamValue(e.ControlId),
            new DreamValue(ConstructWheelParams(e.Params, true))).Dispose();
    }

    /// <summary>
    /// The params of a turn of the mouse wheel, which has no mouse button in them
    /// </summary>
    private static string ConstructWheelParams(ClickParams clickParams, bool withPosition) {
        List<string> wheelParams = new(6);

        if (withPosition) {
            wheelParams.Add($"icon-x={clickParams.IconX}");
            wheelParams.Add($"icon-y={clickParams.IconY}");
        }

        if (clickParams.Ctrl) wheelParams.Add("ctrl=1");
        if (clickParams.Shift) wheelParams.Add("shift=1");
        if (clickParams.Alt) wheelParams.Add("alt=1");

        if (withPosition)
            wheelParams.Add($"screen-loc={clickParams.ScreenLoc.ToCoordinates()}");

        return string.Join(';', wheelParams);
    }

    private string ConstructClickParams(MouseOver over) {
        return ConstructClickParams(over.Params, over.Atom != null, over.ControlId != null);
    }

    private string ConstructClickParams(ClickParams clickParams, bool overAtom = true, bool overMap = true) {
        StringBuilder paramsBuilder = new StringBuilder(96); // Click param strings are typically ~86 chars with all modifiers held. 96 is 64*1.5

        // All of these parameters have been ordered with BYOND parity

        if (overAtom) {
            paramsBuilder.Append($"icon-x={clickParams.IconX.ToString()};");
            paramsBuilder.Append($"icon-y={clickParams.IconY.ToString()};");
        }

        string button;

        // Handles setting left=1, right=1, or middle=1 mouse param
        if (clickParams.Right) {
            paramsBuilder.Append("right=1;");
            button = "right";
        } else if (clickParams.Middle) {
             paramsBuilder.Append("middle=1;");
             button = "middle";
        } else {
            paramsBuilder.Append("left=1;");
            button = "left";
        }

        // Modifier keys
        if (clickParams.Ctrl) paramsBuilder.Append("ctrl=1;");
        if (clickParams.Shift) paramsBuilder.Append("shift=1;");
        if (clickParams.Alt) paramsBuilder.Append("alt=1;");

        paramsBuilder.Append($"button={button}");

        // Screen loc
        if (overMap)
            paramsBuilder.Append($";screen-loc={clickParams.ScreenLoc.ToCoordinates()}");

        return paramsBuilder.ToString();
    }
}
