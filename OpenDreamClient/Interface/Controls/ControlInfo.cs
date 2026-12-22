using System.Linq;
using OpenDreamShared.Network.Messages;
using OpenDreamClient.Input;
using OpenDreamClient.Interface.Controls.UI;
using OpenDreamShared.Interface.Descriptors;
using OpenDreamClient.Interface.Html;
using OpenDreamShared.Dream;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Input;
using Robust.Shared.Network;
using Robust.Shared.Utility;

namespace OpenDreamClient.Interface.Controls;

[Virtual]
internal class InfoPanel : Control {
    public string PanelName { get; }

    protected InfoPanel(string name) {
        PanelName = name;
        TabContainer.SetTabTitle(this, name);
    }

    public virtual void UpdateElementDescriptor(ControlDescriptorInfo descriptor) {
    }
}

internal sealed class StatPanel : InfoPanel {
    public const string StyleClassDMFStat = "DMFStat";

    private sealed class StatEntry {
        public readonly RichTextLabel NameLabel = new() {
            VerticalAlignment = VAlignment.Top,
            StyleClasses = { StyleClassDMFStat }
        };

        /// <summary>The value, after its icon if it's an atom. A click on either clicks the atom.</summary>
        public readonly BoxContainer ValueCell;

        private readonly RichTextLabel _valueLabel = new() {
            VerticalAlignment = VAlignment.Top,
            HorizontalExpand = true,
            StyleClasses = { StyleClassDMFStat }
        };
        private readonly StatIcon _valueIcon = new();
        private readonly ControlInfo _owner;
        private readonly IEntitySystemManager _entitySystemManager;
        private readonly FormattedMessage _nameText = new();
        private readonly FormattedMessage _valueText = new();
        private string _name = string.Empty;
        private string _value = string.Empty;
        private string? _atomRef;
        private Color _textColor = Color.Black;

        public StatEntry(ControlInfo owner, IEntitySystemManager entitySystemManager) {
            _owner = owner;
            _entitySystemManager = entitySystemManager;

            // TODO: Change color when the mouse is hovering (if clickable)
            //       I couldn't find a way to do this without recreating the FormattedMessage
            ValueCell = new BoxContainer {
                Orientation = BoxContainer.LayoutOrientation.Horizontal,
                MouseFilter = MouseFilterMode.Stop,
                Children = { _valueIcon, _valueLabel }
            };
            ValueCell.OnKeyBindDown += OnKeyBindDown;
            ValueCell.OnMouseEntered += _ => _owner.Window?.SetStatus(_atomRef != null ? _valueText.ToString() : string.Empty);
            ValueCell.OnMouseExited += _ => _owner.Window?.SetStatus(string.Empty);
            if (_owner.InfoDescriptor.TextColor.Value != Color.Black) {
                _textColor = _owner.InfoDescriptor.TextColor.Value;
            }
        }

        public void Clear() {
            _atomRef = null;
            _valueIcon.SetAppearance(0);
            _nameText.Clear();
            _valueText.Clear();

            NameLabel.SetMessage(_nameText);
            _valueLabel.SetMessage(_valueText);
        }

        public void SetTextColor(Color textColor) {
            if (_textColor == textColor)
                return;

            _textColor = textColor;
            UpdateLabels();
        }

        public void SetLabels(string name, string value, string? atomRef, uint appearanceId) {
            // TODO: Tabs should align with each other.
            //       Probably should be done by RT, but it just ignores them currently.
            _name = name.Replace("\t", "    ");
            _value = value.Replace("\t", "    ");
            _atomRef = atomRef;
            _valueIcon.SetAppearance(appearanceId);

            UpdateLabels();
        }

        private void UpdateLabels() {
            _nameText.Clear();
            _valueText.Clear();

            // Use the default color and font
            _nameText.PushColor(_textColor);
            _valueText.PushColor(_textColor);
            _nameText.PushTag(new MarkupNode("font", null, null));
            _valueText.PushTag(new MarkupNode("font", null, null));

            if (_owner.InfoDescriptor.AllowHtml.Value) {
                // TODO: Look into using RobustToolbox's markup parser once it's customizable enough
                HtmlParser.Parse(_name, _nameText);
                HtmlParser.Parse(_value, _valueText);
            } else {
                _nameText.AddText(_name);
                _valueText.AddText(_value);
            }

            NameLabel.SetMessage(_nameText);
            _valueLabel.SetMessage(_valueText);
        }

