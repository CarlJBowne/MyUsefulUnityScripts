using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using SLS.EditorUtilities;
using UnityEditor;
using UnityEditorInternal.Profiling.Memory.Experimental;
using UnityEngine;
using UnityEngine.UIElements;

namespace SLS.ListUtilities.Editor
{
    public abstract partial class SuperList : VisualElement
    {
        protected SuperList() { }
        protected SuperList(string title) => BuildDesign(title);

        public void BuildDesign(string title, Header customHeader = null)
        {
            if (header != null) return;
            header = customHeader?.AddTo(this) ?? new Header(this, title).AddTo(this);
            Selection = new(this);
            collectionBackground = new VisualElement().AddTo(this, b =>
            {
                b.name = "superlist-collection";
                b.style
                    .Colors(null, .254902f.Gray(), .1411765f.Gray())
                    .Border(1, top: 0)
                    .Radius(0, bottom: 4)
                    .Flex(FlexDirection.Column)
                    .Display(false);
                b.Display(header.Foldout.value);
            });

            this.RegisterCallback<AttachToPanelEvent>(_ => Undo.undoRedoPerformed += UndoRedoPerformed);
            this.RegisterCallback<DetachFromPanelEvent>(_ => Undo.undoRedoPerformed -= UndoRedoPerformed);
        }

        /// <summary>
        /// The header VisualElement for this list (foldout, counter and add/remove actions).
        /// </summary>
        public Header header { get; protected set; }
        /// <summary>
        /// Visual header for a SuperList instance. Contains foldout, counter and add/remove buttons.
        /// </summary>
        public class Header : VisualElement
        {
            /// <summary>
            /// Creates a header bound to the provided SuperList instance.
            /// </summary>
            /// <param name="Parent">Parent SuperList instance for callbacks and state.</param>
            /// <param name="showAddbutton">Whether to show the add (+) button.</param>
            /// <param name="showDeleteButton">Whether to show the delete (-) button.</param>
            /// <param name="disableCounter">Whether to disable the size counter field.</param>
            public Header(SuperList Parent, string title)
            {
                parent = Parent;

                //Self
                {
                    name = "listof-headerbar";
                    style.flexDirection = FlexDirection.Row;
                    style.alignItems = Align.Center;
                    style.height = 20;
                    style.backgroundColor = .2078432f.Gray();
                    style.borderRightColor = .1411765f.Gray();
                    style.borderLeftColor = .1411765f.Gray();
                    style.borderTopColor = .1411765f.Gray();
                    style.borderBottomColor = .1411765f.Gray();
                    style.borderRightWidth = 1;
                    style.borderLeftWidth = 1;
                    style.borderTopWidth = 1;
                    style.borderBottomWidth = 1;
                    style.paddingLeft = 4;
                    style.borderTopLeftRadius = 6;
                    style.borderTopRightRadius = 6;
                    style.justifyContent = Justify.SpaceBetween;
                }

                Foldout = new Foldout()
                {
                    text = "Placeholder",
                    value = false,
                    style =
                    {
                        flexGrow = 1f
                    }
                }.AddTo(this, F =>
                {
                    Toggle = F.Q<Toggle>();
                    Toggle.style.marginLeft = 0;
                    Label = Toggle.labelElement;

                    F.DelayedBuild(() =>
                    {
                        F.RegisterValueChangedCallback(ev => parent.collectionBackground.Display(ev.newValue));

                        F.RegisterCallback<ContextualMenuPopulateEvent>(Parent.ContextMenu);

                        F.RegisterValueChangedCallback(ButtonClicked);

                        FoldoutArrow = Toggle.Q<VisualElement>(null, Foldout.checkmarkUssClassName); //unity-foldout__checkmark
                        UpdateCounter();
                    });
                });

                Counter = new IntegerField().AddTo(this, c =>
                {
                    c.name = "superlist-counter";
                    c.style
                        .Align(alignSelf: Align.FlexEnd)
                        .FixedSize(width: 36)
                        .Text(null, TextAnchor.MiddleRight)
                        .Colors(.85f.Gray(), Color.clear)
                        .Margins(right: 6)
                        .BorderNull();
                    if (c.QCache(out VisualElement b, className: "unity-base-text-field__input"))
                    {
                        b.style.unityTextAlign = TextAnchor.MiddleRight;
                        b.style.backgroundColor = Color.clear;
                        b.style.borderTopColor = Color.clear;
                        b.style.borderBottomColor = Color.clear;
                        b.style.borderLeftColor = Color.clear;
                        b.style.borderRightColor = Color.clear;
                    }
                    if (!Parent.allowCounterEdit) c.SetEnabled(false);
                    c.RegisterValueChangedCallback(ev => parent.DoSetCount(ev.newValue));
                });
                Add(Counter);

                ButtonRow = new VisualElement().AddTo(this);
                ButtonRow.style.flexDirection = FlexDirection.Row;

                AddButton = CreateButton(Parent.AddButton, "+", Color.lightGreen);
                AddButton.style.Text(20, align: TextAnchor.MiddleCenter).Radius(0, topLeft: 6);
                AddButton.Display(parent.allowAdd);

                DeleteButton = CreateButton(Parent.RemoveButton, "-", Color.darkSalmon);
                DeleteButton.style.Text(14, TextAnchor.LowerCenter).Radius(0, topRight: 6);
                DeleteButton.Display(parent.allowDelete);

                Foldout.text = title;
            }

