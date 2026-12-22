using OpenDreamShared.Interface.Descriptors;
using OpenDreamShared.Interface.DMF;
using OpenDreamClient.Interface.Controls.UI;
using Robust.Shared.Serialization.Manager;

namespace OpenDreamClient.Interface;

public sealed class InterfaceMenu : InterfaceElement {
    public readonly Dictionary<string, MenuElement> MenuElementsById = new();
    public readonly Dictionary<string, MenuElement> MenuElementsByName = new();
    public readonly WindowsMenuBar MenuBar = new();

    private readonly bool _pauseMenuCreation;

    public InterfaceMenu(MenuDescriptor descriptor) : base(descriptor) {
        _pauseMenuCreation = true;
        foreach (MenuElementDescriptor menuElement in descriptor.Elements) {
            AddChild(menuElement);
        }

        _pauseMenuCreation = false;
        CreateMenu();
    }

    public void SetGroupChecked(string group, string id) {
        foreach (MenuElement menuElement in MenuElementsById.Values) {
            if (menuElement.ElementDescriptor is not MenuElementDescriptor menuElementDescriptor)
                continue;

            if (menuElementDescriptor.Group.AsRaw() == group) {
                menuElementDescriptor.IsChecked = new DMFPropertyBool(menuElementDescriptor.Id.AsRaw() == id);
            }
        }
    }

    public override void AddChild(ElementDescriptor descriptor) {
        if (descriptor is not MenuElementDescriptor elementDescriptor)
            throw new ArgumentException($"Attempted to add a {descriptor} to a menu", nameof(descriptor));

        MenuElement element;
        if (string.IsNullOrEmpty(elementDescriptor.Category.Value)) {
            element = new(elementDescriptor, this);
        } else {
            if (!MenuElementsById.TryGetValue(elementDescriptor.Category.Value, out var parentMenu) &&
                !MenuElementsByName.TryGetValue(elementDescriptor.Category.Value, out parentMenu)) {
                //if category is set but the parent element doesn't exist, create it
                var parentMenuDescriptor = new MenuElementDescriptor {
                    Id = elementDescriptor.Category,
                    Name = elementDescriptor.Category
                };

                parentMenu = new(parentMenuDescriptor, this);
                MenuElementsById.Add(parentMenu.Id.AsRaw(), parentMenu);
            }

            //now add this as a child
            element = new MenuElement(elementDescriptor, this);
            parentMenu.Children.Add(element);
        }

        MenuElementsById.Add(element.Id.AsRaw(), element);
        MenuElementsByName[element.MenuElementDescriptor.Name.AsRaw()] = element;
        CreateMenu(); // Update the menu to include the new child
    }

    private void CreateMenu() {
        if (_pauseMenuCreation)
            return;

        var menus = new List<MenuItem>();
        foreach (MenuElement menuElement in MenuElementsById.Values) {
            if (!string.IsNullOrEmpty(menuElement.Category.Value)) // We only want the root-level menus here
                continue;

            menus.Add(menuElement.CreateMenuItem());
        }

        MenuBar.SetMenus(menus);
    }

    public sealed class MenuElement(MenuElementDescriptor data, InterfaceMenu menu) : InterfaceElement(data) {
        public readonly List<MenuElement> Children = new();

        public MenuElementDescriptor MenuElementDescriptor => (MenuElementDescriptor) ElementDescriptor;
        public DMFPropertyString Category => MenuElementDescriptor.Category;
        public DMFPropertyString Command => MenuElementDescriptor.Command;

        public MenuItem CreateMenuItem() {
            string text = MenuElementDescriptor.Name.AsRaw();
            text = text.Replace("&", string.Empty); // TODO: Character after '&' becomes a selection shortcut

            if (Children.Count > 0)
                return new MenuItem(text, Children: Children.ConvertAll(child => child.CreateMenuItem()));

            return new MenuItem(text, MenuElementDescriptor.CanCheck.Value && MenuElementDescriptor.IsChecked.Value, () => {
                if(MenuElementDescriptor.CanCheck.Value)
                    if(!string.IsNullOrEmpty(MenuElementDescriptor.Group.Value))
                        menu.SetGroupChecked(MenuElementDescriptor.Group.Value, MenuElementDescriptor.Id.AsRaw());
                    else
                        MenuElementDescriptor.IsChecked = new DMFPropertyBool(!MenuElementDescriptor.IsChecked.Value);
                menu.CreateMenu();
                if(!string.IsNullOrEmpty(MenuElementDescriptor.Command.Value))
                    InterfaceManager.RunCommand(Command.AsRaw());
            });
        }

        public override void AddChild(ElementDescriptor descriptor) {
            // Set the child's category to this element
            // TODO: The "parent" and "category" attributes seem to be treated differently in BYOND; not the same thing.
            descriptor = ((MenuElementDescriptor) descriptor).WithCategory(IoCManager.Resolve<ISerializationManager>(), MenuElementDescriptor.Name);

            // Pass this on to the parent menu
            menu.AddChild(descriptor);
        }
    }
}
