using System;
using System.Collections.Generic;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using SLS.EditorUtilities;
using SLS.ListUtilities;
using SLS.ListUtilities.Editor;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using static Polymorph;
using static SLS.ListUtilities.Editor.SerializedDictionaryPropDrawer;

public class PolymorphEditors
{

    #region Utilities

    public static void ShowChooseTypeMenu(Type baseType, bool showNullOption, Action<Type> result)
    {
        GenericMenu menu = new();


        List<Type> types = Polymorph.GetSubtypes(baseType);
        for (int i = 0; i < types.Count; i++) Add(types[i]);
        void Add(Type t)
        {
            string name = t.Name;
            //if (name.Contains('\'')) name = name.Replace('\'', '<') + '>';
            menu.AddItem(new GUIContent(name), false, () => { result?.Invoke(t); });
        }

        if (showNullOption) menu.AddItem(new GUIContent("Nullify"), false, () => { result?.Invoke(null); });

        menu.ShowAsContext();
    }

    private static Type GetDeclaredFieldType(SerializedProperty property)
    {
        if (property == null) return null;

        // If Unity gives a managedReferenceFieldTypename, try to parse it first.
        if (!string.IsNullOrEmpty(property.managedReferenceFieldTypename))
        {
            // managedReferenceFieldTypename can contain tokens; try to resolve each token to a Type.
            var parts = property.managedReferenceFieldTypename.Split(' ');
            foreach (var part in parts)
            {
                var t = Type.GetType(part);
                if (t != null) return t;
            }
        }

        // Fall back to reflection over the target object and the propertyPath.
        object target = property.serializedObject.targetObject;
        if (target == null) return null;

        Type currentType = target.GetType();
        string path = property.propertyPath;
        string[] tokens = path.Split('.');

        for (int i = 0; i < tokens.Length; i++)
        {
            string token = tokens[i];

            if (token == "Array")
            {
                // 'Array' is followed by 'data[x]' token; the element type will be handled when we hit data[...]
                continue;
            }

            if (token.StartsWith("data["))
            {
                // The previous field was a collection; get its element type.
                if (currentType.IsArray)
                {
                    currentType = currentType.GetElementType() ?? currentType;
                }
                else if (currentType.IsGenericType)
                {
                    var genDef = currentType.GetGenericTypeDefinition();
                    if (genDef == typeof(List<>) || currentType.GetInterfaces().Any(iFace => iFace.IsGenericType && iFace.GetGenericTypeDefinition() == typeof(IEnumerable<>)))
                    {
                        currentType = currentType.GetGenericArguments()[0];
                    }
                    else
                    {
                        // Unknown collection type; abort resolution.
                        return null;
                    }
                }
                else
                {
                    // Unknown collection shape; cannot resolve element type.
                    return null;
                }
                continue;
            }

            FieldInfo field = GetFieldInfoRecursive(currentType, token);
            if (field == null)
            {
                // Could not find the field; abort.
                return null;
            }

            currentType = field.FieldType;
        }

        // If the final resolved type is a collection, return its element type.
        if (currentType.IsArray) return currentType.GetElementType() ?? currentType;
        if (currentType.IsGenericType && currentType.GetGenericTypeDefinition() == typeof(List<>))
            return currentType.GetGenericArguments()[0];

        return currentType;
    }

    private static FieldInfo GetFieldInfoRecursive(Type type, string fieldName)
    {
        while (type != null)
        {
            var flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            var fi = type.GetField(fieldName, flags);
            if (fi != null) return fi;

            // Unity sometimes stores auto-property fields as backing fields with this pattern.
            string backing = $"<{fieldName}>k__BackingField";
            fi = type.GetField(backing, flags);
            if (fi != null) return fi;

            type = type.BaseType;
        }
        return null;
    }

