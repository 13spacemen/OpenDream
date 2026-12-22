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
        TabPanel,
        /// <summary>The bar between two panes</summary>
        Splitter,
        /// <summary>The bar at the bottom of a window</summary>
        StatusBar
    }

    private static readonly Color Light = Color.White;
    private static readonly Color Shadow = Color.FromHex("#A0A0A0");
    private static readonly Color DarkShadow = Color.FromHex("#696969");
    private static readonly Color Face = Color.FromHex("#E3E3E3");
    private static readonly Color Frame = Color.FromHex("#646464");
    private static readonly Color SoftShadow = Color.FromHex("#D0D0D0");
    private static readonly Color SoftDarkShadow = Color.FromHex("#B0B0B0");

    /// <summary>How far the first tab is from the left edge of the panel below it</summary>
    public const int TabsLeft = 2;

    /// <summary>For a tab, how far it goes over the edge of the panel below it</summary>
    public float ExpandBottom;

    public Color Background => background;

    protected override void DoDraw(DrawingHandleScreen handle, UIBox2 box, float uiScale) {
        var line = MathF.Max(1, MathF.Floor(uiScale));

        switch (shape) {
            case Shape.Raised:
                box = DrawSoftRaised(handle, box, line);
                break;
            case Shape.RaisedDialog:
                box = DrawRaised(handle, box, line);
                break;
            case Shape.DefaultDialog:
                box = DrawRaised(handle, DrawEdge(handle, box, line, Frame, Frame), line);
                break;
            case Shape.Pressed:
                box = DrawEdge(handle, DrawEdge(handle, box, line, SoftDarkShadow, Light), line, SoftShadow, Light);
                break;
            case Shape.Checked:
                box = DrawEdge(handle, box, line, SoftShadow, SoftShadow);
                break;
            case Shape.TabPanel:
                box.Left -= TabsLeft * line;
                handle.DrawRect(box, DreamStylesheet.DefaultBackgroundColor);
                DrawEdge(handle, box, line, Light, SoftDarkShadow);
                box = DrawSunken(handle, new UIBox2(box.Left + 4 * line, box.Top + 2 * line, box.Right - 4 * line, box.Bottom - 4 * line), line);
                break;
            case Shape.Sunken:
                box = DrawSunken(handle, box, line);
                break;
            case Shape.Tab:
                box.Bottom += ExpandBottom * line;
                handle.DrawRect(new UIBox2(box.Left + line, box.Top + line, box.Right - line, box.Bottom), background);
                // Its top corners are cut off
                handle.DrawRect(new UIBox2(box.Left + 2 * line, box.Top, box.Right - 2 * line, box.Top + 2 * line), Light);
                handle.DrawRect(new UIBox2(box.Left + line, box.Top + line, box.Left + 2 * line, box.Bottom), Light);
                handle.DrawRect(new UIBox2(box.Left, box.Top + 2 * line, box.Left + line, box.Bottom), Light);
                handle.DrawRect(new UIBox2(box.Right - 2 * line, box.Top + line, box.Right - line, box.Top + 2 * line), SoftDarkShadow);
                handle.DrawRect(new UIBox2(box.Right - 2 * line, box.Top + 2 * line, box.Right - line, box.Bottom), SoftShadow);
                handle.DrawRect(new UIBox2(box.Right - line, box.Top + 2 * line, box.Right, box.Bottom), SoftDarkShadow);
                return;
            case Shape.Splitter:
                box = DrawEdge(handle, box, line, Light, SoftDarkShadow);
                break;
            case Shape.StatusBar:
                handle.DrawRect(box, background);
                handle.DrawRect(new UIBox2(box.Left + line, box.Top + 2 * line, box.Right - 2 * line, box.Top + 4 * line), SoftShadow);
                handle.DrawRect(new UIBox2(box.Left + line, box.Bottom - 2 * line, box.Right - 2 * line, box.Bottom), Light);
                return;
        }

        handle.DrawRect(box, background);
    }

    private static UIBox2 DrawSoftRaised(DrawingHandleScreen handle, UIBox2 box, float line) {
        return DrawEdge(handle, DrawEdge(handle, box, line, Light, SoftDarkShadow), line, Light, SoftShadow);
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
            Shape.TabPanel => margin switch {
                Margin.Top => 4,
                Margin.Left => 6 - TabsLeft,
                _ => 6
            },
            Shape.Checked => 1,
            Shape.Splitter or Shape.StatusBar => 0,
            _ => 2
        };
    }
}
