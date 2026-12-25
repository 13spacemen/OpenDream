using OpenDreamClient.Input.ContextMenu;
using OpenDreamClient.Interface;
using OpenDreamClient.Interface.Controls.UI;
using OpenDreamShared.Interface.Descriptors;
using OpenDreamClient.Rendering;
using OpenDreamClient.Replays;
using OpenDreamShared.Dream;
using OpenDreamShared.Input;
using OpenDreamClient.Rendering.View3D;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Input;
using Robust.Client.UserInterface;
using Robust.Shared.Input;
using Robust.Shared.Input.Binding;
using Robust.Shared.Map;
using Robust.Shared.Timing;
using WorldRestartedEvent = OpenDreamShared.Rendering.WorldRestartedEvent;

namespace OpenDreamClient.Input;

internal sealed partial class MouseInputSystem : SharedMouseInputSystem {
    [Dependency] private IInputManager _inputManager = default!;
    [Dependency] private IUserInterfaceManager _userInterfaceManager = default!;
    [Dependency] private SharedMapSystem _mapManager = default!;
    [Dependency] private IOverlayManager _overlayManager = default!;
    [Dependency] private IEntityManager _entityManager = default!;
    [Dependency] private MapSystem _mapSystem = default!;
    [Dependency] private IDreamInterfaceManager _dreamInterfaceManager = default!;
    [Dependency] private ClientAppearanceSystem _appearanceSystem = default!;
    [Dependency] private IClyde _clyde = default!;
    [Dependency] private ILogManager _logManager = default!;
    [Dependency] private DreamReplaySystem _replaySystem = default!;
    [Dependency] private IGameTiming _timing = default!;
    private ISawmill _sawmill = default!;
    private readonly DoubleClickTracker _doubleClicks = new();

    private DreamViewOverlay? _dreamViewOverlay;
    private ContextMenuPopup _contextMenu = default!;
    private EntityClickInformation? _selectedEntity;
    private (ScalingViewport Viewport, ClientObjectReference? Over)? _lastCursor;
    private uint _lastSequence;

    private sealed class EntityClickInformation(ClientObjectReference atom, ScreenCoordinates initialMousePos, ClickParams clickParams, string controlId) {
        public readonly ClientObjectReference Atom = atom;
        public readonly ScreenCoordinates InitialMousePos = initialMousePos;
        public readonly ClickParams ClickParams = clickParams;
        public readonly string ControlId = controlId;
        public bool IsDrag; // If the current click is considered a drag (if the mouse has left the atom after the click)
        public ClientObjectReference? DragOver; // What was last under the mouse in the drag
    }

    /// <summary>
    /// Where the mouse is
    /// </summary>
    /// <param name="Screen">On the screen</param>
    /// <param name="View">In the map control's view, in icon pixels down from its top-left. It may be outside of it.</param>
    /// <param name="ViewSize">The size of the view, in icon pixels</param>
    /// <param name="Map">On the map, as the 2D view shows it</param>
    /// <param name="ControlId">The map control it's over, or null if it left the control</param>
    internal readonly record struct MousePosition(ScreenCoordinates Screen, Vector2 View, Vector2i ViewSize, MapCoordinates Map, string? ControlId);

    internal readonly record struct AtomUnderMouse(ClientObjectReference Atom, Vector2i IconPosition, bool IsScreen);

    public override void Initialize() {
        _sawmill = _logManager.GetSawmill("opendream.mouseinput");

        _contextMenu = new ContextMenuPopup();
        _userInterfaceManager.ModalRoot.AddChild(_contextMenu);

        SubscribeNetworkEvent<WorldRestartedEvent>(_ => {
            _selectedEntity = null;
            _contextMenu.Close();
        });
    }

    public override void Shutdown() {
        CommandBinds.Unregister<MouseInputSystem>();
        _contextMenu.Orphan();
    }

    public bool HandleViewportEvent(ScalingViewport viewport, GUIBoundKeyEventArgs args, ControlDescriptor descriptor, string controlId) {
        if (args.State == BoundKeyState.Down)
            return OnPress(viewport, args, descriptor, controlId);
        else
            return OnRelease(viewport, args, controlId);
    }

