using Robust.Client.Graphics;

namespace OpenDreamClient.Interface.Controls.UI;

/// <summary>
/// The box of a control in the classic look of Windows, which is what BYOND's interface has: its edges are lit from the top left
/// </summary>
public sealed class StyleBoxBevel(StyleBoxBevel.Shape shape, Color background) : StyleBox {
    public enum Shape {
        /// <summary>A button in the skin</summary>
        Raised,
        /// <summary>A button in a prompt</summary>
        RaisedDialog,
        /// <summary>The button in a prompt that Enter presses</summary>
        DefaultDialog,
        /// <summary>A button that's held down</summary>
        Pressed,
        /// <summary>A button that stays down, as its is-checked is on</summary>
        Checked,
        /// <summary>A text box or a list</summary>
        Sunken,
        /// <summary>A tab, which is open at the bottom</summary>
        Tab,
        /// <summary>What's below the tabs: a sunken box, in a raised one</summary>
        TabPanel
    }

    private static readonly Color Light = Color.White;
    private static readonly Color Shadow = Color.FromHex("#A0A0A0");
    private static readonly Color DarkShadow = Color.FromHex("#696969");
    private static readonly Color Face = Color.FromHex("#E3E3E3");
    private static readonly Color Frame = Color.FromHex("#646464");
    private static readonly Color CheckedEdge = Color.FromHex("#C8C8C8");

    /// <summary>For a tab, how far it goes over the edge of the panel below it</summary>
    public float ExpandBottom;

    public Color Background => background;

    protected override void DoDraw(DrawingHandleScreen handle, UIBox2 box, float uiScale) {
        var line = MathF.Max(1, MathF.Floor(uiScale));

        switch (shape) {
            case Shape.Raised:
                box = DrawEdge(handle, box, line, Light, Shadow);
                break;
            case Shape.RaisedDialog:
                box = DrawRaised(handle, box, line);
                break;
            case Shape.DefaultDialog:
                box = DrawRaised(handle, DrawEdge(handle, box, line, Frame, Frame), line);
                break;
            case Shape.Pressed:
                box = DrawEdge(handle, box, line, Shadow, Light);
                break;
            case Shape.Checked:
                box = DrawEdge(handle, box, line, CheckedEdge, CheckedEdge);
                break;
            case Shape.TabPanel:
                box = DrawEdge(handle, box, line, Light, Shadow);
                box = DrawSunken(handle, box, line);
                break;
            case Shape.Sunken:
                box = DrawSunken(handle, box, line);
                break;
            case Shape.Tab:
                box.Bottom += ExpandBottom * line;
                handle.DrawRect(box, background);
                handle.DrawRect(new UIBox2(box.Left, box.Top, box.Right - line, box.Top + line), Light);
                handle.DrawRect(new UIBox2(box.Left, box.Top, box.Left + line, box.Bottom), Light);
                handle.DrawRect(new UIBox2(box.Right - line, box.Top + line, box.Right, box.Bottom), Shadow);
                return;
        }

        handle.DrawRect(box, background);
    }

    private static UIBox2 DrawRaised(DrawingHandleScreen handle, UIBox2 box, float line) {
        return DrawEdge(handle, DrawEdge(handle, box, line, Light, DarkShadow), line, Face, Shadow);
    }

    private static UIBox2 DrawSunken(DrawingHandleScreen handle, UIBox2 box, float line) {
        return DrawEdge(handle, DrawEdge(handle, box, line, Shadow, Light), line, DarkShadow, Face);
    }

    /// <returns>What's inside of the edge</returns>
    private static UIBox2 DrawEdge(DrawingHandleScreen handle, UIBox2 box, float line, Color topLeft, Color bottomRight) {
        handle.DrawRect(new UIBox2(box.Left, box.Top, box.Right - line, box.Top + line), topLeft);
        handle.DrawRect(new UIBox2(box.Left, box.Top + line, box.Left + line, box.Bottom - line), topLeft);
        handle.DrawRect(new UIBox2(box.Right - line, box.Top, box.Right, box.Bottom), bottomRight);
        handle.DrawRect(new UIBox2(box.Left, box.Bottom - line, box.Right - line, box.Bottom), bottomRight);
        return new UIBox2(box.Left + line, box.Top + line, Math.Max(box.Left + line, box.Right - line), Math.Max(box.Top + line, box.Bottom - line));
    }

    protected override float GetDefaultContentMargin(Margin margin) {
        return shape switch {
            Shape.Sunken => 2,
            Shape.TabPanel => 3,
            _ => 1
        };
    }
}
