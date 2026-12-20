using System.Text;
using OpenDreamRuntime.Map;
using OpenDreamRuntime.Objects;
using OpenDreamRuntime.Objects.Types;
using OpenDreamShared.Dream;
using OpenDreamShared.Input;
using OpenDreamShared.Rendering;
using Robust.Shared.Timing;

namespace OpenDreamRuntime.Input;

internal sealed partial class MouseInputSystem : SharedMouseInputSystem {
    [Dependency] private AtomManager _atomManager = default!;
    [Dependency] private DreamManager _dreamManager = default!;
    [Dependency] private DreamRefManager _refManager = default!;
    [Dependency] private IDreamMapManager _mapManager = default!;
    [Dependency] private IGameTiming _timing = default!;

    private readonly TimeSpan _doubleClickDelay = TimeSpan.FromMilliseconds(250);

    public override void Initialize() {
        base.Initialize();

        SubscribeNetworkEvent<AtomPressedEvent>(OnAtomPressed);
        SubscribeNetworkEvent<AtomClickedEvent>(OnAtomClicked);
        SubscribeNetworkEvent<AtomDraggedEvent>(OnAtomDragged);
        SubscribeNetworkEvent<StatClickedEvent>(OnStatClicked);
        SubscribeNetworkEvent<MouseEnteredEvent>(OnMouseEntered);
        SubscribeNetworkEvent<MouseExitedEvent>(OnMouseExited);
        SubscribeNetworkEvent<MouseMoveEvent>(OnMouseMove);
        SubscribeNetworkEvent<MouseWheelEvent>(OnMouseWheel);
    }

    private void OnAtomPressed(AtomPressedEvent e, EntitySessionEventArgs sessionEvent) {
        var connection = _dreamManager.GetConnectionBySession(sessionEvent.SenderSession);
        if (_dreamManager.GetFromClientReference(connection, e.Atom) is not DreamObjectAtom atom)
            return;
        if (!_atomManager.GetEnabledMouseEvents(atom).HasFlag(AtomMouseEvents.Down))
            return;

        connection.Client?.SpawnProc("MouseDown", usr: connection.Mob,
            new DreamValue(atom),
            GetLocation(atom),
            new DreamValue(e.ControlId),
            new DreamValue(ConstructClickParams(e.Params))).Dispose();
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
        var connection = _dreamManager.GetConnectionBySession(sessionEvent.SenderSession);
        var release = GetOverNow(connection, e.Release);
        HandleMouseUp(connection, release);

        var clicked = _dreamManager.GetFromClientReference(connection, e.ClickedAtom);
        if (clicked is not DreamObjectAtom atom)
            return;

        // The MouseDown() may have made the atom let the mouse through. The mouse wasn't over it anymore then.
        if (e.Moved && !CatchesMouse(connection, e.ClickedAtom)) {
            if (e.Release.ControlId != null)
                HandleDrag(connection, "MouseDrop", atom, e.Release.ControlId, release);
            return;
        }

        HandleAtomClick(e, atom, sessionEvent);
    }

    private void OnAtomDragged(AtomDraggedEvent e, EntitySessionEventArgs sessionEvent) {
        var connection = _dreamManager.GetConnectionBySession(sessionEvent.SenderSession);
        var mouseOver = GetOverNow(connection, e.Over);
        if (e.Dropped)
            HandleMouseUp(connection, mouseOver);

        if (_dreamManager.GetFromClientReference(connection, e.SrcAtom) is not DreamObjectAtom src)
            return;
        if (!e.Dropped && !_atomManager.GetEnabledMouseEvents(src).HasFlag(AtomMouseEvents.Drag))
            return;

        HandleDrag(connection, e.Dropped ? "MouseDrop" : "MouseDrag", src, e.SrcControlId, mouseOver);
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
    /// What the mouse is over by now. The client may not know yet that the atom under it was hidden or deleted, such as by
    /// the MouseDown() that its drag began with. The mouse is over what's behind it then.
    /// </summary>
    private MouseOver GetOverNow(DreamConnection connection, MouseOver over) {
        if (over.Behind is not { } behind || over.Atom is not { } atom || CatchesMouse(connection, atom))
            return over;

        var seen = over.Params;
        var clickParams = new ClickParams(seen.ScreenLoc, seen.Right, seen.Middle, seen.Shift, seen.Ctrl, seen.Alt, behind.IconX, behind.IconY);
        return new MouseOver(behind.Atom, over.ControlId, clickParams);
    }

    /// <summary>
    /// Whether an atom can be under a client's mouse
    /// </summary>
    private bool CatchesMouse(DreamConnection connection, ClientObjectReference reference) {
        if (_dreamManager.GetFromClientReference(connection, reference) is not DreamObjectAtom atom ||
            !_atomManager.TryGetAppearance(atom, out var appearance))
            return false;

        var seeInvisibility = TryComp(connection.Mob?.Entity, out DreamMobSightComponent? sight) ? sight.SeeInvisibility : sbyte.MaxValue;
        return appearance.MouseOpacity != MouseOpacity.Transparent && appearance.Invisibility <= seeInvisibility;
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

    private void OnStatClicked(StatClickedEvent e, EntitySessionEventArgs sessionEvent) {
        using var atom = _refManager.LocateRef(e.AtomRef);
        if (!atom.TryGetValueAsDreamObject<DreamObjectAtom>(out var dreamObject))
            return;

        HandleAtomClick(e, dreamObject, sessionEvent);
    }

    private void OnMouseEntered(MouseEnteredEvent e, EntitySessionEventArgs sessionEvent) {
        var connection = _dreamManager.GetConnectionBySession(sessionEvent.SenderSession);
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
        var connection = _dreamManager.GetConnectionBySession(sessionEvent.SenderSession);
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
        var connection = _dreamManager.GetConnectionBySession(sessionEvent.SenderSession);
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
        var connection = _dreamManager.GetConnectionBySession(sessionEvent.SenderSession);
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

    private void HandleAtomClick(IAtomMouseEvent e, DreamObjectAtom atom, EntitySessionEventArgs sessionEvent) {
        var session = sessionEvent.SenderSession;
        var connection = _dreamManager.GetConnectionBySession(session);
        var usr = connection.Mob;

        var clickParams = ConstructClickParams(e.Params);

        // Double click fires before the second Click() fires
        if (_timing.RealTime - connection.LastClickTime <= _doubleClickDelay) {
            connection.Client?.SpawnProc("DblClick", usr: usr,
                new DreamValue(atom),
                DreamValue.Null,
                DreamValue.Null,
                new DreamValue(clickParams)).Dispose();
        }

        connection.Client?.SpawnProc("Click", usr: usr,
            new DreamValue(atom),
            DreamValue.Null,
            DreamValue.Null,
            new DreamValue(clickParams)).Dispose();

        connection.LastClickTime = _timing.RealTime;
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