    /// <summary>
    /// Follows the mouse while a button is held. As in BYOND, MouseDrag() is called when something else gets under the mouse.
    /// </summary>
    public void HandleMouseDrag(ScalingViewport viewport, GUIMouseMoveEventArgs args, AtomUnderMouse? underMouse, string controlId) {
        if (_selectedEntity == null)
            return;

        if (Drag(GetMousePosition(viewport, args.RelativePixelPosition, args.GlobalPixelPosition, controlId), underMouse))
            UpdateMouseCursor(viewport, underMouse?.Atom ?? _selectedEntity.Atom);
    }

    /// <summary>
    /// The mouse moved while a button is held
    /// </summary>
    /// <returns>Whether that made the press a drag</returns>
    internal bool Drag(MousePosition mouse, AtomUnderMouse? underMouse) {
        if (_selectedEntity == null)
            return false;

        var started = false;
        if (_selectedEntity.IsDrag) {
            if (Nullable.Equals(_selectedEntity.DragOver, underMouse?.Atom))
                return false;
        } else if (IsDragStart(_selectedEntity, mouse.Screen, underMouse?.Atom)) {
            _selectedEntity.IsDrag = started = true;
        } else {
            return false;
        }

        _selectedEntity.DragOver = underMouse?.Atom;
        if (_replaySystem.Replaying)
            return started;

        var pressed = _selectedEntity.ClickParams;
        RaiseNetworkEventInOrder(new AtomDraggedEvent(_selectedEntity.Atom, _selectedEntity.ControlId,
            GetMouseOver(mouse, underMouse, pressed.Right, pressed.Middle), false));
        return started;
    }

    /// <summary>
    /// A press becomes a drag once the mouse is over something else.
    /// Moving within what was pressed is still a click, and so is slipping a few pixels off it.
    /// </summary>
    private static bool IsDragStart(EntityClickInformation pressed, ScreenCoordinates mousePos, ClientObjectReference? overAtom) {
        return !pressed.Atom.Equals(overAtom) && HasMoved(pressed, mousePos);
    }

    private static bool HasMoved(EntityClickInformation pressed, ScreenCoordinates mousePos) {
        return (mousePos.Position - pressed.InitialMousePos.Position).Length() > 3f;
    }

    private MouseOver GetMouseOver(MousePosition mouse, AtomUnderMouse? underMouse, bool right, bool middle) {
        var clickParams = CreateClickParams(mouse, underMouse?.IconPosition ?? Vector2i.Zero, right, middle);

        return new(underMouse?.Atom, mouse.ControlId, clickParams, GetStackUnderMouse(mouse));
    }

    /// <summary>
    /// What's under the mouse, for the server to take what is by now (<see cref="SharedMouseInputSystem.MouseOver"/>)
    /// </summary>
    private AtomAtMouse[]? GetStackUnderMouse(MousePosition mouse) {
        if (!IsInView(mouse))
            return null;

        _dreamViewOverlay ??= _overlayManager.GetOverlay<DreamViewOverlay>();
        var sprites = _dreamViewOverlay.FindSpriteStackAt(mouse.View);
        if (sprites.Count == 0 || sprites is [{ LetsMouseThrough: false }])
            return null;

        var stack = new List<AtomAtMouse>(Math.Min(sprites.Count, MaxStackSize));
        foreach (var (sprite, letsMouseThrough) in sprites) {
            if (stack.Count == MaxStackSize) // What's in front matters most
                break;
            if (GetAtom(sprite, mouse.Map) is { } found)
                stack.Add(new(found.Atom, found.IconPosition.X, found.IconPosition.Y, letsMouseThrough));
        }

        return stack.ToArray();
    }

    private static bool IsInView(MousePosition mouse) {
        return mouse.View.X >= 0 && mouse.View.Y >= 0 && mouse.View.X < mouse.ViewSize.X && mouse.View.Y < mouse.ViewSize.Y;
    }

    /// <summary>
    /// Whether a press is the second of a double-click
    /// </summary>
    /// <param name="target">What was pressed on, as a double-click has to be on the same thing twice</param>
    public bool IsDoubleClick(object target, ScreenCoordinates mouse, BoundKeyFunction button) {
        return _doubleClicks.Press(target, mouse.Position, button, _timing.RealTime);
    }

    /// <summary>
    /// Shows the verbs of an atom in a stat panel
    /// </summary>
    /// <returns>Whether right clicks show them</returns>
    public bool OpenStatMenu(NetEntity target, ScreenCoordinates mouse) {
        if (_replaySystem.Replaying)
            return true;
        if (!_dreamInterfaceManager.ShowPopupMenus)
            return false;

        if (target.IsValid())
            _contextMenu.OpenVerbs(new ClientObjectReference(target), mouse.Position / _userInterfaceManager.ModalRoot.UIScale);
        return true;
    }

