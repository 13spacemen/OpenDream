using System.Linq;
using OpenDreamClient.Interface.Controls;
using OpenDreamClient.Interface.Controls.UI;
using OpenDreamShared.Interface.Descriptors;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.CustomControls;
using static Robust.Client.UserInterface.StylesheetHelpers;

namespace OpenDreamClient.Interface;

public static class DreamStylesheet {
    /// <summary>The theme attribute's value for <see cref="NanotrasenStylesheet"/></summary>
    public const string ThemeNanotrasen = "nanotrasen";

    private static readonly Color LightBackgroundColor = Color.FromHex("#F0F0F0");

    /// <summary>Whether the skin picked the Nanotrasen theme instead of the default look</summary>
    public static bool IsNanotrasen { get; private set; }

    /// <summary>The theme's colors and fonts a default window sets with its theme-* attributes</summary>
    public static ThemeSettings ThemeSettingsOf(WindowDescriptor window) {
        return new ThemeSettings {
            Button = window.ThemeButtonColor.Value,
            Checked = window.ThemeCheckedColor.Value,
            Background = window.ThemeBackgroundColor.Value,
            Panel = window.ThemePanelColor.Value,
            Border = window.ThemeBorderColor.Value,
            Text = window.ThemeTextColor.Value,
            Link = window.ThemeLinkColor.Value,
            Title = window.ThemeTitleColor.Value,
            Heading = window.ThemeHeadingColor.Value,
            Font = window.ThemeFont.Value,
            TitleFont = window.ThemeTitleFont.Value,
            SquareCorners = window.ThemeCorners.Value.Trim().Equals("square", StringComparison.OrdinalIgnoreCase)
        };
    }

    /// <summary>The background of panes and controls the skin gives no color</summary>
    public static Color DefaultBackgroundColor => IsNanotrasen ? NanotrasenStylesheet.PaneColor : LightBackgroundColor;

    /// <summary>The color of text the skin gives no color</summary>
    public static Color DefaultTextColor => IsNanotrasen ? NanotrasenStylesheet.TextColor : Color.Black;

    /// <summary>
    /// Style class for an info control's tabs once the skin has given them a tab-background-color
    /// </summary>
    public const string StyleClassThemedTabs = "DMFThemedTabs";

    /// <summary>
    /// Style class for an input control once the skin has given it a background-color or text-color
    /// </summary>
    public const string StyleClassThemedInput = "DMFThemedInput";

    /// <summary>
    /// Style class for the text of a window's status bar
    /// </summary>
    public const string StyleClassStatusBar = "DMFStatusBar";

    /// <summary>Style class for the panel of a menu</summary>
    public const string StyleClassMenu = "DMFMenu";

    /// <summary>Style class for the panel of the menu of atoms under the mouse, which looks different</summary>
    public const string StyleClassAtomMenu = "DMFAtomMenu";

    /// <summary>Style class for the list in a prompt, and the text above it</summary>
    public const string StyleClassPromptList = "DMFPromptList";

    /// <summary>Style class for the one-line edit control in a prompt</summary>
    public const string StyleClassPromptEdit = "DMFPromptEdit";

    /// <summary>The background of what's selected</summary>
    public static readonly Color SelectionColor = Color.FromHex("#0078D7");

    /// <summary>Style class for the row of an entry in a menu, or a button that is one</summary>
    public const string StyleClassMenuItem = "DMFMenuItem";

    /// <summary>Style class for the text of a menu</summary>
    public const string StyleClassMenuText = "DMFMenuText";

    /// <summary>Style class for the button of a prompt that Enter presses</summary>
    public const string StyleClassDefaultButton = "DMFDefaultButton";

    /// <summary>Style class for the same button once the player has chosen it with the keyboard</summary>
    public const string StyleClassFocusedButton = "DMFFocusedButton";

    /// <summary>Style class for the text of an output control</summary>
    public const string StyleClassOutput = "DMFOutput";
    public const string StyleClassList = "DMFList";

    public static readonly Color MenuSeparatorColor = Color.FromHex("#D7D7D7");

