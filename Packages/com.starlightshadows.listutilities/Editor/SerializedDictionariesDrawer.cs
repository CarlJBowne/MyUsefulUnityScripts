using System;
using System.Collections.Generic;
using System.Reflection;
using SLS.EditorUtilities;
using SLS.ListUtilities;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace SLS.ListUtilities.Editor
{
    [CustomPropertyDrawer(typeof(DictionaryS<,>), true)]
    [CustomPropertyDrawer(typeof(DictionarySReference<,>), true)]
    public class SerializedDictionaryDrawer : PropertyDrawer
    {
        public override VisualElement CreatePropertyGUI(SerializedProperty property) => new ListDrawer(property, fieldInfo);

        public class ListDrawer : SuperListSerial
        {
            public ListDrawer(SerializedProperty rootProperty, FieldInfo fieldInfo) : base(rootProperty.displayName)
            {
                Serialize(rootProperty, fieldInfo);
                //NewItemInput = new(PostItemNaming);
                //collectionBackground.Add(NewItemInput);
                EstablishGetButton();
                Populate();
                UpdateDupes();
            }

            public override void Serialize(SerializedProperty rootProperty, FieldInfo fieldInfo)
            {
                //Type setup.
                LookupTable = fieldInfo.GetValue(rootProperty.serializedObject.targetObject) as ILookupTable;
                Type[] types = fieldInfo.FieldType.GetGenericArguments(typeof(DictionaryS<,>));
                ValueType = types[1];
                KeyType = types[0];

                this.rootProperty = rootProperty;
                KeysProperty = rootProperty.FindPropertyRelative("serializedKeys");
                property = rootProperty.FindPropertyRelative("serializedValues");
                AssertProperties(rootProperty, KeysProperty, property);
                header.Foldout.BindProperty(rootProperty);
            }

            public override bool allowCounterEdit => false;
            public override bool allowGetButton => false;
            public override int Count => property.arraySize;

            public ILookupTable LookupTable { get; protected set; }
            public SerializedProperty rootProperty { get; protected set; }
            public SerializedProperty KeysProperty { get; protected set; }
            public Type ValueType { get; protected set; }
            public Type KeyType { get; protected set; }
            new public ItemDrawer this[int i] => items[i] as ItemDrawer;
            public List<bool> isDuplicate { get; protected set; }

            public override SuperList.ListItem ItemFactory() => new ItemDrawer();

            public override void ValueFactory(int i, int source = -1)
            {
                ValueFactoryOnProperty(property, i, source);
                ValueFactoryOnProperty(KeysProperty, i, source);
                property.serializedObject.ApplyModifiedProperties();
                UpdateDupes();
            }
            public override void ValueFurnace(int i)
            {
                ValueFurnaceOnProperty(property, i);
                ValueFurnaceOnProperty(KeysProperty, i);
                property.serializedObject.ApplyModifiedProperties();
                UpdateDupes();
            }
            public override void ValueReorder(int index, int destination)
            {
                ValueReorderOnProperty(property, index, destination);
                ValueReorderOnProperty(KeysProperty, index, destination);
                property.serializedObject.ApplyModifiedProperties();
                UpdateDupes();
            }

            //If the system works as I expect, this should be unnecessary.
            //protected override void AddButtonPressed() => NewItemInput.Show();
            //InsertKeyPopup<TK> NewItemInput;
            //public void PostItemNaming(object value)
            //{
            //    CreatePropertySlot(out int newID);
            //
            //    SerializedProperty keyProp = KeysProperty.GetArrayElementAtIndex(newID);
            //    keyProp.SetGenericValue(value);
            //
            //    SerializedProperty valProp = property.GetArrayElementAtIndex(newID);
            //    valProp.Reset();
            //
            //    rootProperty.serializedObject.ApplyModifiedProperties();
            //
            //    CreateItemElement(newID);
            //    Selection.Select(newID);
            //    NewItemInput.style.display = DisplayStyle.None;
            //    header.UpdateCounter(true);
            //    CallUpdateColors();
            //}


            protected override void EstablishContextMenu(ContextualMenuPopulateEvent evt)
            {
                base.EstablishContextMenu(evt);
                var list = evt.menu.MenuItems();
                list.Insert(1, new DropdownMenuAction("Remove Duplicates", RemoveDuplicatesContextMenu, DropDownMenuStatus));
            }

            void RemoveDuplicatesContextMenu(DropdownMenuAction D)
            {
                LookupTable.RemoveDuplicates();
                rootProperty.serializedObject.Update();
                Populate();
                TryForceRefreshPrefabMarkers();
            }


            public void UpdateDupes() => isDuplicate = LookupTable.Duplicates();


        }
        public class ItemDrawer : SuperListSerial.ListItem
        {
            public new ListDrawer parent => (ListDrawer)base.parent;

            public SerializedProperty KeyProp { get; protected set; }
            public VisualElement KeyField { get; protected set; }
            public PropertyField ValueField { get; protected set; }


            protected override void Builder()
            {
                base.Builder();
                UpdateBackground();
            }

            protected override void Serialize(bool reseralize = false)
            {
                this.KeyProp = parent.KeysProperty.GetArrayElementAtIndex(Index);
                this.property = parent.property.GetArrayElementAtIndex(Index);
                AssertProperties(property, KeyProp);

                if (reseralize)
                {
                    KeyField?.Unbind();
                    ValueField?.Unbind();

                    (KeyField as IBindable).BindProperty(KeyProp);
                    ValueField.BindProperty(property);
                    UpdateBackground();
                }
            }

            protected override VisualElement BuildContent()
            {
                content = new()
                {
                    style =
                    {
                            flexDirection = FlexDirection.Row,
                        flexGrow = 1f
                    }
                };

                BuildKeyField();
                BuildValueField();
                return content;
            }

            protected virtual void BuildKeyField()
            {
                if (KeyField != null) KeyField.Unbind();
                VisualElement createdKeyField;
                if (parent.KeyType == typeof(string)) createdKeyField = new TextField();
                else if (parent.KeyType == typeof(int)) createdKeyField = new IntegerField();
                else if (parent.KeyType == typeof(float)) createdKeyField = new FloatField();
                else if (parent.KeyType == typeof(double)) createdKeyField = new DoubleField();
                else createdKeyField = new PropertyField(KeyProp, "");

                // Configure KeyField common properties
                if (createdKeyField is TextField t)
                {
                    t.label = "";
                    t.style.maxHeight = EditorGUIUtility.singleLineHeight;
                    t.style.top = 0;
                    t.SetValueWithoutNotify(KeyProp.stringValue);
                    t.BindProperty(KeyProp);
                    t.isDelayed = true;
                }
                else if (createdKeyField is IntegerField i)
                {
                    i.label = "";
                    i.style.maxHeight = EditorGUIUtility.singleLineHeight;
                    i.style.top = 0;
                    i.SetValueWithoutNotify(KeyProp.intValue);
                    i.RegisterValueChangedCallback(evt => UpdateKey(evt.newValue));
                    i.BindProperty(KeyProp);
                    i.isDelayed = true;
                }
                else if (createdKeyField is FloatField f)
                {
                    f.label = "";
                    f.style.maxHeight = EditorGUIUtility.singleLineHeight;
                    f.style.top = 0;
                    f.SetValueWithoutNotify(KeyProp.floatValue);
                    f.RegisterValueChangedCallback(evt => UpdateKey(evt.newValue));
                    f.BindProperty(KeyProp);
                    f.isDelayed = true;
                }
                else if (createdKeyField is DoubleField d)
                {
                    d.label = "";
                    d.style.maxHeight = EditorGUIUtility.singleLineHeight;
                    d.style.top = 0;
                    d.SetValueWithoutNotify(KeyProp.doubleValue);
                    d.RegisterValueChangedCallback(evt => UpdateKey(evt.newValue));
                    d.BindProperty(KeyProp);
                    d.isDelayed = true;
                }
                else if (createdKeyField is PropertyField pf)
                {
                    pf.RegisterCallback<ContextualMenuPopulateEvent>(ContextMenu, TrickleDown.TrickleDown);
                    pf.RegisterValueChangeCallback(evt =>
                    {
                        SerializedProperty p = evt.changedProperty;
                        if (p.propertyType == SerializedPropertyType.ObjectReference) UpdateKey(p.objectReferenceValue);
                        else UpdateKey(p.boxedValue);
                    });
                }

                createdKeyField.style.flexBasis = new Length(30, LengthUnit.Percent);
                KeyField = createdKeyField;
            }

            protected virtual void BuildValueField()
            {
                // Create the value field first so we can inspect whether it draws as a foldout
                ValueField?.Unbind();
                ValueField = new PropertyField(property, "").AddTo(content, v =>
                {
                    v.style.flexBasis = new Length(70, LengthUnit.Percent);
                    v.style.marginRight = 2;
                    v.style.flexGrow = 1f;
                });

                // If the value field contains a Foldout, place the key field into the foldout header next to the label

                if (ValueField.IsFoldout(out Foldout foldout)) foldout.DelayedBuild(PostIsFoldout);
                else
                {
                    content.Remove(ValueField);
                    // Default layout: key on left, value on right
                    KeyField.style.flexBasis = new Length(30, LengthUnit.Percent);
                    content.Add(KeyField);
                    content.Add(ValueField);
                    ValueField.BindProperty(property);
                    // ValueField already added
                }

            }

            protected override void PostContent()
            {
                ContextMenuTarget = KeyField;
                base.PostContent();
            }

            protected virtual void PostIsFoldout(Foldout foldout)
            {
                // Make foldout take the full width of the item
                foldout.style.flexBasis = new Length(100, LengthUnit.Percent);
                foldout.style.flexGrow = 1f;
                foldout.style.marginLeft = 8;

                // Try to find the toggle/label container and insert the key field there
                var toggle = foldout.Q<Toggle>(null, Foldout.toggleUssClassName);
                var label = toggle?.Q<Label>(null, "unity-label");
                var insertParent = label?.parent ?? (VisualElement)toggle ?? foldout;

                // Add key field to the header area
                insertParent.Add(KeyField);

                // Adjust layout so label stays left and key field to the right
                if (label != null)
                {
                    label.text = label.text.Replace("Element ", "");
                    label.style.flexGrow = 0;
                    label.ShrinkToTextWidth();
                }
                KeyField.style.flexGrow = 1f;
                KeyField.style.alignSelf = Align.FlexEnd;


                //if (KeyField is TextField T)
                //    T.RegisterValueChangedCallback(ev => UpdateKey());
                //else if (KeyField is PropertyField P)
                //    P.RegisterValueChangeCallback(ev => UpdateKey());
                //else if (KeyField is IntegerField I)
                //    I.RegisterValueChangedCallback(ev => UpdateKey());
                //else if (KeyField is FloatField F)
                //    F.RegisterValueChangedCallback(ev => UpdateKey());
                //else if (KeyField is DoubleField D)
                //    D.RegisterValueChangedCallback(ev => UpdateKey());

            }

            protected override void UpdateBackground()
            {
                base.UpdateBackground();
                Invalid = parent.isDuplicate[Index];
            }

            protected virtual void UpdateKey(object newValue)
            {
                parent.UpdateDupes();
                UpdateBackground();
                for (int i = Index + 1; i < parent.visCount; i++) parent[i].UpdateBackground();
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
    [CustomPropertyDrawer(typeof(HashedListS<>), true)]
    [CustomPropertyDrawer(typeof(HashedListSReference<>), true)]
    public class HashedListDrawer : PropertyDrawer
    {
        public override VisualElement CreatePropertyGUI(SerializedProperty property) => new ListDrawer(property, fieldInfo);

        public class ListDrawer : SerializedDictionaryDrawer.ListDrawer
        {
            public ListDrawer(SerializedProperty rootProperty, FieldInfo fieldInfo) : base(rootProperty, fieldInfo) { }

            public override void Serialize(SerializedProperty rootProperty, FieldInfo fieldInfo)
            {
                //Type setup.
                LookupTable = fieldInfo.GetValue(rootProperty.serializedObject.targetObject) as ILookupTable;
                Type[] types = fieldInfo.FieldType.GetGenericArguments(typeof(HashedListS<>));
                ValueType = types[1];
                KeyType = typeof(string);

                this.rootProperty = rootProperty;
                KeysProperty = rootProperty.FindPropertyRelative("serializedKeys");
                HashesProperty = property.FindPropertyRelative("serializedHashes");
                property = rootProperty.FindPropertyRelative("serializedValues");
                AssertProperties(rootProperty, KeysProperty, property);
                header.Foldout.BindProperty(rootProperty);
            }

            public SerializedProperty HashesProperty { get; private set; }

            public static Type HashType { get; } = typeof(int);

            public override void ValueFactory(int i, int source = -1)
            {
                ValueFactoryOnProperty(property, i, source);
                ValueFactoryOnProperty(KeysProperty, i, source);
                ValueFactoryOnProperty(HashesProperty, i, source);
                property.serializedObject.ApplyModifiedProperties();
                UpdateDupes();
            }
            public override void ValueFurnace(int i)
            {
                ValueFurnaceOnProperty(property, i);
                ValueFurnaceOnProperty(KeysProperty, i);
                ValueFurnaceOnProperty(HashesProperty, i);
                property.serializedObject.ApplyModifiedProperties();
                UpdateDupes();
            }
            public override void ValueReorder(int index, int destination)
            {
                ValueReorderOnProperty(property, index, destination);
                ValueReorderOnProperty(KeysProperty, index, destination);
                ValueReorderOnProperty(HashesProperty, index, destination);
                property.serializedObject.ApplyModifiedProperties();
                UpdateDupes();
            }
        }
        public class ItemDrawer : SerializedDictionaryDrawer.ItemDrawer
        {
            public new ListDrawer parent => (ListDrawer)base.parent;

            protected override void Serialize(bool reseralize = false)
            {
                this.KeyProp = parent.KeysProperty.GetArrayElementAtIndex(Index);
                this.property = parent.property.GetArrayElementAtIndex(Index);
                this.HashProp = parent.HashesProperty.GetArrayElementAtIndex(Index);
                AssertProperties(property, KeyProp, HashProp);

                if (reseralize)
                {
                    KeyField?.Unbind();
                    ValueField?.Unbind();

                    KeyField.BindProperty(KeyProp);
                    ValueField.BindProperty(property);
                    UpdateBackground();
                }

            }
            protected override void BuildKeyField()
            {
                KeyField?.Unbind();
                KeyField = new TextField("")
                {
                    label = "",
                    style =
                    {
                        maxHeight = EditorGUIUtility.singleLineHeight,
                        top = 0,
                        flexBasis = new Length(30, LengthUnit.Percent),
                    },
                    isDelayed = true
                };
                KeyField.SetValueWithoutNotify(KeyProp.stringValue);
                KeyField.RegisterValueChangedCallback(UpdateKey);
                KeyField.BindProperty(KeyProp);

            }
            protected override void PostIsFoldout(Foldout foldout)
            {
                // Make foldout take the full width of the item
                foldout.style.flexBasis = new Length(100, LengthUnit.Percent);
                foldout.style.flexGrow = 1f;
                foldout.style.marginLeft = 8;

                // Try to find the toggle/label container and insert the key field there
                var toggle = foldout.Q<Toggle>(null, Foldout.toggleUssClassName);
                var label = toggle?.Q<Label>(null, "unity-label");
                var insertParent = label?.parent ?? (VisualElement)toggle ?? foldout;

                // Add key field to the header area
                insertParent.Add(KeyField);

                // Adjust layout so label stays left and key field to the right
                if (label != null)
                {
                    label.text = label.text.Replace("Element ", "");
                    label.style.flexGrow = 0;
                    label.ShrinkToTextWidth();
                }
                KeyField.style.flexGrow = 1f;
                KeyField.style.alignSelf = Align.FlexEnd;

                ValueField.BindProperty(property);

                ContextMenuTarget = KeyField;
                KeyField.tooltip = $"Hash: {HashProp.intValue}";
            }

            public SerializedProperty HashProp { get; protected set; }
            public new TextField KeyField
            {
                get => (TextField)base.KeyField;
                set => base.KeyField = value;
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

            protected virtual void UpdateKey(ChangeEvent<string> evt)
            {
                HashProp.intValue = evt.newValue.Hash();
                KeyField.tooltip = $"Hash: {HashProp.intValue}";
                parent.UpdateDupes();
                UpdateBackground();
                for (int i = Index + 1; i < parent.visCount; i++) (parent[i] as ItemDrawer).UpdateBackground();
            }

        }


    }

    public class InsertKeyPopup<T> : EnterDataMenu
    {
        public InsertKeyPopup(Action<T> postAction) : base(null, true)
        {
            this.postAction = postAction;
            style.flexDirection = FlexDirection.Row;
            this.Display(false);

            Func<dynamic> get = null;

            // Build the appropriate field for type T and wire change callbacks to invoke the post action
            Field = typeof(T) == typeof(string) ? new TextField().AddTo(this, f =>
            {
                TextField = f;
                f.label = "Insert Key:";
                f.isDelayed = true;
                f.style.flexGrow = 1f;
                PrepAction = () => f.SetValueWithoutNotify(""); //Set to default on Show
                get = () => f.text;

            }) : typeof(UnityEngine.Object).IsAssignableFrom(typeof(T)) ? new ObjectField().AddTo(this, f =>
            {
                f.label = "Insert Key:";
                f.style.flexGrow = 1f;
                PrepAction = () => f.SetValueWithoutNotify(null); //Set to default on Show
                get = () => f.value;

            }) : typeof(T) == typeof(int) ? new IntegerField().AddTo(this, f =>
            {
                f.label = "Insert Key:";
                f.isDelayed = true;
                f.style.flexGrow = 1f;
                PrepAction = () => f.SetValueWithoutNotify(0);
                get = () => f.value;

            }) : typeof(T) == typeof(double) ? new FloatField().AddTo(this, f =>
            {
                f.label = "Insert Key:";
                f.isDelayed = true;
                f.style.flexGrow = 1f;
                PrepAction = () => f.SetValueWithoutNotify(1f);
                get = () => f.value;

            }) : typeof(T) == typeof(Color) ? new ColorField().AddTo(this, f =>
            {
                f.label = "Insert Key:";
                f.style.flexGrow = 1f;
                PrepAction = () => f.SetValueWithoutNotify(Color.white);
                get = () => f.value;

            }) : typeof(T).IsEnum ? new EnumField(default(T) as System.Enum).AddTo(this, f =>
            {
                f.label = "Insert Key:";
                f.style.flexGrow = 1f;
                PrepAction = () => f.SetValueWithoutNotify(default(T) as System.Enum);
                get = () => f.value;

            }) : new PopupField<T>().AddTo(this, f =>
            {
                f.label = "Insert Key:";
                f.style.flexGrow = 1f;
                T def = f.value;
                PrepAction = () => f.SetValueWithoutNotify(def);
                get = () => f.value;
            });

            // Provide a finish button similar to EnterDataMenu
            FinishButton = new Button(Invoke).AddTo(this);
            FinishButton.style.width = 20;
            FinishButton.text = "+";
            FinishButton.style.backgroundColor = new Color(.5f, .75f, .5f);

            // helper to invoke the generic post action with some resilience to type mismatches
            void Invoke()
            {
                if (this.postAction == null) return;
                try
                {
                    this.postAction(get.Invoke());
                }
                catch
                {
                    try
                    {
                        var converted = Convert.ChangeType(get.Invoke(), typeof(T));
                        this.postAction((T)converted);
                    }
                    catch { }
                }
                this.Display(false);
                Blur();
            }
        }

        VisualElement Field;
        Action<T> postAction;
        Action PrepAction;

        public override void Show()
        {
            PrepAction?.Invoke();
            if (!parent.IsDisplay()) parent.Display(true);
            this.Display(!this.IsDisplay());
            Field?.Focus();
        }
    }

}
