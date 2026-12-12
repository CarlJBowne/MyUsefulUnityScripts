using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using SLS.EditorUtilities;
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
    [CustomPropertyDrawer(typeof(HeaderComponentAttribute))]
    [CustomPropertyDrawer(typeof(GetButtonAttribute))]
    [CustomPropertyDrawer(typeof(HideComponentAttribute))]
    [CustomPropertyDrawer(typeof(InlineComponentAttribute))]
    [CustomPropertyDrawer(typeof(IObject<,>), true)]
    public class ComponentDecoratorEditor : PropertyDrawer
    {
        public const float iconSize = 16;
        public const string headerClassName = "HeaderItem__Header";

        public override VisualElement CreatePropertyGUI(SerializedProperty rootProperty)
        {
            var getAtt = fieldInfo.GetCustomAttributeInFrontOrBack<GetButtonAttribute>();
            var requireAtt = fieldInfo.GetCustomAttributeInFrontOrBack<RequiredAttribute>();
            var headerAtt = fieldInfo.GetCustomAttributeInFrontOrBack<HeaderComponentAttribute>();
            var hiddenAtt = fieldInfo.GetCustomAttributeInFrontOrBack<HideComponentAttribute>();
            var indentAtt = fieldInfo.GetCustomAttributeInFrontOrBack<InlineComponentAttribute>();

            UnityEngine.Object target = rootProperty.serializedObject.targetObject;
            Type rootType = fieldInfo.FieldType;
            Type objType, targetType;
            SerializedProperty referenceProperty = rootProperty;
            ObjectField ReferenceField;
            string globalID = $"{target.GetType()}_{referenceProperty}";
            #region Data Setup

            if (typeof(UnityEngine.Object).IsAssignableFrom(fieldInfo.FieldType))
            {
                objType = fieldInfo.FieldType;
                targetType = fieldInfo.FieldType;
                ReferenceField = new(preferredLabel)
                {
                    allowSceneObjects = !fieldInfo.FieldType.IsAssignableFrom(typeof(ScriptableObject)),
                    objectType = fieldInfo.FieldType
                };
                ReferenceField.BindProperty(referenceProperty);
            }
            //else if (typeof(List<>).IsAssignableFrom(fieldInfo.FieldType))
            //{
            //    objType = fieldInfo.FieldType.GetGenericArguments()[0];
            //    if (!typeof(UnityEngine.Object).IsAssignableFrom(objType)) throw new Exception("This isn't a valid type for the //Decorator family of attributes.");
            //    targetType = objType;
            //}
            //else if (typeof(IInterfaceList).IsAssignableFrom(fieldInfo.FieldType))
            //{
            //    IInterfaceObject.ExtractTypes(fieldInfo.FieldType, out objType, out targetType);
            //    referenceProperty = rootProperty.FindPropertyRelative("serial");
            //    isInterface = true;
            //    isList = true;
            //}
            else if (typeof(IInterfaceObject).IsAssignableFrom(fieldInfo.FieldType))
            {
                IInterfaceObject.ExtractTypes(fieldInfo.FieldType, out objType, out targetType);
                referenceProperty = rootProperty.FindPropertyRelative("serial");
                ReferenceField = new InterfaceObjectField(preferredLabel, objType, targetType);
                ReferenceField.BindProperty(referenceProperty);
            }
            else throw new Exception("This isn't a valid type for the Decorator family of attributes.");
            #endregion
            ReferenceField.style.flexGrow = 1f;
            ReferenceField.style.flexShrink = 1f;
            ReferenceField.labelElement.ShrinkToTextWidth(0);


            VisualElement Primary, final;


            if (hiddenAtt != null)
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
                            UnityEngine.Object target = referenceProperty.objectReferenceValue;
                            if (target == null) return;

                            target.hideFlags ^= HideFlags.HideInInspector;
                            SessionDecorState.SetUnHidden(globalID, !target.hideFlags.HasFlag(HideFlags.HideInInspector));
                            UnityEditor.EditorUtility.SetDirty(target);
                        });
                    }));
            }

            GetButtonAttribute.ButtonElement GetButton = null;
            if ((indentAtt != null || getAtt != null || headerAtt != null) && GetButtonAttribute.ValidContext(targetType, target.GetType(), getAtt?.methodName != null, getAtt?.location != null))
                GetButton = new(() =>
                {
                    ReferenceField.value = GetButtonAttribute.Get(target, targetType, getAtt, GetButtonAttribute.AddBehavior.AskToAdd);
                });

            if (indentAtt != null)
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
                        return ReferenceField.value != null;
                    },
                    iconSource = () =>
                    {
                        Type iconType = ReferenceField.value != null
                        ? ReferenceField.value.GetType()
                        : objType;
                        return EditorGUIUtility.ObjectContent(null, iconType)?.image as Texture2D;
                    }
                };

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

            public readonly VisualElement propertyDraw;

            readonly Type fieldType;

            public ComponentHeader header { get; internal set; }

            bool isSelected => header?.SelectedDrawer == this;
            bool makeRed => isRequired && !filledSource();
            public Func<bool> filledSource;
            public Func<Texture2D> iconSource;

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
                icon.style.backgroundImage = iconSource();
            }

            void OnIconClicked()
            {
                if (header == null) return;

                if (!isSelected) header.SelectItem(this);
                else header.SelectItem(null);
            }
        }


    }

    public class InterfaceObjectField : ObjectField
    {
        readonly Type unityType;
        readonly Type interfaceType;

        public InterfaceObjectField(string label, Type unityType, Type interfaceType) : base(label)
        {
            this.unityType = unityType;
            this.interfaceType = interfaceType;
            this.objectType = unityType;
            this.allowSceneObjects = !typeof(ScriptableObject).IsAssignableFrom(unityType);
            this.RegisterValueChangedCallback(evt =>
            {
                if (IsValidReference(evt.newValue)) return;

                evt.StopImmediatePropagation();
                SetValueWithoutNotify(evt.previousValue);
            });
            RegisterCallback<DragUpdatedEvent>(OnDragUpdated, TrickleDown.TrickleDown);
            RegisterCallback<DragPerformEvent>(OnDragPerform, TrickleDown.TrickleDown);
            this.labelElement.ShrinkToTextWidth(0);
            this.labelElement.style.minWidth = 0;

            VisualElement objectCircle = this.Q<VisualElement>(classes: "unity-object-field__selector");
            if (objectCircle != null)
            {
                objectCircle.RegisterCallback<MouseDownEvent>(evt =>
                {
                    if (evt.button != 0) return;

                    evt.StopImmediatePropagation();
                    OpenPicker();
                }, TrickleDown.TrickleDown);
            }
            VisualElement objectWords = this.Q<VisualElement>(classes: "unity-object-field-display");
            if (objectWords != null)
            {
                Label intTypeLabel = new(interfaceType.Name)
                {
                    style =
                    {
                        paddingTop = 1,
                        paddingLeft = 0,
                        paddingRight = 0,
                        unityFontStyleAndWeight = FontStyle.Italic
                    }
                };
                objectWords.Add(intTypeLabel);
            }
        }

        public void OpenPicker(Rect? overrideBound = null) => UnityEditor.PopupWindow.Show(overrideBound ?? worldBound,
            new InterfaceObjectPicker(unityType, interfaceType, o => value = o));

        bool IsValidReference(UnityEngine.Object candidate) => candidate == null ||
            (unityType.IsInstanceOfType(candidate) && interfaceType.IsInstanceOfType(candidate));

        UnityEngine.Object GetValidDraggedReference()
        {
            foreach (UnityEngine.Object candidate in DragAndDrop.objectReferences)
            {
                if (IsValidReference(candidate) && candidate != null) return candidate;
                if (candidate is not GameObject gameObject || !typeof(Component).IsAssignableFrom(unityType)) continue;

                foreach (Component component in gameObject.GetComponents(unityType))
                {
                    if (IsValidReference(component)) return component;
                }
            }

            return null;
        }

        void OnDragUpdated(DragUpdatedEvent evt)
        {
            DragAndDrop.visualMode = GetValidDraggedReference() != null
                ? DragAndDropVisualMode.Copy
                : DragAndDropVisualMode.Rejected;
            evt.StopImmediatePropagation();
        }

        void OnDragPerform(DragPerformEvent evt)
        {
            UnityEngine.Object selected = GetValidDraggedReference();
            if (selected != null)
            {
                DragAndDrop.AcceptDrag();
                value = selected;
            }
            evt.StopImmediatePropagation();
        }

        public void FindAndBind(SerializedProperty p, string name = "serial") => this.BindProperty(p.FindPropertyRelative(name));
    }

    public class InterfaceObjectPicker : PopupWindowContent
    {
        readonly List<UnityEngine.Object> candidates;
        readonly Action<UnityEngine.Object> onSelected;
        ListView resultsList;
        TextField searchField;

        public InterfaceObjectPicker(Type unityType, Type interfaceType, Action<UnityEngine.Object> onSelected)
        {
            candidates = FindCandidates(unityType, interfaceType);
            this.onSelected = onSelected;
        }

        public override Vector2 GetWindowSize() => new(360, 420);

        public override VisualElement CreateGUI()
        {
            VisualElement root = new()
            {
                style =
                {
                    flexGrow = 1,
                    paddingLeft = 4,
                    paddingRight = 4,
                    paddingTop = 4,
                    paddingBottom = 4
                }
            };

            searchField = new TextField { name = "interface-object-search" };
            searchField.style.marginBottom = 4;
            searchField.RegisterValueChangedCallback(_ => RefreshResults());
            root.Add(searchField);

            resultsList = new ListView
            {
                selectionType = SelectionType.None,
                virtualizationMethod = CollectionVirtualizationMethod.FixedHeight,
                fixedItemHeight = EditorGUIUtility.singleLineHeight + 4,
                makeItem = CreateResultRow,
                bindItem = BindResultRow
            };
            resultsList.style.flexGrow = 1;
            root.Add(resultsList);
            RefreshResults();
            return root;
        }

        VisualElement CreateResultRow()
        {
            VisualElement row = new()
            {
                style =
                {
                    flexDirection = FlexDirection.Row,
                    alignItems = Align.Center,
                    height = EditorGUIUtility.singleLineHeight + 4,
                    paddingLeft = 2,
                    paddingRight = 2
                }
            };
            row.RegisterCallback<MouseDownEvent>(evt =>
            {
                if (evt.button != 0) return;
                if (row.userData is UnityEngine.Object candidate) Select(candidate);
                else if (Equals(row.userData, "None")) Select(null);
                evt.StopPropagation();
            });

            Image icon = new()
            {
                scaleMode = ScaleMode.ScaleToFit,
                style =
                {
                    width = EditorGUIUtility.singleLineHeight,
                    height = EditorGUIUtility.singleLineHeight,
                    flexShrink = 0,
                    marginRight = 4
                }
            };
            row.Add(icon);

            Label label = new()
            {
                name = "label",
                style = { flexGrow = 1, unityTextAlign = TextAnchor.MiddleLeft }
            };
            row.Add(label);
            return row;
        }

        void BindResultRow(VisualElement element, int index)
        {
            var row = (VisualElement)element;
            var icon = row.Q<Image>();
            var label = row.Q<Label>("label");
            if (index == 0)
            {
                row.userData = "None";
                icon.image = null;
                label.text = "None";
                return;
            }

            var candidate = (UnityEngine.Object)resultsList.itemsSource[index];
            row.userData = candidate;
            icon.image = AssetPreview.GetMiniThumbnail(candidate);
            label.text = candidate.name;
            label.tooltip = $"{candidate.name} ({candidate.GetType().Name})";
        }

        void RefreshResults()
        {
            if (resultsList == null) return;

            var visibleCandidates = candidates
                .Where(candidate => MatchesSearch(candidate, searchField.value))
                .Cast<object>()
                .ToList();
            visibleCandidates.Insert(0, "None");
            resultsList.itemsSource = visibleCandidates;
            resultsList.Rebuild();
        }

        static List<UnityEngine.Object> FindCandidates(Type unityType, Type interfaceType)
        {
            var results = new List<UnityEngine.Object>();
            if (typeof(Component).IsAssignableFrom(unityType))
            {
                foreach (var candidate in Resources.FindObjectsOfTypeAll(unityType))
                {
                    if (candidate is not Component component || !component.gameObject.scene.IsValid() ||
                        !component.gameObject.scene.isLoaded || !Matches(candidate, unityType, interfaceType))
                        continue;

                    results.Add(candidate);
                }
            }
            else if (typeof(ScriptableObject).IsAssignableFrom(unityType))
            {
                foreach (var guid in AssetDatabase.FindAssets("t:ScriptableObject"))
                {
                    var path = AssetDatabase.GUIDToAssetPath(guid);
                    foreach (var candidate in AssetDatabase.LoadAllAssetsAtPath(path))
                    {
                        if (Matches(candidate, unityType, interfaceType)) results.Add(candidate);
                    }
                }
            }

            return results
                .Distinct()
                .OrderBy(candidate => candidate.name, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        static bool Matches(UnityEngine.Object candidate, Type unityType, Type interfaceType) =>
            candidate != null && unityType.IsInstanceOfType(candidate) && interfaceType.IsInstanceOfType(candidate);

        static bool MatchesSearch(UnityEngine.Object candidate, string query)
        {
            if (string.IsNullOrWhiteSpace(query)) return true;

            var assetPath = AssetDatabase.GetAssetPath(candidate);
            return candidate.name.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 ||
                   candidate.GetType().Name.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 ||
                   assetPath.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        void Select(UnityEngine.Object candidate)
        {
            onSelected(candidate);
            editorWindow.Close();
        }
    }

    [CustomPropertyDrawer(typeof(IList<,>), true)]
    public class InterfaceListEditor : PropertyDrawer
    {
        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            Type interfaceType = IInterfaceObject.FindInterfaceObjectType(fieldInfo.FieldType, 0);
            Type unityType = IInterfaceObject.FindInterfaceObjectType(fieldInfo.FieldType, 1);

            return new SuperList(property, fieldInfo, unityType, interfaceType, property.serializedObject.targetObjects);
        }



        public class SuperList : SLS.ListUtilities.Editor.SuperListSerial
        {
            public SuperList(SerializedProperty rootProperty, FieldInfo fieldInfo, Type unityType, Type interfaceType, UnityEngine.Object[] targets) : base("Interfaces")
            {
                this.rootProperty = rootProperty;
                this.unityType = unityType;
                this.interfaceType = interfaceType;
                this.targets = targets;
                BindHeader(rootProperty);
                Serialize(rootProperty.FindPropertyRelative("serial"), fieldInfo);
                Populate();
                EstablishGetButton();
                header.RegisterCallback<DragUpdatedEvent>(OnDragUpdated);
                header.RegisterCallback<DragPerformEvent>(OnDragPerform);
            }

            public override SLS.ListUtilities.Editor.SuperList.ListItem ItemFactory() => new SuperListItem();

            public override void AddCommand()
            {
                base.AddCommand();
                ((SuperListItem)items[items.Count - 1]).OpenPicker(worldBound);
            }

            void OnDragUpdated(DragUpdatedEvent evt)
            {
                if (!GetValidDraggedObjects().Any()) return;

                DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
                evt.StopPropagation();
            }

            void OnDragPerform(DragPerformEvent evt)
            {
                UnityEngine.Object[] droppedObjects = GetValidDraggedObjects().ToArray();
                if (droppedObjects.Length == 0) return;

                DragAndDrop.AcceptDrag();
                foreach (var target in targets)
                {
                    if (target == null) continue;

                    SerializedObject serializedObject = new(target);
                    serializedObject.Update();
                    SerializedProperty listProperty = serializedObject.FindProperty(property.propertyPath);
                    if (listProperty == null || !listProperty.isArray)
                    {
                        Debug.LogWarning($"Could not find serialized list '{property.propertyPath}' on {target}.", target);
                        continue;
                    }

                    foreach (var droppedObject in droppedObjects)
                    {
                        int index = listProperty.arraySize;
                        listProperty.InsertArrayElementAtIndex(index);
                        listProperty.GetArrayElementAtIndex(index).objectReferenceValue = droppedObject;
                    }

                    serializedObject.ApplyModifiedProperties();
                }

                property.serializedObject.Update();
                Populate();
                header.UpdateCounter();
                evt.StopPropagation();
            }

            IEnumerable<UnityEngine.Object> GetValidDraggedObjects() => DragAndDrop.objectReferences
                .Where(candidate => candidate != null &&
                (unityType.IsInstanceOfType(candidate) && interfaceType.IsInstanceOfType(candidate)) || (candidate is GameObject g && g.GetComponent(interfaceType) != null));

            protected override void EstablishContextMenu(ContextualMenuPopulateEvent evt)
            {
                base.EstablishContextMenu(evt);
                evt.menu.InsertAction(0, "Get", GetItemsContextMenu);
                evt.menu.InsertAction(1, "Get from Children", GetItemsInChildrenContextMenu);
            }

            /// <summary>
            /// Clears the underlying serialized array and removes all visuals from the UI.
            /// </summary>
            protected virtual void GetItemsContextMenu(DropdownMenuAction C)
            {
                (property.serializedObject.targetObject as MonoBehaviour)
                    .gameObject.GetInterfacesForEditor(interfaceType, v =>
                {
                    property.AddArrayElement();
                    property.GetArrayElementAtIndex(property.arraySize - 1).objectReferenceValue = v;
                });
                property.serializedObject.ApplyModifiedProperties();

                Populate();
                header.UpdateCounter();
            }
            /// <summary>
            /// Clears the underlying serialized array and removes all visuals from the UI.
            /// </summary>
            protected virtual void GetItemsInChildrenContextMenu(DropdownMenuAction C)
            {
                (property.serializedObject.targetObject as MonoBehaviour)
                    .gameObject.GetInterfacesInChildrenForEditor(interfaceType, v =>
                {
                    property.AddArrayElement();
                    property.GetArrayElementAtIndex(property.arraySize - 1).objectReferenceValue = v;
                });
                property.serializedObject.ApplyModifiedProperties();

                Populate();
                header.UpdateCounter();
            }

            SerializedProperty rootProperty;
            public Type unityType { get; private set; }
            public Type interfaceType { get; private set; }
            public UnityEngine.Object[] targets { get; private set; }

        }
        public class SuperListItem : SLS.ListUtilities.Editor.SuperListSerial.ListItem
        {
            public new SuperList parent => (SuperList)base.parent;

            InterfaceObjectField objectField;

            protected override void Serialize(bool reserialize = false)
            {
                property = propertyGetter;
                if (!reserialize) return;
                objectField?.Unbind();
                objectField?.BindProperty(property);
            }

            public override void Update() => Serialize(true);

            protected override VisualElement BuildContent()
            {
                objectField = new(Index.ToString(), parent.unityType, parent.interfaceType)
                {
                    style =
                    {
                        marginRight = 2,
                        flexShrink = 1
                    }
                };
                objectField.BindProperty(property);
                return objectField;
            }

            public void OpenPicker(Rect? overrideBound = null) => objectField.OpenPicker(overrideBound);
        }
    }


}