    private static StyleRule[] _baseRules = [];
    private static StyleRule[]? _defaultRules, _nanotrasenRules;

    /// <summary>
    /// Switches the whole client to a skin's theme: "nanotrasen", or the default look for anything else.
    /// Comes before the skin's controls are made, since some of them build stylesheets of their own on this one.
    /// </summary>
    public static void SetTheme(IUserInterfaceManager uiManager, string? theme) {
        var nanotrasen = string.Equals(theme?.Trim(), ThemeNanotrasen, StringComparison.OrdinalIgnoreCase);
        if (nanotrasen == IsNanotrasen && _baseRules.Length > 0)
            return;

        if (!nanotrasen && NanotrasenStylesheet.SetTheme(NanotrasenStylesheet.DefaultSettings))
            _nanotrasenRules = null; // The next skin with the theme starts from Space Station 14's colors and fonts

        IsNanotrasen = nanotrasen;
        _baseRules = nanotrasen
            ? _nanotrasenRules ??= NanotrasenStylesheet.MakeRules()
            : _defaultRules ??= MakeDefaultRules();
        uiManager.Stylesheet = new Stylesheet(_baseRules);
    }

    /// <summary>
    /// Changes the colors and fonts of the "nanotrasen" theme, each to Space Station 14's for
    /// <see cref="Color.Transparent"/> or ""
    /// </summary>
    /// <returns>Whether the stylesheet changed, which controls with stylesheets of their own have to follow</returns>
    public static bool SetThemeSettings(IUserInterfaceManager uiManager, ThemeSettings settings) {
        if (!NanotrasenStylesheet.SetTheme(settings))
            return false;

        _nanotrasenRules = null;
        if (!IsNanotrasen)
            return false;

        _baseRules = _nanotrasenRules = NanotrasenStylesheet.MakeRules();
        uiManager.Stylesheet = new Stylesheet(_baseRules);
        return true;
    }

    /// <summary>
    /// A text color from the skin, or null for the theme's own. The skin's text-color defaults to black,
    /// which the dark theme takes for "no color": black text can't be read on it.
    /// </summary>
    public static Color? SkinTextColor(Color skinColor) {
        if (skinColor == Color.Transparent || (IsNanotrasen && skinColor == Color.Black))
            return null;

        return skinColor;
    }

    /// <summary>
    /// The default stylesheet with some rules added, for a control whose skin colors need styles RT has no overrides for
    /// </summary>
    public static Stylesheet Extend(params StyleRule[] rules) {
        return new Stylesheet(_baseRules.Concat(rules).ToArray());
    }

    /// <summary>
    /// Black or white, whichever reads better on the given background
    /// </summary>
    public static Color ContrastingTextColor(Color background) {
        return Luminance(background) > 0.5f ? Color.Black : Color.White;
    }

    /// <summary>
    /// Moves a color towards white if it's dark, or towards black if it's light.
    /// Used to derive borders and hover colors from a single skin color.
    /// </summary>
    public static Color Shade(Color color, float amount) {
        var target = Luminance(color) > 0.5f ? Color.Black : Color.White;

        return Color.InterpolateBetween(color, target, amount).WithAlpha(color.A);
    }

    private static float Luminance(Color color) {
        return 0.2126f * color.R + 0.7152f * color.G + 0.0722f * color.B;
    }

