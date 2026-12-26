using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using SLS.EditorUtilities;
using SLS.ListUtilities;
using SLS.ListUtilities.Editor;
using SLS.ObjectUtilities;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using static SLS.ListUtilities.Editor.SerializedDictionaryPropDrawer;
using static SLS.ObjectUtilities.Editor.ComponentDecoratorEditor;


namespace SLS.ObjectUtilities.Editor
{
    [CustomPropertyDrawer(typeof(ComponentDecoratorBase), true)]
    public class ComponentDecoratorEditor : PropertyDrawer
    {
        public const float iconSize = 16;
        public const string headerClassName = "HeaderItem__Header";

        public override VisualElement CreatePropertyGUI(SerializedProperty rootProperty)
        {
            if (rootProperty.serializedObject.targetObjects.Length > 1) return new Label("Please don't try to touch multiple objects with Decorated References.");
            var getAtt = fieldInfo.GetCustomAttributeInFrontOrBack<GetButtonAttribute>();
            var requireAtt = fieldInfo.GetCustomAttributeInFrontOrBack<RequiredAttribute>();
            var headerAtt = fieldInfo.GetCustomAttributeInFrontOrBack<HeaderComponentAttribute>();
            var hiddenAtt = fieldInfo.GetCustomAttributeInFrontOrBack<HideComponentAttribute>();
            var indentAtt = fieldInfo.GetCustomAttributeInFrontOrBack<InlineComponentAttribute>();
            var domainAtt = fieldInfo.GetCustomAttributeInFrontOrBack<ObjectDomainAttribute>();

            UnityEngine.Object target = rootProperty.serializedObject.targetObject;
            Type rootType = fieldInfo.FieldType;
            Type targetType = null;
            Type elementType = null;

            ObjectDomain domain = domainAtt?.domain ?? ObjectDomain.Any;
            ObjectDomain contextDomain = ObjectDomains.GetContextDomain(target);
            DecoratedFieldType variation = DecoratedFieldType.Invalid;

            SerializedProperty referenceProperty = rootProperty;

            PropertyField BasePropertyField = null;
            ObjectField ReferenceField = null;
            SuperListSerial ListField = null;
            PolymorphEditors.HeaderDrawer PolyField = null;

            IObjectWrapper wrapper = null;
            IList list = null;
            GetterWizard getterWizard = null;
            string globalID = $"{target.GetType()}_{rootProperty.propertyPath}";

            #region

            #endregion

            #region Data Setup

            if (rootType.Is<UnityEngine.Object>())
            {
                variation = DecoratedFieldType.NormalReference;
                targetType = rootType;
                ReferenceField = domainAtt == null ? new ObjectField(preferredLabel)
                {
                    allowSceneObjects = contextDomain != ObjectDomain.Asset && domain is ObjectDomain.Any or ObjectDomain.Instance,
                    objectType = rootType
                } : new WrappedObjectField(rootProperty, targetType, domain)
                {
                    allowSceneObjects = contextDomain != ObjectDomain.Asset && domain is ObjectDomain.Any or ObjectDomain.Instance
                };
                if (domainAtt == null) ReferenceField.BindProperty(referenceProperty);
            }
            else if (rootType.Is<IObjectWrapper>())
            {
                variation = DecoratedFieldType.Wrapper;
                fieldInfo.GetAndActivate(target, rootProperty, out wrapper);

                targetType = wrapper.TargetType;
                domain = wrapper.Domain;
                referenceProperty = ObjectWrapperEditorUtilities.FindObjectProperty(rootProperty);
                ReferenceField = new WrappedObjectField(rootProperty, wrapper, preferredLabel);
            }
            else if (rootType.Is<Polymorph>())
            {
                variation = DecoratedFieldType.Polymorph;
                targetType = rootType;
                PolyField = new(rootProperty, targetType);
            }
            else if (rootType.Is(typeof(Polymorph.Single<>)))
            {
                variation = DecoratedFieldType.Polymorph;
                targetType = rootType.GetGenericArguments(typeof(Polymorph.Single<>))[0];

                PolyField = BasePropertyField.Q<PolymorphEditors.HeaderDrawer>();

                //PolyField = new(rootProperty.FindPropertyRelative("value"), targetType);
                referenceProperty = rootProperty.FindPropertyRelative("value");
            }
            else if (rootType.Is(typeof(List<>)))
            {
                elementType = rootType.GetGenericArguments(typeof(List<>))[0];
                fieldInfo.GetAndActivate(target, rootProperty, out list);
                targetType = elementType;

                if (elementType.Is<IObjectWrapper>())
                {
                    variation = DecoratedFieldType.ListOfWrappers;
                    wrapper = Activator.CreateInstance(elementType) as IObjectWrapper ?? throw new InvalidOperationException($"Unable to create object wrapper '{elementType}'.");
                    targetType = wrapper.TargetType;
                    domain = wrapper.Domain;
                }
                else
                {
                    variation = typeof(UnityEngine.Object).IsAssignableFrom(elementType)
                        ? DecoratedFieldType.NormalList
                        : DecoratedFieldType.ListOfStructs;
                }
                ListField = new SuperListSerial(rootProperty, fieldInfo);
            }
            else if (rootType.Is(typeof(ListWrapper<>)))
            {
                elementType = rootType.GetGenericArguments(typeof(ListWrapper<>))[0];
                fieldInfo.GetAndActivate(target, rootProperty, out list);
                targetType = elementType;

                if (elementType.Is<IObjectWrapper>())
                {
                    variation = DecoratedFieldType.WrappedListOfWrappers;
                    wrapper = Activator.CreateInstance(elementType) as IObjectWrapper ?? throw new InvalidOperationException($"Unable to create object wrapper '{elementType}'.");
                    targetType = wrapper.TargetType;
                    domain = wrapper.Domain;
                }
                else
                {
                    variation = typeof(UnityEngine.Object).IsAssignableFrom(elementType)
                        ? DecoratedFieldType.WrappedList
                        : DecoratedFieldType.WrappedListOfStructs;
                }

                SerializedProperty valuesProperty = rootProperty.FindBackingFieldRelative("serializedValues");
                if (valuesProperty == null) throw new InvalidOperationException($"Unable to find serialized values for '{rootProperty.propertyPath}'.");
                ListField = new SuperListSerial(rootProperty, fieldInfo, valuesProperty);
            }
            else if (rootType.Is(typeof(Polymorph.ListOf<>)))
            {
                variation = DecoratedFieldType.PolymorphCollection;
                targetType = rootType.GetGenericArguments(typeof(Polymorph.ListOf<>))[0];
                ListField = new PolymorphEditors.ListDrawer(rootProperty, fieldInfo);
            }
            else if (rootType.Is(typeof(Polymorph.Dictionary<>)))
            {
                variation = DecoratedFieldType.PolymorphCollection;
                targetType = rootType.GetGenericArguments(typeof(Polymorph.Dictionary<>))[0];
                ListField = new PolymorphEditors.DictionaryDrawer(rootProperty, fieldInfo);
            }
            else throw new Exception("This isn't a valid type for the Decorator family of attributes.");
            #endregion

            if (ReferenceField != null)
            {
                ReferenceField.style.flexGrow = 1f;
                ReferenceField.style.flexShrink = 1f;
                ReferenceField.labelElement.ShrinkToTextWidth(0);
            }


            VisualElement Primary, final;


            if (hiddenAtt != null && ReferenceField != null)
            {
                if (ReferenceField.value != null && (!SessionDecorState.Get(globalID).unhidden || !hiddenAtt.allowUnHide))
                    ReferenceField.value.hideFlags |= HideFlags.HideInInspector;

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
                    ReferenceField.AddManipulator(new ContextualMenuManipulator(ev =>
                    {
                        ev.menu.AppendAction("Toggle Hide", a =>
                        {
                            UnityEngine.Object hiddenTarget = referenceProperty.objectReferenceValue;
                            if (hiddenTarget == null) return;

                            hiddenTarget.hideFlags ^= HideFlags.HideInInspector;
                            SessionDecorState.SetUnHidden(globalID, !hiddenTarget.hideFlags.HasFlag(HideFlags.HideInInspector));
                            UnityEditor.EditorUtility.SetDirty(hiddenTarget);
                        });
                    }));
            }

            Button GetButton = null;
            if (indentAtt != null || getAtt != null || headerAtt != null)
            {
                getterWizard = new()
                {
                    TargetType = targetType,
                    TargetDomain = domain,
                    ContextDomain = contextDomain,
                    AddBehavior = GetterAddBehavior.AskToAdd,
                    OverrideAttribute = getAtt
                };
                bool collectionCanReceiveObjects = elementType != null &&
                    (typeof(UnityEngine.Object).IsAssignableFrom(elementType) || elementType.IsInterface || typeof(IObjectWrapper).IsAssignableFrom(elementType));
                if (getterWizard.Valid && (ReferenceField != null || (ListField != null && collectionCanReceiveObjects)))
                {
                    if (ReferenceField != null)
                    {
                        GetButton = new GetButtonAttribute.ButtonElement(() =>
                        {
                            if (ReferenceField != null)
                            {
                                if (getterWizard.Get(target, out UnityEngine.Object result))
                                {
                                    ReferenceField.value = result;
                                }
                                return;
                            }
                        });
                        GetButton.Display(ReferenceField.value == null);
                    }
                    else
                    {
                        ListField.GetButton?.RemoveFromHierarchy();
                        ListField.header.CreateButton(() =>
                        {
                            if (ListField == null || list == null || !getterWizard.Get(target, out List<UnityEngine.Object> results)) return;

                            Undo.RecordObject(target, "Get Decorated References");
                            list.Clear();
                            foreach (UnityEngine.Object result in results)
                            {
                                object item = result;
                                if (typeof(IObjectWrapper).IsAssignableFrom(elementType))
                                {
                                    IObjectWrapper newWrapper = Activator.CreateInstance(elementType) as IObjectWrapper;
                                    if (newWrapper == null) throw new InvalidOperationException($"Unable to create object wrapper '{elementType}'.");
                                    if (!newWrapper.TrySet(result)) continue;
                                    item = newWrapper;
                                }
                                list.Add(item);
                            }

                            EditorUtility.SetDirty(target);
                            rootProperty.serializedObject.Update();
                            ListField.Populate();
                        }, "G", Color.cornflowerBlue);
                        ListField.header.DeleteButton.BringToFront();
                    }
                }
            }


            if (indentAtt != null && ReferenceField != null)
            {
                Foldout inline = new() { text = rootProperty.displayName, value = SessionDecorState.Get(globalID).unfolded };
                inline.RegisterValueChangedCallback(ev => SessionDecorState.SetUnfolded(globalID, ev.newValue));

                inline.DelayedBuild((f, r) =>
                {
                    r.toggle.Add(ReferenceField);
                    if (GetButton != null) r.toggle.Add(GetButton);

                    r.label.Display(false);
                    ReferenceField.labelElement.style.marginLeft = 0;
                    ReferenceField.labelElement.style.marginTop = 1;

                    ReferenceField.RegisterValueChangedCallback(ev =>
                    {
                        InspectorElement inspectorElement = new(ev.newValue);
                        inline.Clear();
                        inline.Add(inspectorElement);
                        r.checkmark.style.visibility = ev.newValue != null ? Visibility.Visible : Visibility.Hidden;
                    });
                });
                Primary = inline;
            }
            else if (ListField != null)
            {
                Primary = new VisualElement()
                {
                    style =
                    {
                        flexDirection = FlexDirection.Column,
                        flexGrow = 1f,
                        flexShrink = 1f
                    }
                };
                if (GetButton != null) Primary.Add(GetButton);
                Primary.Add(ListField);
            }
            else if (PolyField != null) Primary = PolyField;
            else if (GetButton != null)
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
            else Primary = ReferenceField;

            if (headerAtt == null) final = Primary;
            else
            {
                final = new() { style = { height = 0, width = 0 } };

                ComponentHeader.Item item = new(rootProperty.propertyPath, requireAtt != null, Primary)
                {
                    filledSource = () =>
                    {
                        if (ReferenceField != null) return ReferenceField.value != null;
                        if (PolyField != null) return PolyField.NonNull;
                        return ListField != null && ListField.Count > 0;
                    },
                    iconSource = () =>
                    {
                        EditorIconUtility.GetIcons(rootType, (object)ReferenceField?.value ?? ((object)PolyField?.value), out Texture2D main, out Texture2D secondary);
                        return (main, secondary);
                    }
                };

                ReferenceField?.RegisterValueChangedCallback(ev => item.UpdateVisuals());
                ReferenceField?.RegisterValueChangedCallback(ev => GetButton.Display(ev.newValue == null));
                if (PolyField != null) PolyField.OnBuild += item.UpdateVisuals;
                if (ListField != null) ListField.OnCountChange += _ => item.UpdateVisuals();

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
                    ComponentHeader header;
                    if (existing is not null and ComponentHeader foundHeader) header = foundHeader;
                    else
                    {
                        header = new ComponentHeader(rootProperty.serializedObject.targetObject as MonoBehaviour, root);
                        header.AddTo(root);
                    }

                    header.AddItem(item);
                    item.UpdateVisuals();
                });
            }