    public void HandleStatMouse(string atomRef, StatMouseAction action, string panel, string controlId, bool isRight, bool isMiddle) {
        if (_replaySystem.Replaying) // There's no server to tell
            return;

        bool shift = _inputManager.IsKeyDown(Keyboard.Key.Shift);
        bool ctrl = _inputManager.IsKeyDown(Keyboard.Key.Control);
        bool alt = _inputManager.IsKeyDown(Keyboard.Key.Alt);

        RaiseNetworkEventInOrder(new StatMouseEvent(atomRef, action, panel, controlId, isRight, isMiddle, shift, ctrl, alt));
    }

    public void HandleAtomMouseEntered(ScalingViewport viewport, Vector2 relativePos, ClientObjectReference atomRef, Vector2i iconPos) {
        UpdateMouseCursor(viewport, atomRef);
        if (_replaySystem.Replaying || !HasMouseEventEnabled(atomRef, AtomMouseEvents.Enter))
            return;

        RaiseNetworkEvent(new MouseEnteredEvent(atomRef, CreateClickParams(viewport, relativePos, iconPos)));
    }

    public void HandleAtomMouseExited(ScalingViewport viewport, ClientObjectReference atomRef) {
        UpdateMouseCursor(viewport, null);
        if (_replaySystem.Replaying || !HasMouseEventEnabled(atomRef, AtomMouseEvents.Exit))
            return;

        RaiseNetworkEvent(new MouseExitedEvent(atomRef, CreateClickParams(viewport, Vector2.Zero, Vector2i.Zero)));
    }

    public void HandleAtomMouseMove(ScalingViewport viewport, Vector2 relativePos, ClientObjectReference atomRef, Vector2i iconPos) {
        if (_replaySystem.Replaying || !HasMouseEventEnabled(atomRef, AtomMouseEvents.Move))
            return;

        RaiseNetworkEvent(new MouseMoveEvent(atomRef, CreateClickParams(viewport, relativePos, iconPos)));
    }

    public void HandleMouseWheel(ScalingViewport viewport, GUIMouseWheelEventArgs args, string controlId) {
        if (_replaySystem.Replaying)
            return;

        // BYOND passes on what Windows counts: 120 for each notch, and less for a wheel or touchpad that scrolls smoothly
        var delta = (Vector2i)Vector2.Round(args.Delta * 120f);
        if (delta.Y == 0) // BYOND ignores a wheel that only turns sideways, and games take a delta_y of 0 for a turn back
            return;

        // Sent whatever is under the mouse, as /client/MouseWheel() is called for anything, or for nothing
        var underMouse = GetAtomUnderMouse(viewport, args.RelativePixelPosition, args.GlobalPixelPosition);
        var position = CreateClickParams(viewport, args.RelativePixelPosition, underMouse?.IconPosition ?? Vector2i.Zero);
        var clickParams = new ClickParams(position.ScreenLoc, false, false, _inputManager.IsKeyDown(Keyboard.Key.Shift),
            _inputManager.IsKeyDown(Keyboard.Key.Control), _inputManager.IsKeyDown(Keyboard.Key.Alt), position.IconX, position.IconY);

        RaiseNetworkEvent(new MouseWheelEvent(underMouse?.Atom, delta, controlId, clickParams));
    }

    public AtomUnderMouse? GetAtomUnderMouse(ScalingViewport viewport, Vector2 relativePos, ScreenCoordinates globalPos) {
        if (!viewport.GetDrawBox().Contains((int)relativePos.X, (int)relativePos.Y))
            return null; // Was outside of the viewport

        return GetAtomUnderMouse(GetMousePosition(viewport, relativePos, globalPos, null));
    }

    internal AtomUnderMouse? GetAtomUnderMouse(MousePosition mouse) {
        _dreamViewOverlay ??= _overlayManager.GetOverlay<DreamViewOverlay>();
        if (!IsInView(mouse))
            return null;

        return GetAtom(_dreamViewOverlay.FindSpriteAt(mouse.View), mouse.Map);
    }