    /// <summary>
    /// Flat tab styles in the given colors, replacing the default textured tabs
    /// </summary>
    public static StyleRule MakeThemedTabRule(Color background, Color? textColor) {
        var border = Shade(background, 0.25f);
        var text = textColor ?? ContrastingTextColor(background);

        var active = new StyleBoxFlat {
            BackgroundColor = background,
            BorderColor = border,
            BorderThickness = new Thickness(1, 1, 1, 0),
            ContentMarginLeftOverride = 6,
            ContentMarginRightOverride = 6,
            ContentMarginBottomOverride = 5 // The selected button is positioned higher than the rest
        };

        var inactive = new StyleBoxFlat {
            BackgroundColor = Shade(background, 0.1f),
            BorderColor = border,
            BorderThickness = new Thickness(1, 1, 1, 0),
            ContentMarginLeftOverride = 6,
            ContentMarginRightOverride = 6,
            PaddingTop = 3 // Account for the active button's ContentMarginBottomOverride
        };

        return Element<TabContainer>().Class(StyleClassThemedTabs)
            .Prop(TabContainer.StylePropertyTabStyleBox, active)
            .Prop(TabContainer.StylePropertyTabStyleBoxInactive, inactive)
            .Prop(TabContainer.stylePropertyTabFontColor, text)
            .Prop(TabContainer.StylePropertyTabFontColorInactive, text);
    }

    /// <summary>
    /// Menu bar text and hover colors for a window whose skin gave it a background color
    /// </summary>
    public static StyleRule[] MakeThemedMenuBarRules(Color background, Color textColor) {
        return [
            new StyleRule(new SelectorChild(
                    new SelectorElement(typeof(WindowsMenuBar.Title), null, null, null),
                    new SelectorElement(typeof(Label), null, null, null)),
                [
                    new StyleProperty(Label.StylePropertyFontColor, textColor)
                ]),

            Element<WindowsMenuBar.Title>().Pseudo("hover")
                .Prop(PanelContainer.StylePropertyPanel, new StyleBoxFlat(Shade(background, 0.2f)))
        ];
    }

    /// <summary>
    /// A text input's box: a sunken border with the text and caret inset from it
    /// </summary>
    public static StyleBox MakeLineEditStyleBox(Color background) {
        return new StyleBoxBevel(StyleBoxBevel.Shape.Sunken, background) {
            ContentMarginLeftOverride = 2 + 2,
            ContentMarginTopOverride = 2,
            ContentMarginRightOverride = 2 + 1,
            ContentMarginBottomOverride = 2,
        };
    }

    /// <summary>
    /// A text input's text and caret in the given color, for the inputs with <see cref="StyleClassThemedInput"/>
    /// </summary>
    public static StyleRule MakeThemedInputRule<T>(Color textColor) where T : Control {
        return Element<T>().Class(StyleClassThemedInput)
            .Prop("font-color", textColor)
            .Prop(LineEdit.StylePropertyCursorColor, textColor); // Has the same name in a TextEdit
    }

    private static readonly Color MenuHoverColor = Color.FromHex("#F0F0F0");

    private static StyleBoxFlat MakeMenuStyleBox() {
        return new StyleBoxFlat {
            BackgroundColor = Color.FromHex("#F9F9F9"),
            BorderColor = Color.FromHex("#E5E5E5"),
            BorderThickness = new Thickness(1)
        };
    }

    private static StyleBoxMenuItem MakeMenuItemStyleBox(Color color) {
        return new StyleBoxMenuItem(color);
    }

    private static StyleBoxBevel MakePromptEditStyleBox() {
        return new StyleBoxBevel(StyleBoxBevel.Shape.Sunken, Color.White) {
            ContentMarginLeftOverride = 3,
            ContentMarginTopOverride = 3,
            ContentMarginRightOverride = 3,
            ContentMarginBottomOverride = 7
        };
    }

    public static Stylesheet Make() {
        IsNanotrasen = false;
        _baseRules = _defaultRules ??= MakeDefaultRules();
        return new Stylesheet(_baseRules);
    }