            /// <summary>
            /// The SuperList instance that owns this header.
            /// </summary>
            new public SuperList parent { get; protected set; }
            /// <summary>
            /// The Visual Foldout Parent used to hook into the Prefab System.
            /// </summary>
            public Foldout Foldout { get; protected set; }
            /// <summary>
            /// The Visual Toggle generated from the Foldout.
            /// </summary>
            public Toggle Toggle { get; protected set; }
            /// <summary>
            /// Visual foldout arrow control generated from the Foldout.
            /// </summary>
            public VisualElement FoldoutArrow { get; protected set; }
            /// <summary>
            /// Display label for the list generated from the Foldout.
            /// </summary>
            public Label Label { get; protected set; }

            public VisualElement ButtonRow { get; protected set; }
            /// <summary>
            /// Add (+) button instance. May be null when the header was constructed without an add control.
            /// </summary>
            public Button AddButton { get; protected set; }
            /// <summary>
            /// Delete (-) button instance. May be null when the header was constructed without a delete control.
            /// </summary>
            public Button DeleteButton { get; protected set; }
            /// <summary>
            /// Integer field used to view and change the list size directly.
            /// </summary>

            public Button CreateButton(Action action, string text, Color mainColor)
            {
                Button result = new Button(action).AddTo(ButtonRow, d =>
                {
                    d.text = text;
                    d.name = "superlist-button";
                    d.style
                        .Align(alignSelf: Align.FlexEnd)
                        .FixedSize(20, 18)
                        .Text(20, align: TextAnchor.MiddleCenter)
                        .Colors(null, Color.clear, Color.clear)
                        .Text(14, TextAnchor.LowerCenter)
                        .Border(0)
                        .Radius(0, topRight: 6)
                        .Margins(0)
                        .Padding(0);
                    new ElementHighlight(d, mainColor, Color.gray3).Hover();
                    new ElementHighlight(d, Color.white, mainColor).Click();
                });
                return result;
            }

            public IntegerField Counter
            { get; protected set; }

            /// <summary>
            /// Update the counter visual and visility of the Foldout Arrow.
            /// </summary>
            /// <param name="expand">When true and there are items, expand the list.</param>
            public void UpdateCounter()
            {
                bool expand = parent.visCount > Counter.value;
                Counter.SetValueWithoutNotify(parent.visCount);
                if (parent.visCount > 0)
                {
                    if (!Foldout.enabledSelf) Foldout.SetEnabled(true);
                    if (FoldoutArrow != null && !FoldoutArrow.visible) FoldoutArrow.visible = true;
                    if (expand) Foldout.value = true;
                }
                else
                {
                    Foldout.value = false;
                    Foldout.SetEnabled(false);
                    if (FoldoutArrow != null) FoldoutArrow.visible = false;
                }
                parent.OnCountChange?.Invoke(Counter.value);
            }

            /// <summary>
            /// Callback for foldout value changes initiated by the user.
            /// </summary>
            /// <param name="ev">Change event for the foldout toggle.</param>
            private void ButtonClicked(ChangeEvent<bool> ev)
            {
                if (ev.newValue == ev.previousValue ||
                                parent == null ||
                                parent.collectionBackground == null ||
                                !FoldoutArrow.visible) return;
                parent.Expanded = ev.newValue;
            }


            public string text
            {
                get => Foldout.text;
                set => Foldout.text = value;
            }
        }

        /// <summary>
        /// Root container that holds the item elements for this list.
        /// </summary>
        public VisualElement collectionBackground { get; protected set; }

        /// <summary>
        /// The visual item holders currently displayed by the list. The index/order matches the serialized array.
        /// </summary>
        protected List<ListItem> items { get; } = new();
        new public ListItem this[int i] => items[i];
        public int IndexOf(ListItem item) => items.IndexOf(item);
        public abstract int Count { get; }
        public int visCount => items.Count;
        public virtual bool Expanded
        { get => header.Foldout.value; set => header.Foldout.value = value; }