    /// <summary>
    /// The atom that clicks on a sprite go to
    /// </summary>
    /// <param name="underMouse">The sprite under the mouse</param>
    /// <param name="mapCoords">Where the mouse is on the map, as the 2D view shows it</param>
    private AtomUnderMouse? GetAtom(RendererMetaData? underMouse, MapCoordinates mapCoords) {
        if (underMouse?.ClickTarget is not { } clicked)
            return null;

        // In the 3D view (opendream.view3d) the point under the mouse isn't where it is on the 2D map
        var pointOnSprite = _dreamViewOverlay!.View3D.Unproject(underMouse, mapCoords.Position);

        if (clicked.ClickUid == EntityUid.Invalid) { // A turf
            var turfCoords = mapCoords;
            if (_dreamViewOverlay.View3D.IsActive && underMouse.View3D.Kind != View3DKind.None) {
                // The turf the sprite belongs to, at the point under the mouse if that's on it
                var tileCorner = underMouse.View3D.AtomBase;
                var inTile = Vector2.Clamp(pointOnSprite - tileCorner, Vector2.Zero, new Vector2(0.99f));
                turfCoords = new MapCoordinates(tileCorner + inTile, mapCoords.MapId);
            }

            var turf = GetTurfUnderMouse(turfCoords, out _);
            if (turf == null)
                return null;

            return new(turf.Value.Atom, turf.Value.IconPosition, false);
        } else {
            var iconPosition = (Vector2i) ((pointOnSprite - underMouse.Position) * _dreamInterfaceManager.IconSize);
            var reference = new ClientObjectReference(_entityManager.GetNetEntity(clicked.ClickUid));

            return new(reference, iconPosition, clicked.IsScreen);
        }
    }

    public (ClientObjectReference Atom, Vector2i IconPosition)? GetTurfUnderMouse(MapCoordinates mapCoords, out uint? turfId) {
        // Grid coordinates are half a meter off from entity coordinates
        mapCoords = new MapCoordinates(mapCoords.Position + new Vector2(0.5f), mapCoords.MapId);

        if (_mapManager.TryFindGridAt(mapCoords, out var gridEntity, out var grid)) {
            Vector2i position = _mapSystem.CoordinatesToTile(gridEntity, grid, _mapSystem.MapToGrid(gridEntity, mapCoords));
            _mapSystem.TryGetTile(grid, position, out Tile tile);
            turfId = (uint)tile.TypeId;
            Vector2i turfIconPosition = (Vector2i) ((mapCoords.Position - position) * _dreamInterfaceManager.IconSize);
            MapCoordinates worldPosition = _mapSystem.GridTileToWorld(gridEntity, grid, position);

            return (new(position, (int)worldPosition.MapId), turfIconPosition);
        }

        turfId = null;
        return null;
    }

    private bool OnPress(ScalingViewport viewport, GUIBoundKeyEventArgs args, ControlDescriptor descriptor, string controlId) {
        // A replay has no verbs to offer, so right clicks do nothing
        if (_replaySystem.Replaying && args.Function == EngineKeyFunctions.UIRightClick)
            return true;

        //either turf or atom was clicked, and it was a right-click, and the popup menu is enabled, and the right-click parameter is disabled
        if (args.Function == EngineKeyFunctions.UIRightClick && _dreamInterfaceManager.ShowPopupMenus && !descriptor.RightClick.Value) {
            _contextMenu.RepopulateEntities(viewport, args.RelativePosition, args.PointerLocation);
            if (_contextMenu.EntityCount != 0) { //don't open a 1x1 empty context menu
                var contextMenuLocation = args.PointerLocation.Position / _userInterfaceManager.ModalRoot.UIScale; // Take scaling into account

                _contextMenu.Measure(_userInterfaceManager.ModalRoot.Size);
                _contextMenu.Open(UIBox2.FromDimensions(contextMenuLocation, _contextMenu.DesiredSize));
            }

            return true;
        }

        var underMouse = GetAtomUnderMouse(viewport, args.RelativePixelPosition, args.PointerLocation);
        if (underMouse == null)
            return false;

        // If client.show_popup_menu is disabled, this will handle sending right clicks
        Press(GetMousePosition(viewport, args.RelativePixelPosition, args.PointerLocation, controlId), underMouse.Value, controlId,
            args.Function == EngineKeyFunctions.UIRightClick, args.Function == OpenDreamKeyFunctions.MouseMiddle,
            IsDoubleClick(viewport, args.PointerLocation, args.Function));
        _lastCursor = (viewport, underMouse.Value.Atom);
        return true;
    }