        private void OnKeyBindDown(GUIBoundKeyEventArgs e) {
            if (e.Function != EngineKeyFunctions.Use && e.Function != OpenDreamKeyFunctions.MouseMiddle &&
                e.Function != EngineKeyFunctions.TextCursorSelect)
                return;
            if (_atomRef == null)
                return;
            if (!_entitySystemManager.TryGetEntitySystem(out MouseInputSystem? mouseInputSystem))
                return;

            e.Handle();
            mouseInputSystem.HandleStatClick(_atomRef, e.Function == EngineKeyFunctions.UIRightClick, e.Function == OpenDreamKeyFunctions.MouseMiddle);
        }
    }

    private readonly ControlInfo _owner;
    private readonly IEntitySystemManager _entitySystemManager;
    private readonly GridContainer _grid;
    private readonly List<StatEntry> _entries = new();

    public StatPanel(ControlInfo owner, IEntitySystemManager entitySystemManager, string name) : base(name) {
        _owner = owner;
        _entitySystemManager = entitySystemManager;
        _grid = new() {
            Columns = 2
        };

        var scrollViewer = new ScrollContainer() {
            HScrollEnabled = false,
            Children = { _grid }
        };

        AddChild(scrollViewer);
    }

    public override void UpdateElementDescriptor(ControlDescriptorInfo descriptor) {
        base.UpdateElementDescriptor(descriptor);
        var textColor = (descriptor.TextColor.Value != Color.Transparent) ? descriptor.TextColor.Value : Color.Black;
        foreach (var entry in _entries) {
            entry.SetTextColor(textColor);
        }
    }

    public void UpdateLines(List<(string Name, string Value, string? AtomRef, uint AppearanceId)> lines) {
        for (int i = 0; i < Math.Max(_entries.Count, lines.Count); i++) {
            var entry = GetEntry(i);

            if (i < lines.Count) {
                var line = lines[i];

                entry.SetLabels(line.Name, line.Value, line.AtomRef, line.AppearanceId);
            } else {
                entry.Clear();
            }
        }
    }

    private StatEntry GetEntry(int index) {
        // Expand the entries if there aren't enough
        if (_entries.Count <= index) {
            for (int i = _entries.Count; i <= index; i++) {
                var entry = new StatEntry(_owner, _entitySystemManager);

                _grid.AddChild(entry.NameLabel);
                _grid.AddChild(entry.ValueCell);
                _entries.Add(entry);
            }
        }

        return _entries[index];
    }
}

internal sealed partial class VerbPanel : InfoPanel {
    public const string StyleClassDMFVerb = "DMFVerb";
    public static readonly string DefaultVerbPanel = "Commands"; // TODO: default_verb_category

    [Dependency] private IEntitySystemManager _entitySystemManager = default!;
    private readonly ClientVerbSystem? _verbSystem;

    private readonly VerbPanelGrid _grid;
    private readonly Dictionary<string, Button> _verbButtons = new();

    private Color _highlightColor;
    private Color _textColor;

    public VerbPanel(string name) : base(name) {
        IoCManager.InjectDependencies(this);
        _entitySystemManager.TryGetEntitySystem(out _verbSystem);

        var scrollContainer = new ScrollContainer {
            HScrollEnabled = false
        };

        _grid = new VerbPanelGrid {
            HorizontalAlignment = HAlignment.Left,
            VerticalAlignment = VAlignment.Top
        };

        scrollContainer.AddChild(_grid);
        AddChild(scrollContainer);
    }

    public override void UpdateElementDescriptor(ControlDescriptorInfo descriptor) {
        base.UpdateElementDescriptor(descriptor);

        _highlightColor = descriptor.HighlightColor.Value;
        _textColor = (descriptor.TextColor.Value != Color.Transparent) ? descriptor.TextColor.Value : Color.Black;

        foreach (var child in _grid.Children) {
            if (child is not Button button)
                continue;

            button.Label.FontColorOverride = _textColor;
        }
    }

