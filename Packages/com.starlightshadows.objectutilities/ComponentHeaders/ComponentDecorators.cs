using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using System.Reflection;
using System.Linq;
using System.Runtime.CompilerServices;
using Unity.VisualScripting;



#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.UIElements;
using SLS.EditorUtilities;
#endif

namespace SLS.ObjectUtilities
{
    public static class ComponentDecorators
    {
        public static void Reset(MonoBehaviour target) => target.ResetComponents();

        /// <summary>
        /// Resets all Decorated components; those with the following attributes.
        /// <see cref="GetButtonAttribute"/>
        /// <see cref="HeaderComponentAttribute"/>
        /// <see cref="RequiredAttribute"/>
        /// <see cref="InlineComponentAttribute"/>
        /// </summary>
        /// <param name="target"></param>
        public static void ResetComponents(this MonoBehaviour target)
        {
            //Run through all fields with HeaderItemAttribute or PlaceInHeaderAttribute
            FieldInfo[] fields = target.GetType().GetFields();
            foreach (FieldInfo field in fields)
            {
                GetButtonAttribute getAtt = field.GetCustomAttribute<GetButtonAttribute>();
                HideComponentAttribute hiddenAtt = field.GetCustomAttribute<HideComponentAttribute>();
                RequiredAttribute requiredAtt = field.GetCustomAttribute<RequiredAttribute>();
                InlineComponentAttribute inlineAtt = field.GetCustomAttribute<InlineComponentAttribute>();

                GetButtonAttribute.AddBehavior addBehavior = requiredAtt != null
                    ? GetButtonAttribute.AddBehavior.AutoAdd
                    : GetButtonAttribute.AddBehavior.DontAdd;

                if (getAtt != null || hiddenAtt != null || requiredAtt != null || inlineAtt != null)
                    field.SetValue(target, GetButtonAttribute.Get(target, field.FieldType, getAtt, addBehavior));

                if (hiddenAtt != null)
                {
                    Component val = field.GetValue(target) as Component;
                    if (val != null) val.hideFlags |= HideFlags.HideInInspector;
                }
            }
        }
#if UNITY_EDITOR

        [CustomPropertyDrawer(typeof(HeaderComponentAttribute))]
        [CustomPropertyDrawer(typeof(GetButtonAttribute))]
        [CustomPropertyDrawer(typeof(HideComponentAttribute))]
        [CustomPropertyDrawer(typeof(InlineComponentAttribute))]
        public class Editors : PropertyDrawer
        {
            public const float iconSize = 16;
            public const string headerClassName = "HeaderItem__Header";