    /// <summary>
    /// A button was pressed over an atom
    /// </summary>
    internal void Press(MousePosition mouse, AtomUnderMouse underMouse, string controlId, bool right, bool middle, bool doubleClick = false) {
        var clickParams = CreateClickParams(mouse, underMouse.IconPosition, right, middle);

        _selectedEntity = new(underMouse.Atom, mouse.Screen, clickParams, controlId);
        if (!_replaySystem.Replaying)
            RaiseNetworkEventInOrder(new AtomPressedEvent(underMouse.Atom, controlId, clickParams, doubleClick));
    }

    private bool OnRelease(ScalingViewport viewport, GUIBoundKeyEventArgs args, string controlId) {
        if (_selectedEntity == null) {
            UpdateMouseCursor(viewport, null);
            return false;
        }

        var overAtom = GetAtomUnderMouse(viewport, args.RelativePixelPosition, args.PointerLocation);
        Release(GetMousePosition(viewport, args.RelativePixelPosition, args.PointerLocation, controlId), overAtom,
            args.Function == EngineKeyFunctions.UIRightClick, args.Function == OpenDreamKeyFunctions.MouseMiddle);
        UpdateMouseCursor(viewport, overAtom?.Atom);
        return true;
    }

    /// <summary>
    /// The button was let go of
    /// </summary>
    internal void Release(MousePosition mouse, AtomUnderMouse? underMouse, bool right, bool middle) {
        if (_selectedEntity == null)
            return;

        var pressed = _selectedEntity;
        var isDrag = pressed.IsDrag || IsDragStart(pressed, mouse.Screen, underMouse?.Atom);
        _selectedEntity = null;

        if (_replaySystem.Replaying) { // Clicking something in a replay follows it
            if (!isDrag)
                _replaySystem.AtomClicked(pressed.Atom);
            return;
        }

        var release = GetMouseOver(mouse, underMouse, right, middle);
        if (!isDrag) {
            RaiseNetworkEventInOrder(new AtomClickedEvent(pressed.Atom, pressed.ControlId, pressed.ClickParams, release, HasMoved(pressed, mouse.Screen)));
            return;
        }

        // The mouse may have stopped before something else got under it. There's a MouseDrag() before any MouseDrop().
        if (!pressed.IsDrag)
            RaiseNetworkEventInOrder(new AtomDraggedEvent(pressed.Atom, pressed.ControlId, release, false));
        RaiseNetworkEventInOrder(new AtomDraggedEvent(pressed.Atom, pressed.ControlId, release, true));
    }

    /// <summary>
    /// Shows the current cursors at once, when DM changed them
    /// </summary>
    public void RefreshMouseCursor() {
        if (_lastCursor is { } cursor)
            UpdateMouseCursor(cursor.Viewport, cursor.Over ?? _selectedEntity?.Atom);
    }

    private void UpdateMouseCursor(ScalingViewport viewport, ClientObjectReference? mouseOver) {
        _lastCursor = (viewport, mouseOver);

        var isDragging = _selectedEntity?.IsDrag ?? false;
        if (!mouseOver.HasValue || !_appearanceSystem.TryGetAppearance(mouseOver.Value, out var mouseOverAppearance)) {
            if (!isDragging)
                SetCursorFromDefine(1, _dreamInterfaceManager.Cursors.BaseCursor, viewport);
            return;
        }

        if (isDragging) {
            if (!_appearanceSystem.TryGetAppearance(_selectedEntity!.Atom, out var draggingAppearance)) {
                SetCursorFromDefine(1, _dreamInterfaceManager.Cursors.DragCursor, viewport);
                return;
            }

            var define = mouseOverAppearance.MouseDropZone
                ? mouseOverAppearance.MouseDropPointer
                : draggingAppearance.MouseDragPointer;
            var cursor = mouseOverAppearance.MouseDropZone
                ? _dreamInterfaceManager.Cursors.DropCursor
                : _dreamInterfaceManager.Cursors.DragCursor;
            SetCursorFromDefine(define, cursor, viewport);
        } else {
            SetCursorFromDefine(mouseOverAppearance.MouseOverPointer, _dreamInterfaceManager.Cursors.OverCursor, viewport);
        }
    }