    private static Type GetDeclaredFieldType(FieldInfo fieldInfo, SerializedProperty property)
    {
        Type fieldType = fieldInfo?.FieldType;
        while (fieldType != null)
        {
            if (typeof(Polymorph).IsAssignableFrom(fieldType)) return fieldType;
            if (fieldType.IsArray)
            {
                fieldType = fieldType.GetElementType();
                continue;
            }
            if (fieldType.IsGenericType)
            {
                Type polymorphType = fieldType.GetGenericArguments()
                    .FirstOrDefault(type => typeof(Polymorph).IsAssignableFrom(type));
                if (polymorphType != null) return polymorphType;
            }
            fieldType = fieldType.BaseType;
        }

        return GetDeclaredFieldType(property);
    }


    #endregion

    #region Core Drawers

    public class HeaderDrawer : Foldout
    {
        public HeaderDrawer(SerializedProperty property, Type declaredType = null, Action onSetCallback = null, bool allowTypeChange = true)
        {
            this.property = property;
            bindingPath = property.propertyPath;
            BaseType = declaredType ?? GetDeclaredFieldType(null, property) ?? typeof(Polymorph);
            CurrentType = this.property?.managedReferenceValue?.GetType();
            name = $"HeaderDrawer-{BaseType.Name}-{this.property.name}";
            OnSetCallback = onSetCallback;

            ChangeButton = new Button(ChangeButtonClicked)
            {
                name = "Type Chooser",
                text = CurrentType?.Name ?? "",
                style =
                {
                    alignSelf = Align.FlexEnd,
                    unityTextAlign = TextAnchor.MiddleCenter,
                    marginLeft = StyleKeyword.Auto,
                    marginRight = 0,
                    marginBottom = 0,
                    paddingLeft = 6,
                    paddingRight = 6,
                    minWidth = Length.Percent(20f),
                    height = 16,
                    flexShrink = 0,
                }
            };
            ChangeButton.SetEnabled(allowTypeChange);
            void ChangeButtonClicked() => ShowChooseTypeMenu(BaseType, CurrentType != null, UpdateType);

            Foldout.text = property.displayName;
            Foldout.bindingPath = property.propertyPath;
            Foldout.BindProperty(property);
            Foldout.style.flexGrow = 1f;

            FoldoutToggle = Foldout.Q<Toggle>(null, Foldout.toggleUssClassName);
            Label = FoldoutToggle?.Q<Label>(null, "unity-label");
            Arrow = FoldoutToggle?.Q<VisualElement>(null, "unity-foldout__checkmark");
            ContentContainer = Foldout.Q<VisualElement>(null, Foldout.contentUssClassName);

            if (Label != null)
            {
                Label.text = property.displayName;
                Label.style.flexGrow = 1;
                Label.style.unityTextAlign = TextAnchor.MiddleLeft;
                Label.RegisterCallback<PointerUpEvent>(evt =>
                {
                    if (evt.button != 1 || Foldout.panel == null) return;
                    using PointerUpEvent labelEvent = PointerUpEvent.GetPooled(evt);
                    labelEvent.target = Foldout;
                    Foldout.panel.visualTree.SendEvent(labelEvent);
                });
            }
            if (FoldoutToggle != null)
            {
                FoldoutToggle.style.flexDirection = FlexDirection.Row;
                FoldoutToggle.Add(ChangeButton);
            }
            if (ContentContainer != null) ContentContainer.style.marginLeft = 10;

            this.DelayedBuild(Update);
        }

        #region Pieces

        public Foldout Foldout => this;
        public Toggle FoldoutToggle { get; protected set; }
        public VisualElement Arrow { get; protected set; }
        public Label Label { get; protected set; }
        public VisualElement ContentContainer { get; protected set; }
        public Button ChangeButton { get; protected set; }

        #endregion

        #region Data