    public void RefreshVerbs(IEnumerable<(int, ClientObjectReference, VerbSystem.VerbInfo)> verbs) {
        var panelVerbs = verbs
            .Where(v => v.Item3.GetCategoryOrDefault(DefaultVerbPanel) == PanelName)
            .DistinctBy(v => v.Item3.Name) // Any number of objects can have the same verb
            .Order(VerbNameComparer.OrdinalInstance)
            .ToArray();

        // Before adding any, so that those are put in the right place
        var names = panelVerbs.Select(v => v.Item3.Name).ToHashSet();
        foreach (var name in _verbButtons.Keys) {
            if (names.Contains(name)) continue;

            _grid.RemoveChild(_verbButtons[name]);
            _verbButtons.Remove(name);
        }

        var gridIndex = 0;
        foreach (var (_, _, verbInfo) in panelVerbs) {
            if (!_verbButtons.ContainsKey(verbInfo.Name)) {
                var verbButton = new Button {
                    Margin = new Thickness(2, 2, 2, 6),
                    Text = verbInfo.Name.Replace('_', ' ') // As in BYOND
                };

                verbButton.Label.AddStyleClass(StyleClassDMFVerb);
                verbButton.Label.Margin = new Thickness(3, 0, 15, 0); // Fits about as many verbs as BYOND does
                verbButton.Label.FontColorOverride = _textColor;
                verbButton.StyleBoxOverride = new StyleBoxEmpty();

                verbButton.OnButtonDown += _ => {
                    _verbSystem?.ExecuteVerb(verbInfo.GetCommandName(), []);
                };

                verbButton.OnMouseEntered += _ => {
                    verbButton.Label.FontColorOverride = _highlightColor;
                };

                verbButton.OnMouseExited += _ => {
                    verbButton.Label.FontColorOverride = _textColor;
                };

                _verbButtons[verbInfo.Name] = verbButton;
                _grid.AddChild(verbButton);
                verbButton.SetPositionInParent(gridIndex);
            }

            gridIndex++;
        }
    }
}

/// <summary>
/// The tabs of an INFO control. Lays out everything in them anew when the pane they're in is put back in a window.
/// </summary>
/// <remarks>
/// What changes while a control is out of the window is never laid out: the UI manager drops the update, and takes
/// the control for one that's still waiting for it from then on. RT restyles what's put in a window, which has it all
/// laid out again, but not below a control with a stylesheet of its own, as these tabs have in a skin's colors.
/// </remarks>
internal sealed class InfoTabContainer : TabContainer {
    protected override void EnteredTree() {
        base.EnteredTree();
        InvalidateLayout(this);
    }

    private static void InvalidateLayout(Control control) {
        control.InvalidateMeasure();
        control.InvalidateArrange();
        foreach (var child in control.Children)
            InvalidateLayout(child);
    }
}

public sealed partial class ControlInfo : InterfaceControl {
    public static readonly string StyleClassDMFInfo = "DMFInfo";

    public ControlDescriptorInfo InfoDescriptor => (ControlDescriptorInfo)ControlDescriptor;

    [Dependency] private IClientNetManager _netManager = default!;
    [Dependency] private IEntitySystemManager _entitySystemManager = default!;

    private PanelContainer _container;
    private TabContainer _tabControl;
    private readonly Dictionary<string, StatPanel> _statPanels = new();
    private readonly SortedDictionary<string, VerbPanel> _verbPanels = new();

    /// <summary>
    /// The panel on top. TabContainer only knows the index of its tab, which changes as panels come and go.
    /// </summary>
    private InfoPanel? _topPanel;

    /// <summary>
    /// Whether the game or the player chose the panel on top, rather than it being the first one
    /// </summary>
    private bool _topPanelChosen;

    /// <summary>
    /// The panel the game has set client.statpanel to, until it's on top. Games can do so before the Stat() that adds it.
    /// </summary>
    private string? _chosenPanel;

    private bool _defaultPanelSent;
    private bool _shownByGame;
    private (Color, Color?)? _tabTheme;

    public ControlInfo(ControlDescriptor controlDescriptor, ControlWindow window) : base(controlDescriptor, window) {
        IoCManager.InjectDependencies(this);
    }

    protected override Control CreateUIElement() {
        _container = new PanelContainer {
            Children = {
                (_tabControl = new InfoTabContainer {
                    Margin = new Thickness(4, 0, 2, 2)
                })
            },
            StyleClasses = { StyleClassDMFInfo }
        };

        _tabControl.OnTabChanged += OnSelectionChanged;

        return _container;
    }

