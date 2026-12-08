using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization.Formatters.Binary;
using SLS.EditorUtilities;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.Windows;
using static SLS.ListUtilities.Editor.SuperList;

namespace SLS.ListUtilities.Editor
{
    /// <summary>
    /// A <see cref="VisualElement"/> that displays and manages a completely-customizable List.
    /// </summary>
    public class SuperListSerial : SuperList
    {
        #region Initialization

        /// <summary>
        /// Basic Constructor for binding to a <see cref="SerializedProperty"/> Array.
        /// </summary>
        /// <param name="rootProperty">The Root Property of the object being displayed.</param>
        /// <param name="realProperty">An optional "reaL" property that is an actual array. For more complex binding behavior, make a new constructor.</param>
        /// <param name="overrideTitle">Override the title to be displayed on the header.</param>
        /// <param name="itemFactory">Optional override of the ItemFactory method.<br/>
        /// A function with an <see cref="int"/> parameter returning a <see cref="SuperListItemOld"/>.
        /// </param>
        public SuperListSerial(SerializedProperty rootProperty, FieldInfo fieldInfo, SerializedProperty realProperty = null, string overrideTitle = null) : base("SerializedList")
        {
            BuildDesign(rootProperty, overrideTitle);
            Serialize(realProperty ?? rootProperty, fieldInfo);
            Populate();
            EstablishGetButton();
        }
        /// <summary>
        /// Basic Constructor that does not perform <see cref="Serialize(SerializedProperty, FieldInfo)"/> or <see cref="Populate"/>. Do that manually after setting important data.
        /// </summary>
        protected SuperListSerial(string title) : base(title) { }

        /// <summary>
        /// Builds the visual structure of the list (header and collection container). Also binds the header to the provided Root Property.
        /// </summary>
        /// <param name="rootProperty"></param>
        /// <param name="overrideTitle"></param>
        public void BuildDesign(SerializedProperty rootProperty, string overrideTitle = null)
        {
            AssertProperties(rootProperty);
            header.text = overrideTitle ?? rootProperty.displayName;
            header.Foldout.BindProperty(rootProperty);
        }

        /// <summary>
        /// Basic Binding functionality. Should be overridden by a new signature if necessary to process any data sources passed in in the derived constructor. <br/>
        /// Derivation Guide: Establish necessary Data sources, then call header.Bind, then FinishBind().
        /// </summary>
        /// <param name="listProperty">SerializedProperty representing the array this list will display.</param>
        public virtual void Serialize(SerializedProperty listProperty, FieldInfo fieldInfo)
        {
            if (!property.isArray) throw new InvalidDataException("The Property ultimately focused on by a SuperList needs to be... A LIST");
            property = listProperty;
            this.fieldInfo = fieldInfo;
            AssertProperties(property);
            this.Bind(property.serializedObject);
        }

        protected override void UndoRedoPerformed()
        {
            if (property == null) return;
            property.serializedObject.Update();
            Depopulate();
            Populate();
        }


        #endregion

        #region Data
        /// <summary>
        /// The serialized property (array) that this list represents.
        /// </summary>
        public SerializedProperty property { get; protected set; }
        public FieldInfo fieldInfo { get; protected set; }
        new public ListItem this[int i] => items[i] as ListItem;
        public override SuperList.ListItem ItemFactory() => new ListItem();
        public override int Count => property.arraySize;


        #endregion

        #region Value Management

        public override void ValueFactory(int i, int source = -1)
        {
            ValueFactoryOnProperty(property, i, source);
            property.serializedObject.ApplyModifiedProperties();
        }
        public override void ValueFurnace(int i)
        {
            ValueFurnaceOnProperty(property, i);
            property.serializedObject.ApplyModifiedProperties();
        }
        public override void ValueReorder(int index, int destination)
        {
            ValueReorderOnProperty(property, index, destination);
            property.serializedObject.ApplyModifiedProperties();
        }

        public static void ValueFactoryOnProperty(SerializedProperty property, int i, int source = -1)
        {
            property.InsertArrayElementAtIndex(i);
            if (source == -1) property.GetArrayElementAtIndex(i).SetToSensibleDefault();
            else
            {
                if (i <= source) source++;
                property.GetArrayElementAtIndex(i).CloneFrom(property.GetArrayElementAtIndex(source));
            }
        }
        public static void ValueFurnaceOnProperty(SerializedProperty property, int i)
        {
            int prevCount = property.arraySize;
            bool mayStillExist = property.GetArrayElementAtIndex(i).propertyType == SerializedPropertyType.ObjectReference;
            property.DeleteArrayElementAtIndex(i);

            // Sometimes Unity doesn't propertly delete values. If so, do it again. Because we ball.
            if (mayStillExist && property.arraySize == prevCount)
            {
                SerializedProperty maybeElem = property.GetArrayElementAtIndex(i);
                if (maybeElem != null && mayStillExist && maybeElem.objectReferenceValue == null)
                    property.DeleteArrayElementAtIndex(i);
            }
        }
        public static void ValueReorderOnProperty(SerializedProperty property, int index, int destination)
        {
            property.MoveArrayElement(index, destination);
        }

