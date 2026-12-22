using Robust.Shared.Analyzers;
using Robust.Shared.GameObjects;
using Robust.Shared.Maths;
using Robust.Shared.Serialization;
using System;
using OpenDreamShared.Dream;

namespace OpenDreamShared.Input;

[Virtual]
public class SharedMouseInputSystem : EntitySystem {
    /// <summary>
    /// How many atoms of a <see cref="MouseOver.Stack"/> count. There are only a few, unless a modified client sends more.
    /// </summary>
    public const int MaxStackSize = 64;

    protected interface IAtomMouseEvent {
        public ClickParams Params { get; }
    }

    [Serializable, NetSerializable]
    public struct ClickParams(ScreenLocation screenLoc, bool right, bool middle, bool shift, bool ctrl, bool alt, int iconX, int iconY) {
        public ScreenLocation ScreenLoc { get; } = screenLoc;
        public bool Right { get; } = right;
        public bool Middle { get; } = middle;
        public bool Shift { get; } = shift;
        public bool Ctrl { get; } = ctrl;
        public bool Alt { get; } = alt;
        public int IconX { get; } = iconX;
        public int IconY { get; } = iconY;
    }

    /// <summary>
    /// Where the mouse is while a button is held, or let go of
    /// </summary>
    /// <param name="atom">What's under it, if anything</param>
    /// <param name="controlId">The map control it's over, as in "mapwindow.map". Null if it left the control.</param>
    /// <param name="stack">
    /// What's there from front to back: the atom, what's behind it, and the screen objects that let the mouse through. The
    /// server takes the first that catches the mouse by now, out of <see cref="MaxStackSize"/>. Null if there's only the atom.
    /// </param>
    [Serializable, NetSerializable]
    public struct MouseOver(ClientObjectReference? atom, string? controlId, ClickParams clickParams, AtomAtMouse[]? stack = null) {
        public ClientObjectReference? Atom { get; } = atom;
        public string? ControlId { get; } = controlId;
        public ClickParams Params { get; } = clickParams;
        public AtomAtMouse[]? Stack { get; } = stack;
    }

    /// <param name="letsMouseThrough">Whether it has mouse_opacity = 0, as far as the client knows</param>
    [Serializable, NetSerializable]
    public struct AtomAtMouse(ClientObjectReference atom, int iconX, int iconY, bool letsMouseThrough) {
        public bool LetsMouseThrough { get; } = letsMouseThrough;
        public ClientObjectReference Atom { get; } = atom;
        public int IconX { get; } = iconX;
        public int IconY { get; } = iconY;
    }

    /// <summary>
    /// A mouse button was pressed on an atom
    /// </summary>
    /// <param name="doubleClick">Whether it's the second press of a double-click</param>
    [Serializable, NetSerializable]
    public sealed class AtomPressedEvent(ClientObjectReference atom, string controlId, ClickParams clickParams, bool doubleClick) : EntityEventArgs, IAtomMouseEvent {
        public bool DoubleClick { get; } = doubleClick;
        public ClientObjectReference Atom { get; } = atom;
        public string ControlId { get; } = controlId;
        public ClickParams Params { get; } = clickParams;
    }

    /// <summary>
    /// A mouse button was pressed and let go of on an atom
    /// </summary>
    /// <param name="moved">
    /// Whether the mouse was moved in between. It's a drag if the atom had let the mouse through by then, which the client
    /// may not know yet.
    /// </param>
    [Serializable, NetSerializable]
    public sealed class AtomClickedEvent(ClientObjectReference clickedAtom, string controlId, ClickParams clickParams, MouseOver release, bool moved) : EntityEventArgs, IAtomMouseEvent {
        public string ControlId { get; } = controlId;
        public bool Moved { get; } = moved;
        public ClientObjectReference ClickedAtom { get; } = clickedAtom;
        public ClickParams Params { get; } = clickParams;
        public MouseOver Release { get; } = release;
    }

    /// <summary>
    /// An atom was dragged over something else, or let go of there
    /// </summary>
    /// <param name="dropped">Whether it was let go of</param>
    [Serializable, NetSerializable]
    public sealed class AtomDraggedEvent(ClientObjectReference srcAtom, string srcControlId, MouseOver over, bool dropped) : EntityEventArgs {
        public ClientObjectReference SrcAtom { get; } = srcAtom;
        public string SrcControlId { get; } = srcControlId;
        public MouseOver Over { get; } = over;
        public bool Dropped { get; } = dropped;
    }

    public enum StatMouseAction : byte {
        Press,

        /// <summary>The second press of a double-click</summary>
        DoubleClick,

        /// <summary>Let go of over the atom, which clicks it</summary>
        Click,

        /// <summary>Let go of elsewhere</summary>
        Release
    }

    /// <summary>
    /// A mouse button was pressed or let go of on an atom in a stat panel
    /// </summary>
    /// <param name="panel">The name of the panel, which is the location of the click</param>
    /// <param name="controlId">The info control, as in "infowindow.info"</param>
    [Serializable, NetSerializable]
    public sealed class StatMouseEvent(string atomRef, StatMouseAction action, string panel, string controlId, bool right, bool middle, bool shift, bool ctrl, bool alt)
        : EntityEventArgs, IAtomMouseEvent {
        public string AtomRef { get; } = atomRef; // TODO: Use ClientObjectReference
        public StatMouseAction Action { get; } = action;
        public string Panel { get; } = panel;
        public string ControlId { get; } = controlId;

        // BYOND has no position in these
        public ClickParams Params { get; } = new(new(0, 0, 32), right, middle, shift, ctrl, alt, 0, 0);
    }

    [Serializable, NetSerializable]
    public sealed class MouseEnteredEvent(ClientObjectReference atom, ClickParams clickParams) : EntityEventArgs, IAtomMouseEvent {
        public ClientObjectReference Atom = atom;
        public ClickParams Params { get; } = clickParams;
    }

    [Serializable, NetSerializable]
    public sealed class MouseExitedEvent(ClientObjectReference atom, ClickParams clickParams) : EntityEventArgs, IAtomMouseEvent {
        public ClientObjectReference Atom = atom;
        public ClickParams Params { get; } = clickParams;
    }

    [Serializable, NetSerializable]
    public sealed class MouseMoveEvent(ClientObjectReference atom, ClickParams clickParams) : EntityEventArgs, IAtomMouseEvent {
        public ClientObjectReference Atom = atom;
        public ClickParams Params { get; } = clickParams;
    }

    /// <param name="atom">What's under the mouse, if anything</param>
    /// <param name="delta">How far the wheel turned, 120 for a notch. Positive is right and up.</param>
    /// <param name="controlId">The map control, as in "mapwindow.map"</param>
    /// <param name="clickParams">Where the mouse is, and the modifier keys held</param>
    [Serializable, NetSerializable]
    public sealed class MouseWheelEvent(ClientObjectReference? atom, Vector2i delta, string controlId, ClickParams clickParams) : EntityEventArgs, IAtomMouseEvent {
        public ClientObjectReference? Atom = atom;
        public Vector2i Delta = delta;
        public string ControlId = controlId;
        public ClickParams Params { get; } = clickParams;
    }
}