        public SerializedProperty property { get; protected set; }
        public Type BaseType { get; protected set; }
        public Type CurrentType { get; protected set; }
        bool bodyInvalid = true;
        public Action<Type> OnTypeChanged;
        public bool drawnSuccessfully { get; private set; } = false;
        Action OnSetCallback;
        void Update()
        {
            Type actualType = property?.managedReferenceValue?.GetType();
            if (CurrentType != actualType) bodyInvalid = true;
            CurrentType = actualType;
            if (ChangeButton != null) ChangeButton.text = CurrentType?.Name ?? "";

            if (Arrow != null)
            {
                Arrow.style.visibility = CurrentType != null ? Visibility.Visible : Visibility.Hidden;
                Arrow.SetEnabled(CurrentType != null);
            }
            if (CurrentType == null) expanded = false;

            if (ContentContainer == null) return;
            if (property.managedReferenceValue is Polymorph polymorph && bodyInvalid)
            {
                ContentContainer.Clear();
                polymorph.OverrideBody(ContentContainer, property);
                bodyInvalid = false;
            }
            else if (property.managedReferenceValue == null)
            {
                ContentContainer.Clear();
                bodyInvalid = false;
            }
        }

        #endregion

        void UpdateType(Type t) => UpdateType(t, false);
        void UpdateType(Type t, bool forceRebuild = false)
        {
            if (property == null || (t == CurrentType && !forceRebuild)) return;

            CurrentType = t;
            SetValueWithoutNotify(t != null ? Activator.CreateInstance(t) as Polymorph : null);

            if (FoldoutToggle != null) FoldoutToggle.value = t != null;

            property.serializedObject.ApplyModifiedProperties();

            bodyInvalid = true;
            Update();

            OnTypeChanged?.Invoke(property?.managedReferenceValue?.GetType());
            OnSetCallback?.Invoke();
        }

        public bool expanded
        {
            get => base.value;
            set => base.value = value;
        }
        new public Polymorph value
        {
            get => property.managedReferenceValue as Polymorph;
            set
            {
                Polymorph oldVal = property.managedReferenceValue as Polymorph;
                try { property.serializedObject.Update(); } catch { }
                property.managedReferenceValue = value;
                try { property.serializedObject.ApplyModifiedProperties(); } catch { }
                Update();
                using ChangeEvent<Polymorph> evt = ChangeEvent<Polymorph>.GetPooled(oldVal, value);
                evt.target = this;
                SendEvent(evt);
            }
        }
        public void SetValueWithoutNotify(Polymorph newValue)
        {
            if (property != null)
            {
                try { property.serializedObject.Update(); } catch { }
                property.managedReferenceValue = newValue;
                try { property.serializedObject.ApplyModifiedProperties(); } catch { }
            }
            Update();
        }
    }
    public class TabbedDrawer : VisualElement
    {
        public TabbedDrawer() : base()
        {
            name = "TabbedDrawer";
            tabView = new TabView();
            this.Add(tabView);
            tabView.Q<VisualElement>("unity-tab-view__header-container").style.flexGrow = 1;
            tabs = new();
        }

        TabView tabView;
        List<Tab> tabs;

        public void Add(string displayName, SerializedProperty prop)
        {
            Tab newTab = new(displayName, prop);
            tabView.Add(newTab);
        }

        public class Tab : UnityEngine.UIElements.Tab
        {
            public Tab(string title, SerializedProperty property) : base(title)
            {
                displayName = title;
                this.property = property;
                tabHeader.style.paddingLeft = 5;
                tabHeader.style.paddingRight = 5;
                tabHeader.style.flexGrow = 1f;
                tabHeader.style.justifyContent = Justify.Center;

                //contentContainer.Add(new Label($"Content for {displayName}")); //(Debug thing.)

                bodyDrawer = new HeaderDrawer(property);
                contentContainer.Add(bodyDrawer);

                UpdateLiteralObject(property.managedReferenceValue?.GetType());
                bodyDrawer.OnTypeChanged += UpdateLiteralObject;
            }

            public string displayName { get; private set; }
            public SerializedProperty property { get; private set; }
            public HeaderDrawer bodyDrawer { get; private set; }