        #endregion

        #region Get Button

        public Button GetButton { get; protected set; }

        public virtual bool allowGetButton => property.serializedObject.targetObject is Component && (typeof(Component).IsAssignableFrom(Type.GetType(property.arrayElementType)) || typeof(GameObject).IsAssignableFrom(Type.GetType(property.arrayElementType)));

        public virtual void EstablishGetButton()
        {
            GetButton = header.CreateButton(GetButtonFunction, "G", Color.blueViolet);
            header.DeleteButton.BringToFront();
            GetButton.Display(allowGetButton);
        }
        public virtual void GetButtonFunction()
        {
            Selection.Clear();
            Type targetType = Type.GetType(property.arrayElementType);
            if (property.serializedObject.targetObject is not Component C) return;
            if (targetType == typeof(GameObject)) foreach (Transform item in C.transform) Apply(item);
            else foreach (Component item in C.GetComponentsInChildren(targetType)) Apply(item);
            void Apply(UnityEngine.Object value)
            {
                int newID = Selection.NewItemID;
                ValueFactory(newID);
                property.GetArrayElementAtIndex(Count - 1).objectReferenceValue = value;
                AddItem(ItemFactory(), newID);
                items[newID].Build();
                Selection[newID] = true;
            }
        }

        #endregion

        #region Context Menu

        /// <summary>
        /// Establishes context menu entries for the list header. Override to add custom context items.
        /// </summary>
        /// <param name="menu">The GenericMenu instance to populate.</param>
        protected override void EstablishContextMenu(ContextualMenuPopulateEvent evt)
        {
            evt.menu.InsertAction(0, "Clear", ClearContextMenu);
            var list = evt.menu.MenuItems();
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] is not DropdownMenuAction iAction) continue;