            return final ?? base.CreatePropertyGUI(rootProperty);
        }

        public enum DecoratedFieldType
        {
            NormalReference,
            NormalList,
            Wrapper,
            ListOfWrappers,
            WrappedList,
            WrappedListOfWrappers,
            ListOfStructs,
            WrappedListOfStructs,
            Polymorph,
            PolymorphCollection,
            Invalid,
        }

        internal static class SessionDecorState
        {
            public static (bool unhidden, bool unfolded) Get(string id) =>
                dict.TryGetValue(id, out (bool unhidden, bool unfolded) target) ? target : new();
            public static void SetUnfolded(string id, bool value)
            {
                if (!dict.TryGetValue(id, out (bool unhidden, bool unfolded) target)) target = new();
                target.unfolded = value;
                dict[id] = target;
            }
            public static void SetUnHidden(string id, bool value)
            {
                if (!dict.TryGetValue(id, out (bool unhidden, bool unfolded) target)) target = new();
                target.unhidden = value;
                dict[id] = target;
            }

            private static Dictionary<string, (bool unhidden, bool unfolded)> dict = new();
        }

        //public static void RepaintInspector(SerializedObject BaseObject)
        //{
        //    var inspWin = typeof(EditorApplication).Assembly.GetType("UnityEditor.InspectorWindow");
        //    var m_RepaintInspectors = inspWin.GetMethod("RepaintAllInspectors", System.Reflection.BindingFlags.Static | //System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
        //    m_RepaintInspectors.Invoke(null, null);
        //}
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
        }

        // Selects the provided item (or clears selection when null). Ensures only header manages selection state.
        public void SelectItem(Item item)
        {
            Item prev = SelectedDrawer;
            SelectedDrawer = item;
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
            public Func<bool> filledSource;
            public Func<(Texture2D, Texture2D)> iconSource;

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