        #region Item Management

        public void AddItem(ListItem item = null, int insertIndex = -1)
        {
            item ??= ItemFactory();
            item.parent = this;
            if (insertIndex == -1)
            {
                items.Add(item, true);
                collectionBackground.Add(item, true);
            }
            else
            {
                items.Insert(insertIndex, item);
                collectionBackground.Insert(insertIndex, item);
                for (int i = insertIndex + 1; i < visCount; i++) items[i].Update();
            }
            header.UpdateCounter();
        }
        public void RemoveItem(ListItem item)
        {
            item.parent = null;
            int index = items.IndexOf(item);
            Selection[index] = false;
            items.Remove(item);
            collectionBackground.Remove(item);
            header.UpdateCounter();
            for (int i = index; i < visCount; i++) items[i].Update();
        }
        public void RemoveItem(int i) => RemoveItem(items[i]);


        /// <summary>
        /// (Re)builds the visual representation of the list from the current serialized array state.
        /// This will clear existing visuals and recreate item elements to match property.arraySize.
        /// </summary>
        public virtual SuperList Populate()
        {
            Selection.Clear();

            Depopulate();

            for (int i = 0; i < Count; i++)
            {
                ListItem item = ItemFactory();
                AddItem(item);
                item.Build();
            }
            return this;
        }

        public virtual void Depopulate()
        {
            collectionBackground.Clear();
            items.Clear();
        }

        public virtual void CorrectInCollectionElements() { }

        public abstract ListItem ItemFactory();

        #endregion

        #region Commands

        /// <summary>
        /// Handler invoked when the header add button is pressed. Adds a new array slot and creates an item visual.<br/>
        /// Override this for unique functionality when pressing the + button.
        /// </summary>
        public virtual void DoAdd()
        {
            int newID = Selection.NewItemID;
            ValueFactory(newID, -1);
            AddItem(ItemFactory(), newID);
            items[newID].Build();
            Selection.Select(newID);
        }
        public virtual void DoDuplicate()
        {
            if (Selection.Count <= 1)
            {
                int newID = Selection.FirstSelected + 1;
                ValueFactory(newID, Selection.FirstSelected);
                AddItem(ItemFactory(), newID);
                items[newID].Build();
                Selection.Select(newID);
            }
            else
            {
                List<int> selectedIndices = new();
                for (int i = 0; i < items.Count; i++)
                    if (items[i].Selected) selectedIndices.Add(i);

                List<ListItem> duplicates = new();
                for (int i = selectedIndices.Count - 1; i >= 0; i--)
                {
                    int sourceIndex = selectedIndices[i];
                    int duplicateIndex = sourceIndex + 1;
                    ValueFactory(duplicateIndex, sourceIndex);
                    ListItem duplicate = ItemFactory();
                    AddItem(duplicate, duplicateIndex);
                    duplicate.Build();
                    duplicates.Add(duplicate);
                }

                Selection.Clear();
                foreach (ListItem duplicate in duplicates)
                    Selection[duplicate] = true;
            }
        }
        /// <summary>
        /// Handler invoked when the header remove button is pressed. Removes the selected item (or last) from the array and UI. <br/>
        /// Override this for unique functionality when pressing the - button.
        /// </summary>
        public virtual void DoRemove(int i, bool updateAfter = true)
        {
            ValueFurnace(i);
            RemoveItem(i);
            for (int j = i; j < Count; j++) items[j].Update();
        }
        /// <summary>
        /// Handler invoked when the header's counter is changed manually by the user. Resizes the list.
        /// </summary>
        /// <param name="newValue">The new requested size value.</param>
        public virtual void DoSetCount(int value)
        {
            if (value == Count) return;
            Selection.Clear();
            bool nowBigger = value > Count;
            if (nowBigger)
                for (int i = Count; i < value; i++)
                {
                    ValueFactory(Count);
                    AddItem(ItemFactory());
                    items[Count - 1].Build();
                }
            else
            {
                Selection.Clear();
                for (int i = 0; i < Count; i++) Selection.Select(i, SelectionOp.Control);
                DoRemove(Count - 1);
            }
            header.UpdateCounter();
        }
        public virtual void DoReorder(int index, int destination)
        {
            if (!allowReorder || index < 0 || destination < 0 || index >= visCount || destination > visCount) return;
            bool wasSelected = Selection[index];
            Selection[index] = false;
            if (destination != visCount) Selection[destination] = false;

            ListItem item = items[index];

            if (destination < index)
            {
                ValueReorder(index, destination);
                items.Remove(item);
                collectionBackground.Remove(item);
                collectionBackground.Insert(destination, item);
                items.Insert(destination, item);
            }
            else if (destination == visCount)
            {
                ValueReorder(index, destination - 1);
                items.Remove(item);
                collectionBackground.Remove(item);
                collectionBackground.Insert(visCount, item);
                items.Insert(visCount, item);
            }
            else
            {
                ValueReorder(index, destination - 1);
                ListItem destIndexer = items[destination];
                items.Remove(item);
                collectionBackground.Remove(item);
                collectionBackground.Insert(destIndexer.Index, item);
                items.Insert(destIndexer.Index, item);
            }

            Vector2Int loopTime = new(Math.Min(index, destination), Math.Min(Math.Max(index, destination), visCount - 1));
            for (int i = loopTime.x; i <= loopTime.y; i++)
            {
                items[i].Update();
                items[i].UpdateBackground();
            }


            if (wasSelected) Selection[item] = true;
        }