            public override VisualElement CreatePropertyGUI(SerializedProperty property)
            {
                var getAtt = fieldInfo.GetCustomAttribute<GetButtonAttribute>();
                var requireAtt = fieldInfo.GetCustomAttribute<RequiredAttribute>();
                var headerAtt = fieldInfo.GetCustomAttribute<HeaderComponentAttribute>();
                var hiddenAtt = fieldInfo.GetCustomAttribute<HideComponentAttribute>();
                var indentAtt = fieldInfo.GetCustomAttribute<InlineComponentAttribute>();

                MonoBehaviour mono = property.serializedObject.targetObject as MonoBehaviour;

                VisualElement final = null;
                VisualElement Primary = null;

                ObjectField ReferenceField = new()
                {
                    label = property.displayName,
                    style =
                    {
                        flexGrow = 1f,
                        flexShrink = 1f
                    },
                    allowSceneObjects = true,
                    objectType = fieldInfo.FieldType
                };
                ReferenceField.BindProperty(property);
                ReferenceField.style.flexGrow = 1f;

                if (hiddenAtt != null)
                {
                    ReferenceField.RegisterCallbackOnce<MouseOverEvent>(ev =>
                    {
                        ReferenceField.RegisterValueChangedCallback(ev =>
                        {
                            if (ev.newValue is Component comp) comp.hideFlags |= HideFlags.HideInInspector;
                            if (ev.previousValue is Component prevComp && prevComp.hideFlags.HasFlag(HideFlags.HideInInspector))
                                prevComp.hideFlags &= ~HideFlags.HideInInspector;
                        });
                    });
                    if (hiddenAtt.allowUnHide)
                        ReferenceField.RegisterCallback<ContextualMenuPopulateEvent>(ev =>
                        {
                            ev.menu.AppendAction("Toggle Hide", a =>
                            {
                                Component val = property.objectReferenceValue as Component;
                                if (val != null)
                                {
                                    val.hideFlags ^= HideFlags.HideInInspector;
                                    UnityEditor.EditorUtility.SetDirty(val);
                                }
                            });
                        });
                }

                if (indentAtt != null || getAtt != null || headerAtt != null)
                {
                    GetButtonAttribute.ButtonElement GetButton = new(() =>
                    {
                        ReferenceField.value = GetButtonAttribute.Get(mono, fieldInfo.FieldType, getAtt, GetButtonAttribute.AddBehavior.AskToAdd);
                    });

                    if (indentAtt != null)
                    {
                        Foldout inline = new() { text = property.displayName };
                        inline.style.marginLeft = 16;
                        inline.BindProperty(property);

                        inline.DelayedBuild(() =>
                        {
                            inline.SetupHeader(out VisualElement header, out Label label);
                            VisualElement check = inline.Q(classes: Foldout.checkmarkUssClassName);

                            header.Add(ReferenceField);
                            header.Add(GetButton);
                            ReferenceField.labelElement.Display(false);

                            ReferenceField.RegisterValueChangedCallback(ev =>
                            {
                                InspectorElement inspectorElement = new(ev.newValue);
                                inline.Clear();
                                inline.Add(inspectorElement);
                                check.Display(ev.newValue != null);
                            });

                            if (hiddenAtt != null && hiddenAtt.allowUnHide)
                                label.RegisterCallback<ContextualMenuPopulateEvent>(ev =>
                                {
                                    ev.menu.AppendAction("Toggle Hide", a =>
                                    {
                                        Component val = property.objectReferenceValue as Component;
                                        if (val != null)
                                        {
                                            val.hideFlags ^= HideFlags.HideInInspector;
                                            UnityEditor.EditorUtility.SetDirty(val);
                                        }
                                    });
                                });
                        });
                        Primary = inline;
                    }
                    else
                    {
                        Primary = new VisualElement()
                        {
                            style =
                            {
                                flexDirection = FlexDirection.Row,
                                flexGrow = 1f,
                                flexShrink = 1f
                            }
                        };
                        Primary.Add(ReferenceField);
                        Primary.Add(GetButton);
                    }
                }
                else Primary = ReferenceField;

                if (headerAtt == null) final = Primary;
                else
                {
                    final = new() { style = { height = 0, width = 0 } };

                    Item item = new(property, requireAtt != null, Primary);
                    ReferenceField.RegisterValueChangedCallback(ev => item.UpdateVisuals());

                    final.RegisterCallbackOnce<AttachToPanelEvent>(ev =>
                    {
                        // Find the inspector root element
                        VisualElement root = final;
                        while (root != null && !root.ClassListContains("unity-inspector-element__custom-inspector-container"))
                            root = root.parent;
                        if (root == null) return;

                        //final.parent.Remove(final);

                        // Search for an existing header by class name
                        var existing = root.Q(null, headerClassName);
                        Header header;
                        if (existing is not null and Header foundHeader) header = foundHeader;
                        else
                        {
                            header = new Header(property.serializedObject.targetObject as MonoBehaviour, root);
                            header.AddTo(root);
                        }

                        header.AddItem(item);
                        item.UpdateVisuals();
                    });
                }

                return final ?? base.CreatePropertyGUI(property);
            }