            private void UpdateLiteralObject(Type T) => tabHeader.style.color = T != null ? Color.white : Color.gray;
        }
    }

    public class ListDrawer : SuperListSerial
    {
        protected SerializedProperty rootProperty;
        public Type baseType;

        public ListDrawer(SerializedProperty rootProperty, FieldInfo fieldInfo, bool BindImmediately = true)
            : base("Polymorph List")
        {
            this.fieldInfo = fieldInfo;

            Type genType = fieldInfo.FieldType.FindGenericAncestor()
                ?? throw new Exception("This List is somehow not scoped. WTF did you do?");
            baseType = genType.GenericTypeArguments[0];

            ShowTypeChooser = () => { ShowChooseTypeMenu(baseType, false, TypeChosen); };

            if (BindImmediately) BindProperty(rootProperty);
        }

        public void BindProperty(SerializedProperty input)
        {
            rootProperty = input;
            BindHeader(input);
            Serialize(input.FindPropertyRelative("items"), fieldInfo);
            Populate();
            EstablishGetButton();
        }

        public override void ValueReorder(int index, int destination)
        {
            int first = Math.Min(index, destination);
            int last = Math.Min(Math.Max(index, destination), items.Count - 1);
            for (int i = first; i <= last; i++) items[i].content?.Unbind();

            base.ValueReorder(index, destination);
            property.serializedObject.Update();
        }

        public override SuperList.ListItem ItemFactory() => new ItemDrawer();

        public override bool allowCounterEdit => false;

        public override void AddCommand() => ShowTypeChooser?.Invoke();


        public Action ShowTypeChooser;

        public virtual void TypeChosen(Type chosen)
        {
            if (chosen == null) return;
            int newID = Selection.NewItemID;
            ValueFactory(newID);
            property.GetArrayElementAtIndex(newID).managedReferenceValue = Activator.CreateInstance(chosen);
            property.serializedObject.ApplyModifiedProperties();
            AddItem(ItemFactory(), newID);
            items[newID].Build();
            Selection.Select(newID);
        }

        public class ItemDrawer : SuperListSerial.ListItem
        {
            public new ListDrawer parent => (ListDrawer)base.parent;

            public override void Update() => Rebuild();

            void Rebuild()
            {
                content?.Unbind();
                content?.RemoveFromHierarchy();
                Builder();
                hierarchy.Add(content);
                content.style.flexGrow = 1f;
                content.style.minHeight = 14;
            }

            protected override VisualElement BuildContent()
            {
                HeaderDrawer result = new(property, parent.baseType, allowTypeChange: false);
                result.style.marginLeft = 14;
                result.style.marginRight = 3;
                return result;
            }
            protected override void PostContent()
            {
                ContextMenuTarget = (content as HeaderDrawer).FoldoutToggle;
                base.PostContent();
            }
        }

    }
    public class DictionaryDrawer : HashedListDrawer
    {
        private Type targetBaseType;

        public DictionaryDrawer(SerializedProperty rootProperty, FieldInfo fieldInfo) : base(rootProperty, fieldInfo)
        {
            header.AddButton.clicked -= AddCommand;
            header.AddButton.clicked += AddButtonPressed;
        }

        public override void Serialize(SerializedProperty rootProperty, FieldInfo fieldInfo)
        {
            //Type setup.
            LookupTable = fieldInfo.GetValue(rootProperty.serializedObject.targetObject) as ILookupTable;
            targetBaseType = fieldInfo.FieldType.GetGenericArguments(typeof(Polymorph.Dictionary<>))[0];

            this.rootProperty = rootProperty;
            KeysProperty = rootProperty.FindBackingFieldRelative("serializedKeys");
            HashesProperty = rootProperty.FindBackingFieldRelative("serializedHashes");
            property = rootProperty.FindBackingFieldRelative("serializedValues");
            AssertProperties(rootProperty, KeysProperty, HashesProperty, property);
            header.Foldout.BindProperty(rootProperty);
            UpdateDupes();
        }