                if (iAction.name.StartsWith("Apply to Prefab")) list[i] = new DropdownMenuAction(iAction.name, T => ApplyOrRevertContextMenu(iAction), DropDownMenuStatus);
                if (iAction.name.StartsWith("Revert"))
                {
                    list[i] = new DropdownMenuAction(iAction.name, T => ApplyOrRevertContextMenu(iAction), DropDownMenuStatus);
                    if (iAction.name.StartsWith("Revert (identical value to Prefab")) (list[i] as DropdownMenuAction).Execute();
                }
            }
        }

        /// <summary>
        /// Applies or Reverts Prefab changes before forcing an update.
        /// </summary>
        /// <param name="Def"></param>
        protected virtual void ApplyOrRevertContextMenu(DropdownMenuAction Def)
        {
            Def.Execute();
            property.serializedObject.Update();
            Populate();
            header.UpdateCounter();
            TryForceRefreshPrefabMarkers();
        }

        #endregion

        /// <summary>
        /// Attempt to refresh the prefab markers that may be on this list.
        /// </summary>
        public void TryForceRefreshPrefabMarkers()
        {
#if UNITY_EDITOR
            try
            {
                var target = property?.serializedObject?.targetObject;
                if (target != null) EditorUtility.SetDirty(target);

                try
                {
#if UNITY_EDITOR
                    // Ensure Unity records instance property modifications so prefab override markers update
                    UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(target);
#endif
                }
                catch { }

                // Repaint inspector(s) and hierarchy to prompt Unity to refresh override markers
                EditorApplication.RepaintHierarchyWindow();
                var iwType = Type.GetType("UnityEditor.InspectorWindow, UnityEditor");
                if (iwType != null)
                {
                    var wins = UnityEngine.Resources.FindObjectsOfTypeAll(iwType) as UnityEditor.EditorWindow[];
                }
                // Best-effort call to repaint all editor windows
                UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
            }
            catch { }
#endif
        }

        public static void AssertProperties(params SerializedProperty[] list)
        {
            for (int i = 0; i < list.Length; i++)
                if (list[i] == null)
                    throw new Exception("Assertion Failed");
        }

        #region Delegates
        /// <summary>
        /// Delegate for the <see cref="ItemFactory"/> function. <br/>
        /// No parameters, returns <see cref="ListItem"/>
        /// </summary>
        new public delegate ListItem ItemFactoryDel();
        /// <summary>
        /// Delegate for functions that simply pass in a reference to this <see cref="SuperListSerial"/>
        /// </summary>
        new public delegate void SelfProvider(SuperListDirect list);

        #endregion

        new public class ListItem : SuperList.ListItem
        {
            /// <summary>
            /// The parent <see cref="SuperListSerial"/> that owns this Item.
            /// </summary>
            new public SuperListSerial parent => base.parent as SuperListSerial;
            /// <summary>
            /// The serialized property tied to the item this element represents.
            /// </summary>
            public SerializedProperty property { get; protected set; }
            public SerializedProperty propertyGetter => parent.property.GetArrayElementAtIndex(Index);


            protected override void Builder()
            {
                Serialize();
                BuildContent();
                content.DelayedBuild(PostContent);
            }
            public override void Update() => Serialize(true);

            #region Virtuals

            protected virtual void Serialize(bool reseralize = false)
            {
                property = propertyGetter;
                AssertProperties(property);
                if (reseralize)
                {
                    content.Unbind();
                    (content as PropertyField).BindProperty(property);
                }
            }
            protected virtual VisualElement BuildContent() => content = new PropertyField(property);
            protected virtual void PostContent()
            {
                Label = content.Q<Label>(null, "unity-label");
                ContextMenuTarget ??= Label;

                if (ContextMenuTarget != null)
                {
                    ContextMenuTarget.RegisterCallback<ContextualMenuPopulateEvent>(ContextMenu, TrickleDown.TrickleDown);
                    dragHandle.MoveCallback<ContextClickEvent>(ContextMenuTarget, TrickleDown.TrickleDown);
                }
                else
                    dragHandle.RegisterCallback<ContextualMenuPopulateEvent>(ContextMenu, TrickleDown.TrickleDown);

                (ContextMenuTarget ?? dragHandle)
                .RegisterCallback<ContextualMenuPopulateEvent>(ContextMenu, TrickleDown.TrickleDown);
                content.Bind(property.serializedObject);
            }

            #endregion

            #region Context Menus 

            /// <summary>
            /// An overridable Re-definition function for the Context Menu tied to this item.
            /// <br/> base implementation should be called in any overrides, as it is responsible for replacing Unity's default Duplicate and Delete Context Menu Items with ones that actually work in SuperLists.
            /// </summary>
            /// <param name="evt"></param>
            protected override void ContextMenu(ContextualMenuPopulateEvent evt)
            {
                var list = evt.menu.MenuItems();
                bool duplicateFound = false;
                bool deleteFound = false;
                for (int i = 0; i < list.Count; i++)
                {
                    if (list[i] is not DropdownMenuAction iAction) continue;

                    if (iAction.name.StartsWith("Apply to Prefab")) list[i] = new DropdownMenuAction(iAction.name, T => ApplyOrRevertContextMenu(iAction), DropDownMenuStatus);
                    if (iAction.name.StartsWith("Revert")) list[i] = new DropdownMenuAction(iAction.name, T => ApplyOrRevertContextMenu(iAction), DropDownMenuStatus);

                    if (iAction.name == "Duplicate Array Element")
                    {
                        list[i] = new DropdownMenuAction("Duplicate", DuplicateContextMenu, DropDownMenuStatus);
                        duplicateFound = true;
                    }
                    if (iAction.name == "Delete Array Element")
                    {
                        list[i] = new DropdownMenuAction("Delete", DeleteContextMenu, DropDownMenuStatus);
                        deleteFound = true;
                    }
                }

                if (!duplicateFound)
                    list.Add(new DropdownMenuAction("Duplicate", DuplicateContextMenu, DropDownMenuStatus));
                if (!deleteFound)
                    list.Add(new DropdownMenuAction("Delete", DeleteContextMenu, DropDownMenuStatus));
            }

            /// <summary>
            /// The Action called when the "Apply to Prefab" or "Revert" Context Menu Items are called.
            /// <br/> Takes in a copy of the original so it can be executed before running custom logic.
            /// </summary>
            /// <param name="Def"></param>
            public virtual void ApplyOrRevertContextMenu(DropdownMenuAction Def)
            {
                Def.Execute();
                //Update(null);
            }

            #endregion

            public static void AssertProperties(params SerializedProperty[] list)
            {
                for (int i = 0; i < list.Length; i++)
                    if (list[i] == null)
                        throw new Exception("Assertion Failed");
            }

            #region Delegates

            /// <summary>
            /// Delegate for the <see cref="Builder"/> functionality, should setup functionality and design visual elements. <br/>
            /// Takes in a <see cref="ListItem"/> and returns a <see cref="VisualElement"/>
            /// </summary>
            new public delegate VisualElement ContentFactory(ListItem This);
            /// <summary>
            /// Delegate for functions that simply pass in a reference to this <see cref="ListItem"/>
            /// </summary>
            new public delegate void SelfProvider(ListItem This);

            #endregion

        }

    }

}