            public static void RepaintInspector(SerializedObject BaseObject)
            {
                var inspWin = typeof(EditorApplication).Assembly.GetType("UnityEditor.InspectorWindow");
                var m_RepaintInspectors = inspWin.GetMethod("RepaintAllInspectors", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                m_RepaintInspectors.Invoke(null, null);
            }


            public class Item : VisualElement
            {
                public readonly SerializedProperty property;
                public readonly bool isRequired;
                public readonly VisualElement itemBack;
                public readonly VisualElement icon;

                public readonly VisualElement propertyDraw;

                readonly Type fieldType;
                readonly MonoBehaviour context;

                public Header header { get; internal set; }

                bool isSelected => header?.SelectedDrawer == this;
                bool makeRed => isRequired && property.objectReferenceValue == null;

                public Item(SerializedProperty prop, bool isRequired, VisualElement propDraw)
                {
                    property = prop;
                    this.isRequired = isRequired;
                    context = property.serializedObject.targetObject as MonoBehaviour;

                    // Determine declared field type via reflection
                    Type resolvedType = typeof(UnityEngine.Object);
                    try
                    {
                        var target = property.serializedObject.targetObject;
                        var field = target.GetType().GetField(property.name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                        if (field != null)
                            resolvedType = field.FieldType;
                    }
                    catch
                    {
                        resolvedType = typeof(UnityEngine.Object);
                    }
                    // If the resolved type is not UnityEngine.Object or a UnityEngine.Object-derived type, bound ObjectField will still accept UnityEngine.Object.
                    fieldType = typeof(UnityEngine.Object).IsAssignableFrom(resolvedType) ? resolvedType : typeof(UnityEngine.Object);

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
                    itemBack.Add(icon);
                    itemBack.RegisterCallback<ClickEvent>(ev => OnIconClicked());

                    propertyDraw = propDraw;
                    propertyDraw.Display(false);
                }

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

                    // Show or hide the property drawer and button depending on selection
                    propertyDraw.Display(isSelected);

                    // Update opacity and icon
                    icon.style.opacity = property.objectReferenceValue != null ? 1 : .5f;

                    Texture2D typeIconTex = null;
                    string typeName = property.type;
                    if (property.objectReferenceValue != null)
                    {
                        var obj = property.objectReferenceValue;
                        var objType = obj.GetType();
                        typeName = objType.Name;
                        var content = UnityEditor.EditorGUIUtility.ObjectContent(obj, objType);
                        typeIconTex = content?.image as Texture2D;
                    }
                    else
                    {
                        try
                        {
                            var target = property.serializedObject.targetObject;
                            var field = target.GetType().GetField(property.name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                            if (field != null)
                            {
                                typeName = field.FieldType.Name;
                                typeIconTex = UnityEditor.EditorGUIUtility.ObjectContent(null, field.FieldType)?.image as Texture2D;
                            }
                            else
                            {
                                typeIconTex = UnityEditor.EditorGUIUtility.ObjectContent(null, typeof(UnityEditor.MonoScript))?.image as Texture2D;
                            }
                        }
                        catch
                        {
                            typeIconTex = UnityEditor.EditorGUIUtility.ObjectContent(null, typeof(UnityEditor.MonoScript))?.image as Texture2D;
                        }
                    }

                    icon.style.backgroundImage = typeIconTex != null ? typeIconTex : null;
                }

                void OnIconClicked()
                {
                    if (header == null) return;

                    if (!isSelected) header.SelectItem(this);
                    else header.SelectItem(null);
                }
            }

            public class Header : VisualElement
            {
                public Header(MonoBehaviour behavior, VisualElement context)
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
                        SelectItem(registeredItems.TryGetValue(SessionState.GetString(HeaderID, ""), out Item select) ? select : null);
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
                    if (registeredItems.ContainsKey(item.property.propertyPath)) return;
                    // Insert the visual element (icon) into this header element
                    Add(item);
                    item.header = this;
                    PostSection.BringToFront();
                    registeredItems[item.property.propertyPath] = item;
                    PropertyHolder.Add(item.propertyDraw);
                }

                // Selects the provided item (or clears selection when null). Ensures only header manages selection state.
                public void SelectItem(Item item)
                {
                    Item prev = SelectedDrawer;
                    SelectedDrawer = item;
                    prev?.UpdateVisuals();
                    SelectedDrawer?.UpdateVisuals();
                    PropertyHolder.Display(SelectedDrawer != null);
                    SessionState.SetString(HeaderID, SelectedDrawer != null ? SelectedDrawer.property.propertyPath : "");
                }

                public void Demolish(bool remove = true)
                {
                    parent?.Remove(PropertyHolder);
                    parent?.Remove(this);
                }

                //public static Dictionary<MonoBehaviour, Header> ActiveHeaders = new();

                public Dictionary<string, Item> registeredItems = new();

                public string HeaderID => $"HeaderState:{behavior.GetType().Name}";

            }

        }
#endif
    }
}