    private void SetCursorFromDefine(int define, ICursor? activeCursor, ScalingViewport viewport) {
        _sawmill.Verbose($"SetCursor {define} {activeCursor}");

        if (_dreamInterfaceManager.Cursors.AllStateSet) {
            viewport.CustomCursorShape = _dreamInterfaceManager.Cursors.BaseCursor;
        } else {
            viewport.CustomCursorShape = define switch {
                0 => _dreamInterfaceManager.Cursors.BaseCursor, //MOUSE_INACTIVE_POINTER
                1 => activeCursor, //MOUSE_ACTIVE_POINTER
                //skipping 2 is intentional, it's what byond does
                3 => _clyde.GetStandardCursor(StandardCursorShape.Crosshair), //MOUSE_DRAG_POINTER
                4 => _clyde.GetStandardCursor(StandardCursorShape.Hand), //MOUSE_DROP_POINTER
                5 => _clyde.GetStandardCursor(StandardCursorShape.Arrow), //MOUSE_ARROW_POINTER
                6 => _clyde.GetStandardCursor(StandardCursorShape.Crosshair), //MOUSE_CROSSHAIRS_POINTER
                7 => _clyde.GetStandardCursor(StandardCursorShape.Hand), //MOUSE_HAND_POINTER
                _ => null
            };
        }

        if (_selectedEntity != null || _userInterfaceManager.CurrentlyHovered == viewport)
            _clyde.SetCursor(viewport.CustomCursorShape);
    }

    private static MousePosition GetMousePosition(ScalingViewport viewport, Vector2 relativePos, ScreenCoordinates globalPos, string? controlId) {
        var viewportBox = viewport.GetDrawBox();
        var viewPos = (relativePos - viewportBox.TopLeft) / viewportBox.Size * viewport.ViewportSize;
        var isInControl = relativePos.X >= 0 && relativePos.Y >= 0 && relativePos.X < viewport.PixelWidth && relativePos.Y < viewport.PixelHeight;

        return new(globalPos, viewPos, viewport.ViewportSize, viewport.ScreenToMap(globalPos.Position), isInControl ? controlId : null);
    }

    private ClickParams CreateClickParams(MousePosition mouse, Vector2i iconPos, bool right, bool middle) {
        bool shift = _inputManager.IsKeyDown(Keyboard.Key.Shift);
        bool ctrl = _inputManager.IsKeyDown(Keyboard.Key.Control);
        bool alt = _inputManager.IsKeyDown(Keyboard.Key.Alt);
        float screenLocY = mouse.ViewSize.Y - mouse.View.Y; // Flip the Y
        ScreenLocation screenLoc = new ScreenLocation((int)mouse.View.X, (int)screenLocY, 32); // TODO: icon_size other than 32

        // TODO: Take icon transformations into account for iconPos
        return new(screenLoc, right, middle, shift, ctrl, alt, iconPos.X, iconPos.Y);
    }

    /// <summary>
    /// <see cref="CreateClickParams(OpenDreamClient.Input.MouseInputSystem.MousePosition,Robust.Shared.Maths.Vector2i,bool,bool)"/>
    /// but without information about mouse/keyboard buttons
    /// </summary>
    private ClickParams CreateClickParams(ScalingViewport viewport, Vector2 relativePos, Vector2i iconPos) {
        UIBox2i viewportBox = viewport.GetDrawBox();
        Vector2 screenLocPos = (relativePos - viewportBox.TopLeft) / viewportBox.Size * viewport.ViewportSize;
        float screenLocY = viewport.ViewportSize.Y - screenLocPos.Y; // Flip the Y
        ScreenLocation screenLoc = new ScreenLocation((int) screenLocPos.X, (int) screenLocY, 32); // TODO: icon_size other than 32

        // TODO: Take icon transformations into account for iconPos
        return new(screenLoc, false, false, false, false, false, iconPos.X, iconPos.Y);
    }

    /// <summary>
    /// Raises an event that the server has to handle in the order it was raised in.
    /// The server sorts the events of a tick by their sequence number, and those without one can end up in any order.
    /// </summary>
    private void RaiseNetworkEventInOrder(EntityEventArgs message) {
        EntityManager.EntityNetManager?.SendSystemNetworkMessage(message, ++_lastSequence);
    }

    private bool HasMouseEventEnabled(ClientObjectReference atomRef, AtomMouseEvents mouseEvent) {
        if (!_appearanceSystem.TryGetAppearance(atomRef, out var appearance))
            return false;

        return appearance.EnabledMouseEvents.HasFlag(mouseEvent);
    }
}