        public virtual void AddButton() => DoAdd();
        public virtual void RemoveButton()
        {
            if (Selection.Count == 0) Selection.Select(Count - 1);

            if (Selection.Count == 1) DoRemove(Selection.FirstSelected);
            else
            {
                bool firstDeleted = false;
                for (int i = 0; i < Count; i++)
                {
                    if (Selection[i])
                    {
                        DoRemove(i, false);
                        i--;
                        firstDeleted = true;
                    }
                    else if (firstDeleted) items[i].Update();
                }
            }
        }

        #region Reordering by Drag
        internal bool ReorderingModeActive = false;
        private ListItem reorderTarget;
        private bool reorderingBelow;
        private List<ListItem> reorderItems;

        private void BeginReorder(MouseLeaveEvent evt)
        {
            if (!allowReorder) return;
            this.CaptureMouse();

            reorderItems = Selection.Copy();
            ReorderingModeActive = true;
        }

        private void EndReorder(MouseUpEvent evt)
        {
            if (reorderTarget != null) ReorderSelectedItems(reorderTarget.Index + (reorderingBelow ? 1 : 0));
            reorderTarget?.style?.Border(0, color: Color.clear);

            ReorderingModeActive = false;
            reorderItems = null;
            reorderTarget = null;
            reorderingBelow = false;
            this.ReleaseMouse();
        }

        private void ReorderSelectedItems(int targetIndex)
        {
            List<ListItem> selecteds = Selection.Copy();
            int activeDest = targetIndex;

            if (selecteds.Count == 1) DoReorder(selecteds[0].Index, targetIndex);
            else if (targetIndex == 0)
                for (int i = 0; i < selecteds.Count; i++)
                    DoReorder(selecteds[i].Index, i);
            else if (targetIndex == Count)
                for (int i = 0; i < selecteds.Count; i++)
                    DoReorder(selecteds[i].Index, visCount - 1);
            else
            {
                ListItem PreTarget = this[targetIndex];
                DoReorder(selecteds[0].Index, targetIndex);
                for (int i = 1; i < selecteds.Count; i++)
                {
                    DoReorder(selecteds[i].Index, selecteds[i - 1].Index + 1);
                }
            }
        }

        #endregion

        protected virtual void UndoRedoPerformed()
        {
            Depopulate();
            Populate();
        }



        public virtual bool allowReorder => true;
        public virtual bool allowAdd => true;
        public virtual bool allowDelete => true;
        public virtual bool allowCounterEdit => true;
        public virtual bool allowDuplicate => true;

        #endregion

        #region Value Management

        public abstract void ValueFactory(int i, int source = -1);
        public abstract void ValueFurnace(int i);
        public abstract void ValueReorder(int index, int destination);

        #endregion

        #region Context Menu