    protected override void UpdateElementDescriptor() {
        base.UpdateElementDescriptor();

        _container.PanelOverride = (InfoDescriptor.TabBackgroundColor.Value != Color.Transparent)
            ? new StyleBoxFlat(InfoDescriptor.TabBackgroundColor.Value)
            : null;
        _tabControl.PanelStyleBoxOverride = new StyleBoxBevel(StyleBoxBevel.Shape.TabPanel, (InfoDescriptor.BackgroundColor.Value != Color.Transparent)
            ? InfoDescriptor.BackgroundColor.Value
            : Color.White);
        _tabControl.TabFontColorOverride = (InfoDescriptor.TabTextColor.Value != Color.Transparent)
            ? InfoDescriptor.TabTextColor.Value
            : null;
        _tabControl.TabFontColorInactiveOverride = (InfoDescriptor.TabTextColor.Value != Color.Transparent)
            ? InfoDescriptor.TabTextColor.Value
            : null;
        UpdateTabTheme();

        foreach (var panel in _statPanels.Values)
            panel.UpdateElementDescriptor(InfoDescriptor);
        foreach (var panel in _verbPanels.Values)
            panel.UpdateElementDescriptor(InfoDescriptor);
    }

    /// <summary>
    /// The default tabs are light boxes that don't take tab-background-color,
    /// so a skin that sets it gets flat tabs drawn in its colors instead
    /// </summary>
    private void UpdateTabTheme() {
        var tabBackground = InfoDescriptor.TabBackgroundColor.Value;
        var tabText = (InfoDescriptor.TabTextColor.Value != Color.Transparent) ? InfoDescriptor.TabTextColor.Value : (Color?)null;
        var theme = (tabBackground != Color.Transparent) ? (tabBackground, tabText) : ((Color, Color?)?)null;
        if (theme == _tabTheme)
            return;

        _tabTheme = theme;
        if (theme is { } t) {
            _tabControl.AddStyleClass(DreamStylesheet.StyleClassThemedTabs);
            _tabControl.Stylesheet = DreamStylesheet.Extend(DreamStylesheet.MakeThemedTabRule(t.Item1, t.Item2));
        } else {
            _tabControl.RemoveStyleClass(DreamStylesheet.StyleClassThemedTabs);
            _tabControl.Stylesheet = null;
        }
    }

    public void RefreshVerbs(ClientVerbSystem verbSystem) {
        IEnumerable<(int, ClientObjectReference, VerbSystem.VerbInfo)> verbs = verbSystem.GetExecutableVerbs();

        foreach (var (_, _, verb) in verbs) {
            var category = verb.GetCategoryOrDefault(VerbPanel.DefaultVerbPanel);

            if (!HasVerbPanel(category)) {
                CreateVerbPanel(category);
            }
        }

        foreach (var panel in _verbPanels) {
            _verbPanels[panel.Key].RefreshVerbs(verbs);
        }
    }

    public void SelectStatPanel(string statPanelName) {
        _chosenPanel = statPanelName;
        ShowTopPanel();
    }

    public void UpdateStatPanels(MsgUpdateStatPanels pUpdateStatPanels) {
        //Remove any panels the packet doesn't contain
        foreach (KeyValuePair<string, StatPanel> existingPanel in _statPanels) {
            if (!pUpdateStatPanels.StatPanels.ContainsKey(existingPanel.Key)) {
                SetTab(0); // Its index has to stay within the tabs that are left
                _tabControl.RemoveChild(existingPanel.Value);
                _statPanels.Remove(existingPanel.Key);
            }
        }

        UpdateShownByGame();
        ShowTopPanel();

        foreach (var updatingPanel in pUpdateStatPanels.StatPanels) {
            if (!_statPanels.TryGetValue(updatingPanel.Key, out var panel)) {
                panel = CreateStatPanel(updatingPanel.Key);
            }

            panel.UpdateLines(updatingPanel.Value);
        }

        // Tell the server we're ready to receive data
        if (!_defaultPanelSent && _tabControl.ChildCount > 0)
            SendTopPanel();
    }

    public bool HasVerbPanel(string name) {
        return _verbPanels.ContainsKey(name);
    }

    public void CreateVerbPanel(string name) {
        var panel = new VerbPanel(name);
        panel.UpdateElementDescriptor(InfoDescriptor);
        _verbPanels.Add(name, panel);
        AddPanel(panel, _statPanels.Count + _verbPanels.Keys.TakeWhile(other => other != name).Count());
    }

    private StatPanel CreateStatPanel(string name) {
        var panel = new StatPanel(this, _entitySystemManager, name);
        panel.Margin = new Thickness(20, 2);
        panel.UpdateElementDescriptor(InfoDescriptor);
        _statPanels.Add(name, panel);
        AddPanel(panel, _statPanels.Count - 1);
        return panel;
    }