    private static StyleRule[] MakeDefaultRules() {
        var res = IoCManager.Resolve<IResourceCache>();
        var textureCloseButton = res.GetResource<TextureResource>("/Textures/Interface/cross.svg.png").Texture;
        var notoSansFont = res.GetResource<FontResource>("/Fonts/NotoSans-Regular.ttf");
        var notoSansBoldFont = res.GetResource<FontResource>("/Fonts/NotoSans-Bold.ttf");
        // BYOND has its controls in 8pt and its output in 9.75pt
        var controlFont = WindowsFont.Get(WindowsFont.SansSerif, 11) ?? (Font)new VectorFont(notoSansFont, 8);
        var outputFont = WindowsFont.Get(WindowsFont.SansSerif, 13) ?? (Font)new VectorFont(notoSansFont, 12);
        var menuFont = WindowsFont.Get(WindowsFont.Menu, 12) ?? (Font)new VectorFont(notoSansFont, 9);
        var notoSansBoldFont14 = new VectorFont(notoSansBoldFont, 14);

        var scrollBarTrack = new StyleBoxFlat(DefaultBackgroundColor);

        var tabButtonActive = new StyleBoxBevel(StyleBoxBevel.Shape.Tab, DefaultBackgroundColor) {
            ContentMarginTopOverride = 4,
            ContentMarginLeftOverride = 6,
            ContentMarginRightOverride = 6,
            ContentMarginBottomOverride = 3, // The selected button is positioned higher than the rest
            ExpandBottom = 1
        };

        var tabButtonInactive = new StyleBoxBevel(StyleBoxBevel.Shape.Tab, DefaultBackgroundColor) {
            ContentMarginTopOverride = 3,
            ContentMarginLeftOverride = 6,
            ContentMarginRightOverride = 6,
            ContentMarginBottomOverride = 2,
            PaddingTop = 2 // Account for the active button's ContentMarginBottomOverride
        };

        return [
            Element<WindowRoot>()
                .Prop(UIRoot.StylePropBackground, LightBackgroundColor),

            Element<PanelContainer>().Class("MapBackground")
                .Prop("panel", new StyleBoxFlat { BackgroundColor = Color. Black}),

            Element<PanelContainer>().Class(StyleClassAtomMenu).Prop("panel", new StyleBoxFlat {
                BackgroundColor = DefaultBackgroundColor,
                BorderColor = Color.FromHex("#A0A0A0"),
                BorderThickness = new Thickness(1)
            }),
            Element<PanelContainer>().Class(StyleClassMenu).Prop("panel", MakeMenuStyleBox()),

            Element<PanelContainer>().Class(ControlInfo.StyleClassDMFInfo)
                .Prop(PanelContainer.StylePropertyPanel, new StyleBoxFlat(LightBackgroundColor)),

            // Default font.
            Element()
                .Prop("font", controlFont)
                .Prop("font-color", Color.Black),

            // Scroll bars, which get thicker under the mouse
            Element<VScrollBar>()
                .Prop(ScrollBar.StylePropertyTrack, scrollBarTrack)
                .Prop(ScrollBar.StylePropertyGrabber, new StyleBoxScrollThumb(true, 2)),

            Element<VScrollBar>().Pseudo(ScrollBar.StylePseudoClassHover)
                .Prop(ScrollBar.StylePropertyGrabber, new StyleBoxScrollThumb(true, 6)),

            Element<VScrollBar>().Pseudo(ScrollBar.StylePseudoClassGrabbed)
                .Prop(ScrollBar.StylePropertyGrabber, new StyleBoxScrollThumb(true, 6)),

            // The edge of the output control's is outside of the control, so it's a pixel further to the right
            Element<VScrollBar>().Class(StyleClassOutput)
                .Prop(ScrollBar.StylePropertyTrack, new StyleBoxFlat(DefaultBackgroundColor) { Padding = new Thickness(1, 0, 0, 0) })
                .Prop(ScrollBar.StylePropertyGrabber, new StyleBoxScrollThumb(true, 2, 1)),

            Element<VScrollBar>().Class(StyleClassOutput).Pseudo(ScrollBar.StylePseudoClassHover)
                .Prop(ScrollBar.StylePropertyGrabber, new StyleBoxScrollThumb(true, 6, 1)),

            Element<VScrollBar>().Class(StyleClassOutput).Pseudo(ScrollBar.StylePseudoClassGrabbed)
                .Prop(ScrollBar.StylePropertyGrabber, new StyleBoxScrollThumb(true, 6, 1)),

            // In a list, that pixel is the list's own colour, also next to the selected entry
            Element<VScrollBar>().Class(StyleClassList)
                .Prop(ScrollBar.StylePropertyTrack, new StyleBoxFlat(DefaultBackgroundColor) { BorderColor = Color.White, BorderThickness = new Thickness(1, 0, 0, 0) })
                .Prop(ScrollBar.StylePropertyGrabber, new StyleBoxScrollThumb(true, 2, 1)),

            Element<VScrollBar>().Class(StyleClassList).Pseudo(ScrollBar.StylePseudoClassHover)
                .Prop(ScrollBar.StylePropertyGrabber, new StyleBoxScrollThumb(true, 6, 1)),

            Element<VScrollBar>().Class(StyleClassList).Pseudo(ScrollBar.StylePseudoClassGrabbed)
                .Prop(ScrollBar.StylePropertyGrabber, new StyleBoxScrollThumb(true, 6, 1)),

            Element<HScrollBar>()
                .Prop(ScrollBar.StylePropertyTrack, scrollBarTrack)
                .Prop(ScrollBar.StylePropertyGrabber, new StyleBoxScrollThumb(false, 2)),

            Element<HScrollBar>().Pseudo(ScrollBar.StylePseudoClassHover)
                .Prop(ScrollBar.StylePropertyGrabber, new StyleBoxScrollThumb(false, 6)),

            Element<HScrollBar>().Pseudo(ScrollBar.StylePseudoClassGrabbed)
                .Prop(ScrollBar.StylePropertyGrabber, new StyleBoxScrollThumb(false, 6)),

            // Window background default color.
            Element().Class(DefaultWindow.StyleClassWindowPanel)
                .Prop("panel", new StyleBoxFlat { BackgroundColor = Color.FromHex("#4A4A4A") }),

            // Window title properties
            Element().Class(DefaultWindow.StyleClassWindowTitle)
                // Color
                .Prop(Label.StylePropertyFontColor, Color.FromHex("#000000"))
                // Font
                .Prop(Label.StylePropertyFont, notoSansBoldFont14),

            // Window header color.
            Element().Class(DefaultWindow.StyleClassWindowHeader)
                .Prop(PanelContainer.StylePropertyPanel, new StyleBoxFlat {
                    BackgroundColor = Color.FromHex("#636396"), Padding = new Thickness(1, 1)
                }),

            // Window close button
            Element().Class(DefaultWindow.StyleClassWindowCloseButton)
                // Button texture
                .Prop(TextureButton.StylePropertyTexture, textureCloseButton)
                // Normal button color
                .Prop(Control.StylePropertyModulateSelf, Color.FromHex("#000000")),

            // Window close button hover color
            Element().Class(DefaultWindow.StyleClassWindowCloseButton).Pseudo(TextureButton.StylePseudoClassHover)
                .Prop(Control.StylePropertyModulateSelf, Color.FromHex("#505050")),

            // Window close button pressed color
            Element().Class(DefaultWindow.StyleClassWindowCloseButton).Pseudo(TextureButton.StylePseudoClassPressed)
                .Prop(Control.StylePropertyModulateSelf, Color.FromHex("#808080")),

            Element<ContainerButton>().Class(ContainerButton.StyleClassButton)
                .Prop(ContainerButton.StylePropertyStyleBox, new StyleBoxBevel(StyleBoxBevel.Shape.RaisedDialog, DefaultBackgroundColor)),

            Element<ContainerButton>().Class(ContainerButton.StyleClassButton, StyleClassDefaultButton)
                .Prop(ContainerButton.StylePropertyStyleBox, new StyleBoxBevel(StyleBoxBevel.Shape.DefaultDialog, DefaultBackgroundColor)),

            Element<ContainerButton>().Class(ContainerButton.StyleClassButton, StyleClassDefaultButton, StyleClassFocusedButton)
                .Prop(ContainerButton.StylePropertyStyleBox, new StyleBoxBevel(StyleBoxBevel.Shape.FocusedDialog, DefaultBackgroundColor)),

            Element<ContainerButton>().Class(ContainerButton.StyleClassButton).Pseudo(ContainerButton.StylePseudoClassPressed)
                .Prop(ContainerButton.StylePropertyStyleBox, new StyleBoxBevel(StyleBoxBevel.Shape.Pressed, DefaultBackgroundColor)),

            // DMF ControlButton
            Element<Label>().Class(ControlButton.StyleClassDMFButton)
                .Prop(Label.StylePropertyAlignMode, Label.AlignMode.Center)
                .Prop(Label.StylePropertyFont, controlFont),
            Element<Label>().Class(ControlButton.StyleClassDMFButton).Class(ControlButton.StyleClassDMFCheckBox)
                .Prop(Label.StylePropertyAlignMode, Label.AlignMode.Left),

            // Verbs in an info control
            Element<Label>().Class(VerbPanel.StyleClassDMFVerb)
                .Prop(Label.StylePropertyFont, controlFont),

            // Stat lines in an info control
            Element<RichTextLabel>().Class(StatPanel.StyleClassDMFStat)
                .Prop(Label.StylePropertyFont, controlFont),

            // Text in an output control
            Element<RichTextLabel>().Class(StyleClassOutput)
                .Prop(Label.StylePropertyFont, outputFont),

            // DMF window's status bar
            Element<Label>().Class(StyleClassStatusBar)
                .Prop(Label.StylePropertyFont, menuFont),

            // CheckBox unchecked
            Element<TextureRect>().Class(CheckBox.StyleClassCheckBox)
                .Prop(TextureRect.StylePropertyTexture, Texture.Black), // TODO: Add actual texture instead of this.

            // CheckBox unchecked
            Element<TextureRect>().Class(CheckBox.StyleClassCheckBox, CheckBox.StyleClassCheckBoxChecked)
                .Prop(TextureRect.StylePropertyTexture, Texture.White), // TODO: Add actual texture instead of this.

            // LineEdit
            Element<LineEdit>()
                // background color
                .Prop(LineEdit.StylePropertyStyleBox, MakeLineEditStyleBox(Color.White))
                // default font color
                .Prop("font-color", Color.Black)
                .Prop("cursor-color", Color.Black),

            // Windows puts the text at the top of an edit control
            Element<LineEdit>().Class(StyleClassPromptEdit)
                .Prop(LineEdit.StylePropertyStyleBox, MakePromptEditStyleBox()),

            // LineEdit non-editable text color
            Element<LineEdit>().Class(LineEdit.StyleClassLineEditNotEditable)
                .Prop("font-color", Color.FromHex("#363636")),

            // LineEdit placeholder text color
            Element<LineEdit>().Pseudo(LineEdit.StylePseudoClassPlaceholder)
                .Prop("font-color", Color.FromHex("#7d7d7d")),

            // TextEdit
            Element<TextEdit>()
                // default font color
                .Prop("font-color", Color.Black)
                .Prop("cursor-color", Color.Black),

            // ItemList selected item
            Element<ItemList>()
                .Prop(ItemList.StylePropertyBackground, new StyleBoxBevel(StyleBoxBevel.Shape.Sunken, Color.White))
                .Prop(ItemList.StylePropertyItemBackground, new StyleBoxFlat {
                    ContentMarginLeftOverride = 4,
                    ContentMarginRightOverride = 8,
                    Padding = new Thickness(2, 2, 1, 1)
                })
                .Prop(ItemList.StylePropertySelectedItemBackground, new StyleBoxFlat {
                    BackgroundColor = Color.FromHex("#0078D7"),
                    // this is INTENDED do not make the overrides a padding
                    ContentMarginLeftOverride = 4,
                    ContentMarginRightOverride = 8,
                    Padding = new Thickness(2, 2, 1, 1)
                })
                .Prop(ItemList.StylePropertyDisabledItemBackground, new StyleBoxFlat {
                    ContentMarginLeftOverride = 4,
                    ContentMarginRightOverride = 8,
                    Padding = new Thickness(2, 2, 1, 1)
                }),

            // The list in a prompt has no space between its entries
            Element<ItemList>().Class(StyleClassPromptList)
                .Prop(ItemList.StylePropertyBackground, new StyleBoxFlat { BackgroundColor = Color.White })
                .Prop(ItemList.StylePropertyItemBackground, new StyleBoxListItem(Color.Transparent))
                .Prop(ItemList.StylePropertySelectedItemBackground, new StyleBoxListItem(SelectionColor)),

            Element().Class(StyleClassPromptList)
                .Prop("font", menuFont),

            // TabContainer
            Element<TabContainer>()
                .Prop(TabContainer.StylePropertyPanelStyleBox, new StyleBoxBevel(StyleBoxBevel.Shape.TabPanel, LightBackgroundColor))
                // Active tab style
                .Prop(TabContainer.StylePropertyTabStyleBox, tabButtonActive)
                // Inactive tab style
                .Prop(TabContainer.StylePropertyTabStyleBoxInactive, tabButtonInactive)
                .Prop(TabContainer.stylePropertyTabFontColor, Color.Black)
                .Prop(TabContainer.StylePropertyTabFontColorInactive, Color.Black)
                .Prop("font", controlFont),

            //BarControl - composed of ProgressBar and Slider
            Element<ProgressBar>()
                .Prop(ProgressBar.StylePropertyBackground, new StyleBoxFlat { BackgroundColor = Color.LightGray, BorderThickness = new Thickness(1), BorderColor = Color.Black})
                .Prop(ProgressBar.StylePropertyForeground, new StyleBoxFlat { BackgroundColor = Color.Transparent, BorderThickness = new Thickness(1), BorderColor = Color.Black}),
            Element<Slider>()
                .Prop(Slider.StylePropertyBackground, new StyleBoxFlat { BackgroundColor = Color.Transparent, BorderThickness = new Thickness(1), BorderColor = Color.Black})
                .Prop(Slider.StylePropertyForeground, new StyleBoxFlat { BackgroundColor = Color.LightGray, BorderThickness = new Thickness(1), BorderColor = Color.Black})
                .Prop(Slider.StylePropertyGrabber, new StyleBoxFlat { BackgroundColor = Color.Transparent, BorderThickness = new Thickness(1), BorderColor = Color.Black, ContentMarginLeftOverride=10, ContentMarginRightOverride=10})
                .Prop(Slider.StylePropertyFill, new StyleBoxFlat { BackgroundColor = Color.Transparent, BorderThickness = new Thickness(0), BorderColor = Color.Black}),

            // Menus, and the names of the menus in a menu bar
            Element<Label>().Class(StyleClassMenuText)
                .Prop(Label.StylePropertyFont, menuFont),

            Element<WindowsMenuBar.Title>().Pseudo("hover")
                .Prop(PanelContainer.StylePropertyPanel, new StyleBoxMenuItem(Color.FromHex("#F9F9F9"), 0)),

            Element<PanelContainer>().Class(StyleClassMenuItem)
                .Prop(PanelContainer.StylePropertyPanel, MakeMenuItemStyleBox(Color.Transparent)),

            Element<PanelContainer>().Class(StyleClassMenuItem).Pseudo("hover")
                .Prop(PanelContainer.StylePropertyPanel, MakeMenuItemStyleBox(MenuHoverColor)),

            Element<ContainerButton>().Class(ContainerButton.StyleClassButton, StyleClassMenuItem)
                .Prop(ContainerButton.StylePropertyStyleBox, MakeMenuItemStyleBox(Color.Transparent)),

            Element<ContainerButton>().Class(ContainerButton.StyleClassButton, StyleClassMenuItem).Pseudo(ContainerButton.StylePseudoClassHover)
                .Prop(ContainerButton.StylePropertyStyleBox, MakeMenuItemStyleBox(MenuHoverColor)),

            Element<ContainerButton>().Class(ContainerButton.StyleClassButton, StyleClassMenuItem).Pseudo(ContainerButton.StylePseudoClassPressed)
                .Prop(ContainerButton.StylePropertyStyleBox, MakeMenuItemStyleBox(MenuHoverColor)),
        ];
    }
}