        public override SuperList.ListItem ItemFactory() => new ItemDrawer();
        public override bool allowCounterEdit => false;
        public override bool allowDuplicate => false;
        public override bool allowGetButton => false;
        public override int Count => property != null ? property.arraySize : 0;


        EnterPolyDataMenu enterDataMenu;
        public class EnterPolyDataMenu : EnterDataMenu
        {
            public EnterPolyDataMenu(Action<string, Type> result, Type baseType, bool Override = false) : base(null, true)
            {
                if (Override) return;
                style.flexDirection = FlexDirection.Row;
                this.Display(false);

                TextField = new TextField("").AddTo(this);
                TextField.style.flexGrow = 1f;

                Types = Polymorph.GetSubtypes(baseType);

                TypeField = new PopupField<Type>(Types, -1, Name, Name).AddTo(this);
                string Name(Type t) => t?.Name.Replace($"{baseType.Name}+", "");
                TypeField.style.width = Length.Percent(40);
                TypeField.style.flexShrink = 0;

                Result = result;
                FinishButton = new Button(Complete).AddTo(this);
                FinishButton.style.width = 20;
                FinishButton.text = "+";
                FinishButton.style.backgroundColor = new Color(.5f, .75f, .5f);
            }

            public PopupField<Type> TypeField { get; protected set; }
            public List<Type> Types { get; protected set; }
            new public Action<string, Type> Result { get; protected set; }

            protected override void Complete()
            {
                Result?.Invoke(TextField.text, TypeField.value);
                TextField.SetValueWithoutNotify("");
                TypeField.value = null;
                this.Display(false);
            }
        }

        public virtual void AddButtonPressed()
        {
            PolymorphEditors.ShowChooseTypeMenu(targetBaseType, false, TypeChosen);
        }

        public virtual void TypeChosen(Type chosen)
        {
            if (chosen == null) return;
            int newID = Selection.NewItemID;
            ValueFactory(newID);

            // ensure a stable name and corresponding hash key for the new slot
            SerializedProperty nameProp = KeysProperty.GetArrayElementAtIndex(newID);
            nameProp.stringValue = $"New {chosen.Name}";

            SerializedProperty keyProp = HashesProperty.GetArrayElementAtIndex(newID);
            keyProp.intValue = $"New {chosen.Name}".Hash();

            SerializedProperty valProp = property.GetArrayElementAtIndex(newID);
            valProp.managedReferenceValue = Activator.CreateInstance(chosen);

            property.serializedObject.ApplyModifiedProperties();

            AddItem(ItemFactory(), newID);
            items[newID].Build();
            Selection.Select(newID);
        }

        public override SuperList Populate()
        {
            base.Populate();
            CallUpdateColors();
            return this;
        }

        public override void ValueFactory(int index, int source = -1)
        {
            ValueFactoryOnProperty(property, index, source);
            ValueFactoryOnProperty(KeysProperty, index, source);
            ValueFactoryOnProperty(HashesProperty, index, source);
            property.serializedObject.ApplyModifiedProperties();
        }

        public override void ValueFurnace(int index)
        {
            ValueFurnaceOnProperty(property, index);
            ValueFurnaceOnProperty(KeysProperty, index);
            ValueFurnaceOnProperty(HashesProperty, index);
            property.serializedObject.ApplyModifiedProperties();
        }

        public override void ValueReorder(int index, int destination)
        {
            int first = Math.Min(index, destination);
            int last = Math.Min(Math.Max(index, destination), items.Count - 1);
            for (int i = first; i <= last; i++) items[i].content?.Unbind();

            ValueReorderOnProperty(property, index, destination);
            ValueReorderOnProperty(KeysProperty, index, destination);
            ValueReorderOnProperty(HashesProperty, index, destination);
            property.serializedObject.ApplyModifiedProperties();
            property.serializedObject.Update();
        }

