using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using SLS.EditorUtilities;
using SLS.ListUtilities;
using SLS.ListUtilities.Editor;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace SLS.ObjectUtilities.Editor
{
    [CustomPropertyDrawer(typeof(HeaderComponentAttribute))]
    public class HeaderComponentDrawer : PropertyDrawer
    {
        public const float iconSize = 16;
        public const string headerClassName = "HeaderItem__Header";

        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            PropertyField main = new(property, preferredLabel);
            if (fieldInfo.GetCustomAttributeInFrontOrBack<GetButtonAttribute>() == null && fieldInfo.GetCustomAttributeInFrontOrBack<InlineComponentAttribute>() == null)
                main.RegisterDelayedBuildAndPropUpdate(property, () => GetButtonDrawer.CreateGetter(property, fieldInfo, main, null));
            VisualElement placeholder = new()
            {
                name = "Header Component Placeholder",
                style =
                {
                    position = Position.Absolute,
                    left = -10000,
                    width = Length.Percent(100),
                    minHeight = EditorGUIUtility.singleLineHeight,
                    opacity = 0
                }
            };

            ComponentHeader.Item item = new(property.propertyPath, fieldInfo.GetCustomAttributeInFrontOrBack<RequiredAttribute>() != null, main);
            placeholder.RegisterCallback<AttachToPanelEvent>(ev =>
            {
                VisualElement root = placeholder;
                while (root != null && !root.ClassListContains("unity-inspector-element__custom-inspector-container"))
                    root = root.parent;
                if (root == null) return;

                ComponentHeader header = root.Q<ComponentHeader>(null, headerClassName);
                if (header == null)
                {
                    header = new ComponentHeader(property.serializedObject.targetObject as MonoBehaviour, root);
                    header.AddTo(root);
                }

                placeholder.RemoveFromHierarchy();

                header.AddItem(item);
            });
            placeholder.Add(main);

            main.RegisterDelayedBuildAndPropUpdate(property, () =>
            {
                item.filledSource = () => true;
                item.iconSource = () =>
                {
                    EditorIconUtility.GetIcons(fieldInfo.FieldType, null, out Texture2D icon, out Texture2D secondary);
                    return (icon, secondary);
                };

                if (main.Q<SuperList>() is SuperList superList)
                {
                    item.filledSource = () => superList.Count > 0;
                    superList.OnCountChange += _ => item.UpdateVisuals();
                }
                else if (main.Q<PolymorphEditors.HeaderDrawer>() is PolymorphEditors.HeaderDrawer polymorph)
                {
                    item.filledSource = () => polymorph.currentType != null;
                    item.iconSource = () =>
                    {
                        EditorIconUtility.GetIcons(fieldInfo.FieldType, polymorph.value, out Texture2D icon, out Texture2D secondary);
                        return (icon, secondary);
                    };
                    polymorph.OnBuild += item.UpdateVisuals;
                }
                else if (main.Q<ListView>() is ListView listView)
                {
                    item.filledSource = () => listView.itemsSource != null && listView.itemsSource.Count > 0;
                    item.iconSource = () =>
                    {
                        EditorIconUtility.GetIcons(fieldInfo.FieldType, null, out Texture2D icon, out Texture2D secondary);
                        return (icon, secondary);
                    };
                    listView.itemsAdded += _ => item.schedule.Execute(ev => item.UpdateVisuals());
                    listView.itemsRemoved += _ => item.schedule.Execute(ev => item.UpdateVisuals());
                }
                else if (main.Q<ObjectField>() is ObjectField objectField)
                {
                    item.filledSource = () => objectField.value != null;
                    item.iconSource = () =>
                    {
                        EditorIconUtility.GetIcons(fieldInfo.FieldType, objectField.value, out Texture2D icon, out Texture2D secondary);
                        return (icon, secondary);
                    };
                    objectField.RegisterValueChangedCallback(_ => item.UpdateVisuals());
                }

                placeholder.RemoveFromHierarchy();
                item.UpdateVisuals();
            });

            return placeholder;
        }

        public class ComponentHeader : VisualElement
        {
            public ComponentHeader(MonoBehaviour behavior, VisualElement context)
            {
                this.behavior = behavior;
                this.context = context;

                name = "superHeader";
                this.AddToClassList(headerClassName);
                style.flexGrow = 1f;
                style.height = iconSize + 10;
                style.marginTop = -4;
                style.borderBottomWidth = 2;
                style.borderLeftWidth = 0;
                style.borderRightWidth = 0;
                style.borderBottomColor = 0.1294118f.Gray();
                style.backgroundColor = 0.24f.Gray();
                style.marginLeft = -15;
                style.marginRight = -6;
                style.paddingLeft = 13;
                style.flexDirection = FlexDirection.Row;

                PropertyHolder = new VisualElement();
                PropertyHolder.style.minHeight = 4;
                PropertyHolder.style.flexGrow = 1f;
                PropertyHolder.style.flexShrink = 1f;
                PropertyHolder.style.borderTopWidth = 0;
                PropertyHolder.style.borderRightWidth = 0;
                PropertyHolder.style.borderLeftWidth = 2;
                PropertyHolder.style.borderBottomWidth = 2;
                PropertyHolder.style.borderBottomLeftRadius = 8;
                PropertyHolder.style.backgroundColor = Color.clear;
                PropertyHolder.style.borderBottomColor = 0.1294118f.Gray();
                PropertyHolder.style.borderLeftColor = 0.1294118f.Gray();
                PropertyHolder.style.marginRight = -6;
                PropertyHolder.style.paddingRight = 3;
                PropertyHolder.style.marginLeft = -2;
                PropertyHolder.style.display = DisplayStyle.None;

                PostSection = new VisualElement()
                {
                    style =
                    {
                        flexGrow = 1,
                        flexShrink = 1,
                        width = 6,
                        height = iconSize + 10,
                        flexDirection = FlexDirection.RowReverse
                    }
                };
                this.Add(PostSection);

                var scriptField = context.Q<PropertyField>(classes: "unity-property-field__inspector-property");
                if (scriptField != null) scriptField.style.display = DisplayStyle.None;

                this.DelayedBuild(() =>
                {
                    if (registeredItems.TryGetValue(SessionState.GetString(HeaderID, ""), out Item select))
                        SelectItem(select);
                });
                //this.RegisterCallbackOnce<DetachFromPanelEvent>(e =>
                //{
                //    Demolish();
                //    //ActiveHeaders.Remove(context);
                //});
            }

            public void AddTo(VisualElement selector)
            {
                selector ??= RootElement;
                if (selector == null) return;

                while (!selector.ClassListContains("unity-inspector-element__custom-inspector-container"))
                    selector = selector.parent;
                RootElement = selector;
                var children = RootElement.Children().ToList();

                RootElement.Add(this);
                RootElement.Add(PropertyHolder);

                for (int i = 0; i < children.Count; i++)
                {
                    if ((i == 0 && children[i] is PropertyField pf && pf.bindingPath == "m_Script")
                        || children[i] == this || children[i] == PropertyHolder) continue;
                    children[i].BringToFront();
                }
            }
            public void AddDirectlyTo(VisualElement root)
            {
                RootElement = root;
                root.Add(this);
                root.Add(PropertyHolder);
            }


            public MonoBehaviour behavior;
            public VisualElement context;
            public VisualElement RootElement;
            public VisualElement PropertyHolder;
            public VisualElement PostSection;

            public Item SelectedDrawer { get; private set; }

            // Controlled method for adding items. Ensures the item is registered but keeps internal state encapsulated.
            public void AddItem(Item item)
            {
                if (item == null) return;
                if (registeredItems.ContainsKey(item.id)) return;
                // Insert the visual element (icon) into this header element
                Add(item);
                item.header = this;
                PostSection.BringToFront();
                registeredItems[item.id] = item;
                PropertyHolder.Add(item.propertyDraw);
                item.SetPropertyVisible(item == SelectedDrawer);

                if (SessionState.GetString(HeaderID, "") == item.id)
                    SelectItem(item);
            }

            // Selects the provided item (or clears selection when null). Ensures only header manages selection state.
            public void SelectItem(Item item)
            {
                Item prev = SelectedDrawer;
                prev?.SetPropertyVisible(false);
                SelectedDrawer = item;
                SelectedDrawer?.SetPropertyVisible(true);
                prev?.UpdateVisuals();
                SelectedDrawer?.UpdateVisuals();
                PropertyHolder.Display(SelectedDrawer != null);
                SessionState.SetString(HeaderID, SelectedDrawer != null ? SelectedDrawer.id : "");
            }

            public void Demolish(bool remove = true)
            {
                parent?.Remove(PropertyHolder);
                parent?.Remove(this);
            }

            //public static Dictionary<MonoBehaviour, Header> ActiveHeaders = new();

            public Dictionary<string, Item> registeredItems = new();

            public string HeaderID => $"HeaderState:{behavior.GetType().Name}";

            public class Item : VisualElement
            {
                public readonly string id;
                public readonly bool isRequired;
                public readonly VisualElement itemBack;
                public readonly VisualElement icon;
                public readonly VisualElement icon2;

                public readonly VisualElement propertyDraw;

                readonly Type fieldType;

                public ComponentHeader header { get; internal set; }

                bool isSelected => header?.SelectedDrawer == this;
                bool makeRed => isRequired && !filledSource();
                public Func<bool> filledSource = () => true;
                public Func<(Texture2D, Texture2D)> iconSource = () => (null, null);

                public Item(string id, bool isRequired, VisualElement propDraw)
                {
                    this.id = id;
                    this.isRequired = isRequired;

                    // Build UI pieces
                    itemBack = new VisualElement();
                    itemBack.style.width = iconSize + 3.5f;
                    itemBack.style.height = iconSize + 2;
                    itemBack.style.borderBottomWidth = 1.5f;
                    itemBack.style.borderTopWidth = 1.5f;
                    itemBack.style.borderLeftWidth = 1.5f;
                    itemBack.style.borderRightWidth = 1.5f;
                    itemBack.style.marginLeft = 5;
                    itemBack.style.marginRight = 5;
                    itemBack.style.marginTop = 4;
                    Add(itemBack);

                    icon = new VisualElement();
                    icon.style.width = iconSize;
                    icon.style.height = iconSize;
                    icon2 = new VisualElement();
                    icon2.style.width = iconSize;
                    icon2.style.height = iconSize;
                    icon2.style.position = Position.Absolute;
                    icon.Add(icon2);
                    icon2.BringToFront();
                    itemBack.Add(icon);
                    itemBack.RegisterCallback<ClickEvent>(ev => OnIconClicked());

                    propertyDraw = propDraw;
                }

                internal void SetPropertyVisible(bool visible) => propertyDraw.Display(visible);

                public void UpdateVisuals()
                {
                    // Update border visuals
                    if (isSelected)
                    {
                        var borderColor = !makeRed ? Color.gray4 : new Color(1, .4f, .4f);
                        itemBack.style.borderBottomColor = borderColor;
                        itemBack.style.borderTopColor = borderColor;
                        itemBack.style.borderLeftColor = borderColor;
                        itemBack.style.borderRightColor = borderColor;
                    }
                    else
                    {
                        itemBack.style.borderBottomColor = Color.clear;
                        itemBack.style.borderTopColor = Color.clear;
                        itemBack.style.borderLeftColor = Color.clear;
                        itemBack.style.borderRightColor = Color.clear;
                    }

                    itemBack.style.backgroundColor = !makeRed ? Color.clear : new Color(1, 0, 0, .4f);

                    // Update opacity and icon
                    //UnityEngine.Object reference = referenceProperty.objectReferenceValue;
                    icon.style.opacity = filledSource() ? 1 : .5f;

                    //Type iconType = reference != null ? reference.GetType() : fieldType;
                    //Texture2D typeIconTex = UnityEditor.EditorGUIUtility.ObjectContent(reference, iconType)?.image as Texture2D;
                    //icon.style.backgroundImage = typeIconTex != null ? typeIconTex : null;
                    var icons = iconSource();
                    icon.style.backgroundImage = icons.Item1;
                    icon2.style.backgroundImage = icons.Item2;
                }

                void OnIconClicked()
                {
                    if (header == null) return;

                    if (!isSelected) header.SelectItem(this);
                    else header.SelectItem(null);
                }
            }


        }

    }
}