    private void AddPanel(InfoPanel panel, int position) {
        _tabControl.AddChild(panel);
        panel.SetPositionInParent(position);
        UpdateShownByGame();
        ShowTopPanel();
    }

    /// <summary>
    /// Puts the panel the game chose on top if it's there. Otherwise the one on top stays, or the first one replaces it
    /// if it's gone.
    /// </summary>
    private void ShowTopPanel() {
        if (_tabControl.ChildCount == 0)
            return;

        InfoPanel? top = null;
        if (_chosenPanel != null) {
            top = _statPanels.GetValueOrDefault(_chosenPanel) ?? (InfoPanel?)_verbPanels.GetValueOrDefault(_chosenPanel);
            if (top != null) {
                _chosenPanel = null;
                _topPanelChosen = true;
            }
        }

        // Verb panels can be there before the first stat panels, which go before them.
        // One that's only on top because it was the first gives way.
        if (top == null && _topPanel?.Parent == _tabControl && (_topPanelChosen || _topPanel is StatPanel))
            top = _topPanel;

        if (top == null) {
            top = (InfoPanel)_tabControl.GetChild(0);
            _topPanelChosen = false;
        }

        SetTab(top.GetPositionInParent());
        foreach (var panel in _tabControl.Children)
            panel.Visible = panel == top; // TabContainer only does this when the index changes

        if (top == _topPanel)
            return;

        _topPanel = top;
        if (_defaultPanelSent)
            SendTopPanel();
    }

    /// <summary>
    /// Changes the tab that's showing without taking it for the player's choice
    /// </summary>
    private void SetTab(int tabIndex) {
        _tabControl.OnTabChanged -= OnSelectionChanged;
        _tabControl.CurrentTab = tabIndex;
        _tabControl.OnTabChanged += OnSelectionChanged;
    }

    private void OnSelectionChanged(int tabIndex) {
        _topPanel = (InfoPanel)_tabControl.GetChild(tabIndex);
        _chosenPanel = null;
        _topPanelChosen = true;
        SendTopPanel();
    }

    /// <summary>
    /// Tells the server which panel to send the lines of
    /// </summary>
    private void SendTopPanel() {
        _defaultPanelSent = true;
        _netManager.ClientSendMessage(new MsgSelectStatPanel { StatPanel = _topPanel!.PanelName });
    }

    /// <summary>
    /// Like BYOND, the game "shows" the info control once it has any stat or verb panels, and hides it when it has none.
    /// on-show and on-hide run on those changes, not when the control is created,
    /// so a skin can use them to put the info control's pane on screen only when there's something in it.
    /// </summary>
    private void UpdateShownByGame() {
        var shown = _statPanels.Count > 0 || _verbPanels.Count > 0;
        if (shown == _shownByGame)
            return;

        _shownByGame = shown;
        if (shown)
            OnShowEvent();
        else
            OnHideEvent();
    }

    public void OnShowEvent() {
        ControlDescriptorInfo controlDescriptor = (ControlDescriptorInfo)ControlDescriptor;
        if (!string.IsNullOrWhiteSpace(controlDescriptor.OnShowCommand.Value)) {
            InterfaceManager.RunCommand(controlDescriptor.OnShowCommand.AsRaw());
        }
    }

    public void OnHideEvent() {
        ControlDescriptorInfo controlDescriptor = (ControlDescriptorInfo)ControlDescriptor;
        if (!string.IsNullOrWhiteSpace(controlDescriptor.OnHideCommand.Value)) {
            InterfaceManager.RunCommand(controlDescriptor.OnHideCommand.AsRaw());
        }
    }
}

internal sealed class VerbNameComparer(bool ordinal) : IComparer<(int, ClientObjectReference, VerbSystem.VerbInfo)> {
    // Verbs are displayed alphabetically with uppercase coming first (BYOND behavior)
    public static VerbNameComparer OrdinalInstance = new(true);

    // Verbs are displayed alphabetically according to the user's culture
    public static VerbNameComparer CultureInstance = new(false);

    public int Compare((int, ClientObjectReference, VerbSystem.VerbInfo) a,
        (int, ClientObjectReference, VerbSystem.VerbInfo) b) =>
        string.Compare(a.Item3.Name, b.Item3.Name, ordinal ? StringComparison.Ordinal : StringComparison.CurrentCulture);
}