        protected override void EstablishContextMenu(ContextualMenuPopulateEvent evt)
        {
            base.EstablishContextMenu(evt);
            if (LookupTable != null)
            {
                var list = evt.menu.MenuItems();
                list.Insert(1, new DropdownMenuAction("Remove Duplicates", RemoveDuplicatesContextMenu, DropDownMenuStatus));
            }
        }

        void RemoveDuplicatesContextMenu(DropdownMenuAction D)
        {
            LookupTable?.RemoveDuplicates();
            property.serializedObject.Update();
            Populate();
            TryForceRefreshPrefabMarkers();
        }

        public void CallUpdateColors()
        {
            if (LookupTable == null || items == null) return;
            List<bool> dupes = LookupTable.Duplicates();
            for (int i = 0; i < items.Count; i++)
            {
                if (i < dupes.Count) items[i].Invalid = dupes[i];
            }
        }

        public class ItemDrawer : SuperListSerial.ListItem
        {
            public new DictionaryDrawer parent => (DictionaryDrawer)base.parent;

            public override void Update() => Rebuild();

            void Rebuild()
            {
                content?.Unbind();
                content?.RemoveFromHierarchy();
                Builder();
                hierarchy.Add(content);
                content.style.flexGrow = 1f;
                content.style.minHeight = 14;
            }

            protected override void Serialize(bool reserialize = false)
            {
                property = propertyGetter;
                KeyProp = parent.KeysProperty.GetArrayElementAtIndex(Index);
                HashProp = parent.HashesProperty.GetArrayElementAtIndex(Index);
                ValueProp = property;
                AssertProperties(KeyProp, HashProp, ValueProp);
            }

            public SerializedProperty KeyProp { get; protected set; }
            public TextField KeyField { get; protected set; }
            public SerializedProperty HashProp { get; protected set; }
            public SerializedProperty ValueProp { get; protected set; }
            public HeaderDrawer ValueHeader { get; protected set; }

            protected override VisualElement BuildContent()
            {
                UpdateBackground();

                content = new VisualElement()
                {
                    style =
                    {
                        flexDirection = FlexDirection.Row,
                        flexGrow = 1f
                    }
                };

                ValueHeader = new HeaderDrawer(ValueProp, parent.targetBaseType, allowTypeChange: false)
                {
                    style =
                    {
                        flexBasis = new Length(70, LengthUnit.Percent),
                        marginRight = 2,
                        marginLeft = 12,
                        flexGrow = 1f
                    }
                }.AddTo(content).DelayedBuild(() =>
                {
                    // Name field (visible)
                    KeyField?.Unbind();
                    KeyField = new TextField().AddTo(ValueHeader.Label.parent, k =>
                    {
                        k.style.flexBasis = Length.Percent(50);
                        k.label = "";
                        k.style.height = EditorGUIUtility.singleLineHeight - 2;
                        k.style.flexGrow = 1;
                        k.SendToBack();
                        ValueHeader.Arrow.SendToBack();
                        ValueHeader.Arrow.style.marginRight = 0;
                        ValueHeader.Label.style.marginLeft = 4;
                        ValueHeader.Label.style.flexGrow = 0;
                        ValueHeader.Label.ShrinkToTextWidth();
                        ValueHeader.ChangeButton.BringToFront();

                        k.SetValueWithoutNotify(KeyProp.stringValue);

                        k.SetValueWithoutNotify(KeyProp.stringValue);
                        k.BindProperty(KeyProp);
                        k.isDelayed = true;
                        // When name changes, update the hash key and propagate duplicate checks
                        k.DelayedBuild(() => k.RegisterValueChangedCallback(ev =>
                        {
                            KeyProp.stringValue = ev.newValue;
                            HashProp.intValue = ev.newValue.Hash();
                            KeyProp.serializedObject.ApplyModifiedProperties();
                            parent.CallUpdateColors();
                        }));

                        k.tooltip = $"Key: {HashProp.intValue}";
                        k.RegisterValueChangedCallback(ev =>
                        {
                            HashProp.intValue = ev.newValue.Hash();
                            k.tooltip = $"Key: {HashProp.intValue}";
                            parent.CallUpdateColors();
                        });

                        ContextMenuTarget = k;


                    });
                });

                return content;
            }