        /// <summary>
        /// Establishes context menu entries for the list header. Override to add custom context items.
        /// </summary>
        /// <param name="menu">The GenericMenu instance to populate.</param>
        protected virtual void ContextMenu(ContextualMenuPopulateEvent evt)
        {
            evt.menu.InsertAction(0, "Clear", ClearContextMenu);
            var list = evt.menu.MenuItems();
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] is not DropdownMenuAction iAction) continue;
            }
        }

        /// <summary>
        /// Clears the underlying serialized array and removes all visuals from the UI.
        /// </summary>
        protected virtual void ClearContextMenu(DropdownMenuAction C)
        {
            Selection.Clear();
            for (int i = Count - 1; i >= 0; i--) DoRemove(Count - 1);
        }

        public static DropdownMenuAction.Status DropDownMenuStatus(DropdownMenuAction A) => DropdownMenuAction.Status.Normal;
        #endregion

        #region Selection

        public ListSelection Selection { get; private set; }

        public class ListSelection
        {
            public ListSelection(SuperList l) => list = l;
            private SuperList list;
            public int Count { get; private set; } = 0;
            int listCount => list.items.Count;

            public bool this[int i]
            {
                get => list.items[i].Selected;
                set
                {
                    if (list.items[i].Selected == value) return;
                    list.items[i].Selected = value;
                    if (value)
                    {
                        Count++;
                        if (i < LastSelected || LastSelected == -1) LastSelected = i;
                        if (i > FirstSelected) FirstSelected = i;
                    }
                    else
                    {
                        Count--;
                        if (Count == 0)
                        {
                            LastSelected = -1;
                            FirstSelected = -1;
                            return;
                        }
                        for (int j = FirstSelected; j <= LastSelected; j++) if (this[j]) { FirstSelected = j; break; }
                        if (Count == 1)
                        {
                            LastSelected = FirstSelected;
                            return;
                        }
                        for (int j = LastSelected; j >= FirstSelected; j--) if (this[j]) { LastSelected = j; break; }
                    }
                }
            }
            public bool this[ListItem i]
            {
                get => this[i.Index];
                set => this[i.Index] = value;
            }

            public int FirstSelected { get; private set; } = -1;
            public int LastSelected { get; private set; } = -1;

            public int NewItemID => Count > 0 ? LastSelected + 1 : listCount;

            public void Select(int target, SelectionOp type = SelectionOp.ForceSingle)
            {
                if (type is SelectionOp.Normal)
                {
                    if (Count > 1 || (Count == 1 && !this[target]))
                        for (int i = 0; i < listCount; i++)
                            this[i] = i == target;
                    else this[target] = !this[target];
                }
                else if (type is SelectionOp.ForceSingle)
                    for (int i = 0; i < listCount; i++)
                        this[i] = i == target;
                else if (type is SelectionOp.Control) this[target] = !this[target];
                else if (type is SelectionOp.Shift)
                {
                    int first = FirstSelected;
                    int last = LastSelected;
                    if (Count == 0) Clear(true);
                    else
                    {
                        int start = Mathf.Min(first, target);
                        int end = Mathf.Max(last, target);
                        for (int i = 0; i < listCount; i++)
                            this[i] = i >= start && i <= end;
                    }
                }
            }

            public List<ListItem> Copy()
            {
                List<ListItem> res = new();
                for (int i = 0; i < listCount; i++) if (this[i]) res.Add(list[i]);
                return res;
            }

            public void Clear(bool invert = false)
            { for (int i = 0; i < listCount; i++) this[i] = invert; }

            internal void Recalculate()
            {
                Count = 0;
                FirstSelected = -1;
                LastSelected = -1;
                for (int i = 0; i < listCount; i++)
                {
                    if (!this[i]) continue;
                    Count++;
                    if (LastSelected == -1 || i < LastSelected) LastSelected = i;
                    if (i > FirstSelected) FirstSelected = i;
                }
            }
        }
        #endregion

        #region Delegates

        /// <summary>
        /// Delegate for the <see cref="ItemFactory"/> function. <br/>
        /// No parameters, returns <see cref="ListItem"/>
        /// </summary>
        public delegate ListItem ItemFactoryDel();
        /// <summary>
        /// Delegate for a provider for the <see cref="Count"/> property.
        /// </summary>
        public delegate int CountDel();
        /// <summary>
        /// Delegate for the function that should create new values in the underlying data a <see cref="SuperList"/> is representing. <br/>
        /// Takes in the index to insert, and an optional source to duplicate from.
        /// </summary>
        public delegate void ValueFactoryDel(int i, int source = -1);
        /// <summary>
        /// Delegate for the function that should delete values from the underlying data a <see cref="SuperList"/> is representing. <br/>
        /// Takes in the index to remove.
        /// </summary>
        public delegate void ValueFurnaceDel(int i);
        /// <summary>
        /// Delegate for the function that should reorder values within the underlying data a <see cref="SuperList"/> is representing. <br/>
        /// Takes in the index of the item and the destination to move it too.
        /// </summary>
        public delegate void ValueReorderDel(int index, int destination);
        /// <summary>
        /// Delegate for functions that simply pass in a reference to the parent <see cref="SuperList"/>
        /// </summary>
        public delegate void SelfProvider(SuperList list);

        #endregion

        public Action<int> OnCountChange;

    }

}