            protected override void PostContent()
            {
                ContextMenuTarget = KeyField;
                base.PostContent();
            }

            protected override void ContextMenu(ContextualMenuPopulateEvent evt)
            {
                var list = evt.menu.MenuItems();
                bool deleteFound = false;
                for (int i = 0; i < list.Count; i++)
                {
                    if (list[i] is not DropdownMenuAction iAction) continue;

                    if (iAction.name.StartsWith("Apply to Prefab")) list[i] = new DropdownMenuAction(iAction.name, T => ApplyOrRevertContextMenu(iAction), DropDownMenuStatus);
                    if (iAction.name.StartsWith("Revert")) list[i] = new DropdownMenuAction(iAction.name, T => ApplyOrRevertContextMenu(iAction), DropDownMenuStatus);

                    if (iAction.name == "Duplicate Array Element")
                    {
                        list.RemoveAt(i);
                        i--;
                    }
                    if (iAction.name == "Delete Array Element")
                    {
                        list[i] = new DropdownMenuAction("Delete", DeleteContextMenu, DropDownMenuStatus);
                        deleteFound = true;
                    }
                }
                if (!deleteFound)
                    list.Add(new DropdownMenuAction("Delete", DeleteContextMenu, DropDownMenuStatus));
            }
        }
    }



    #endregion

    #region Property Drawers

    [CustomPropertyDrawer(typeof(Polymorph), true)]
    public class DirectDrawer : PropertyDrawer
    {
        public override VisualElement CreatePropertyGUI(SerializedProperty property)
            => new HeaderDrawer(property, GetDeclaredFieldType(fieldInfo, property));
    }

    [CustomPropertyDrawer(typeof(Single<>), true)]
    public class SingleDrawer : PropertyDrawer
    {
        SerializedProperty property;
        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            this.property = property;
            return new HeaderDrawer(property.FindPropertyRelative("value"), GetDeclaredFieldType(fieldInfo, property), OnSet);
        }

        void OnSet()
        {
        }
    }

    [CustomPropertyDrawer(typeof(ListOf<>), true)]
    public class ListOfDrawer : PropertyDrawer
    {
        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            ListDrawer list = new(property, fieldInfo);
            return list;
        }
    }

    [CustomPropertyDrawer(typeof(UniqueList<>), true)]
    public class UniqueListDrawer : ListOfDrawer
    {
        ListDrawer list;

        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            list = new(property, fieldInfo);
            list.ShowTypeChooser = ShowTypeChooser;
            return list;
        }

        void ShowTypeChooser()
        {
            GenericMenu menu = new();

            List<Type> types = GetSubtypes(list.baseType).ToList();

            for (int i = 0; i < list.Count; i++)
            {
                SerializedProperty elem = list.property.GetArrayElementAtIndex(i);
                if (elem != null && elem.managedReferenceValue != null) types.Remove(elem.managedReferenceValue.GetType());
            }

            if (types.Count != 0)
            {
                foreach (Type t in types)
                {
                    if (t == list.baseType) continue;
                    menu.AddItem(new GUIContent(t.Name), false, () => { list.TypeChosen(t); });
                }

                menu.ShowAsContext();
            }
        }

    }

    [CustomPropertyDrawer(typeof(Dictionary<>), true)]
    public class DictionaryOfDrawer : PropertyDrawer
    {
        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            // Make a concrete generic drawer type for the dictionary value type
            var display = new DictionaryDrawer(property, fieldInfo) as VisualElement;
            return display;
        }

    }
    #endregion
}
