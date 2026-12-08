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
    public abstract class SuperList : VisualElement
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
            Undo.undoRedoPerformed += UndoRedoPerformed;
            this.RegisterCallbackOnce<DetachFromPanelEvent>(_ => Undo.undoRedoPerformed -= UndoRedoPerformed);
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

                        F.RegisterCallback<ContextualMenuPopulateEvent>(Parent.EstablishContextMenu);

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
                    c.RegisterValueChangedCallback(ev => parent.SetCountCommand(ev.newValue));
                });
                Add(Counter);

                ButtonRow = new VisualElement().AddTo(this);
                ButtonRow.style.flexDirection = FlexDirection.Row;

                AddButton = CreateButton(Parent.AddCommand, "+", Color.lightGreen);
                AddButton.style.Text(20, align: TextAnchor.MiddleCenter).Radius(0, topLeft: 6);
                AddButton.Display(parent.allowAdd);

                DeleteButton = CreateButton(Parent.RemoveCommand, "-", Color.darkSalmon);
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

        public void AddItem(ListItem item, int insertIndex = -1)
        {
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
        public virtual void AddCommand()
        {
            int newID = Selection.NewItemID;
            ValueFactory(newID, -1);
            AddItem(ItemFactory(), newID);
            items[newID].Build();
            Selection.Select(newID);
        }
        public virtual void DuplicateCommand()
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
                int preCount = Count;
                int preFirst = Selection.FirstSelected;
                for (int i = 0; i < Count - 1; i--)
                    if (Selection[i])
                    {
                        ValueFactory(Count - 1, i);
                        AddItem(ItemFactory(), visCount - 1);
                        items[i].Selected = false;
                        items[Count - 1].Build();
                    }
                    else if (i >= preCount) Selection[i] = true;
            }
        }
        /// <summary>
        /// Handler invoked when the header remove button is pressed. Removes the selected item (or last) from the array and UI. <br/>
        /// Override this for unique functionality when pressing the - button.
        /// </summary>
        public virtual void RemoveCommand()
        {
            if (Count == 0) return;

            if (Selection.Count < 1)
            {
                ValueFurnace(Count - 1);
                RemoveItem(visCount - 1);
            }
            else if (Selection.Count == 1)
            {
                int preFirst = Selection.FirstSelected;
                ValueFurnace(Selection.FirstSelected);
                RemoveItem(Selection.FirstSelected);
                for (int i = preFirst; i < visCount; i++) items[i].Update();
            }
            else
            {
                bool firstDeleted = false;
                for (int i = 0; i < Count; i++)
                {
                    if (Selection[i])
                    {
                        ValueFurnace(i);
                        RemoveItem(i);
                        i--;
                        firstDeleted = true;
                    }
                    else if (firstDeleted) items[i].Update();
                }
            }
        }
        /// <summary>
        /// Handler invoked when the header's counter is changed manually by the user. Resizes the list.
        /// </summary>
        /// <param name="newValue">The new requested size value.</param>
        public virtual void SetCountCommand(int value)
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
                RemoveCommand();
            }
            header.UpdateCounter();
        }
        public virtual void ReorderCommand(int index, int destination)
        {
            if (!allowReorder || index < 0 || destination < 0 || index >= visCount || destination >= visCount) return;
            Selection[destination] = false;
            Selection[index] = false;
            ValueReorder(index, destination);
            ListItem storedItem = items[index];
            items.Remove(storedItem);
            collectionBackground.Remove(storedItem);
            items.Insert(destination, storedItem);
            collectionBackground.Insert(destination, storedItem);
            for (int i = Mathf.Min(index, destination); i < visCount; i++) items[i].Update();
            Selection[storedItem] = true;
        }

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
        protected virtual void EstablishContextMenu(ContextualMenuPopulateEvent evt)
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
            for (int i = Count - 1; i >= 0; i--) RemoveCommand();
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

            public int NewItemID => Count > 0 ? LastSelected : listCount;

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
        }
        #endregion

        internal bool ReorderingModeActive = false;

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


        public abstract class ListItem : VisualElement
        {
            /// <summary>
            /// The parent <see cref="SuperList"/> that owns this Item.
            /// </summary>
            new public SuperList parent { get; internal set; }
            protected ListItem()
            {
                name = "superlist-item";
                style.Flex(FlexDirection.Row, 1).Align(Align.Center, Justify.FlexStart).Border(vertical: .5f).Colors(null, Color.clear, new(0, 0, 0, .1f)).Radius(4).MinMaxSize(minHeight: 18);

                dragHandle = new VisualElement();
                {
                    dragHandle.name = "superlist-item-grab-symbol";

                    dragHandle.style
                        .FixedSize(width: 18)
                        .Align(null, null, Align.Stretch)
                        .Flex(shrink: 0)
                        .Margins(left: 2, right: 2)
                        .Colors(null, Color.clear, Color.clear)
                        .Border(0)
                        .Padding(0);

                    dragHandle.style.justifyContent = Justify.Center;
                    dragHandle.style.alignItems = Align.Center;

                    dragHandle.style.position = Position.Relative;

                    dragHandle.focusable = true;

                    // Inner glyph label (purely visual)
                    var glyph = new Label("≡") { name = "superlist-item-grab-glyph" };
                    glyph.style
                        .Text(null, TextAnchor.MiddleCenter)
                        .Align(null, null, Align.Center)
                        .FixedSize(width: 16)
                        .Flex(grow: 0)
                        .Margins(vertical: 0)
                        .Colors(Color.gray5);

                    dragHandle.Add(glyph);

                    glyph.RegisterCallback<WheelEvent>((evt) =>
                    {
                        if (evt.delta.y == 0) return;
                        parent.ReorderCommand(Index, Index + evt.delta.y.Sign());
                        evt.StopPropagation();
                    });

                }
                hierarchy.Add(dragHandle);

                //Register PointerDownEvent that allows trickledown so that tapping anywhere on the Item will select it. :)
                RegisterCallback<PointerDownEvent>((evt) =>
                {
                    SelectionOp op =
                    evt.ctrlKey ? SelectionOp.Control
                    : evt.shiftKey ? SelectionOp.Shift
                    : SelectionOp.Normal;
                    parent.Selection.Select(Index, op);
                }, TrickleDown.TrickleDown);


            }

            /// <summary>
            /// The "hamburger" icon at the left-most part of the item.
            /// </summary>
            public VisualElement dragHandle { get; protected set; }
            /// <summary>
            /// The <see cref="VisualElement"/> created to hold the visual information displayed by this item.
            /// <br/> Created and assigned by <see cref="Content()"/>
            /// </summary>
            public VisualElement content { get; protected set; }

            public sealed override VisualElement contentContainer => content;
            /// <summary>
            /// The <see cref="UnityEngine.UIElements.Label"/> that displays the name of the item, should one exist.
            /// <br/> (Should also be assigned in <see cref="Content"/> or <see cref="PostContent"/> if a proper one exists.)
            /// </summary>
            public Label Label { get; set; }
            /// <summary>
            /// This is the <see cref="VisualElement"/> that the Context Menu for this item should appear when right-clicking.
            /// <br/> Should be set in <see cref="Content"/> or <see cref="PostContent"/>
            /// <br/> If nothing is designated as the target, the DragHandle will be used instead.
            /// </summary>
            public VisualElement ContextMenuTarget { get; set; }
            /// <summary>
            /// The Index of this Item within its owning List
            /// </summary>
            public int Index => parent.IndexOf(this);
            public VisualElement collectionBackground => base.parent;

            public void Build()
            {
                Builder();
                this.hierarchy.Add(content);
                content.style.flexGrow = 1f;
                content.style.minHeight = 14;
                content.DelayedBuild(() =>
                {
                    Label = content.Q<Label>(null, "unity-label");
                    ContextMenuTarget ??= Label;

                    (ContextMenuTarget ?? dragHandle)
                    .RegisterCallback<ContextualMenuPopulateEvent>(ContextMenu, TrickleDown.TrickleDown);

                });
            }

            protected abstract void Builder();

            public abstract void Update();

            #region VisualModifiers

            /// <summary>
            /// Sets the visual state for if this object is selected, highlighting it blue.
            /// </summary>
            public virtual bool Selected
            {
                get => selected;
                set
                {
                    selected = value;
                    UpdateBackground();
                }
            }
            protected bool selected;
            /// <summary>
            /// Sets the visual state for if this object is invalid, highlighting it red.
            /// </summary>
            public virtual bool Invalid
            {
                get => invalid;
                set
                {
                    invalid = value;
                    UpdateBackground();
                }
            }
            protected bool invalid;
            /// <summary>
            /// An overridable function defining how the background of this item is colored based on different states.
            /// </summary>
            public virtual void UpdateBackground() => style.backgroundColor = parent == null ? InvalidColor :
                    Selected ? Invalid ? SelectionInvalidColor : SelectionColor
                    : Invalid ? InvalidColor : Color.clear;

            public static Color SelectionColor => EditorColors.ButtonClickedBack;
            public static Color InvalidColor = new(.44f, .24f, .24f);
            public static Color SelectionInvalidColor = new(.486f, .274f, .428f);

            internal void SetReorderTarget(bool value)
            {
                this.style.borderTopWidth = value ? 2f : 0;
                this.style.borderTopColor = value ? Color.aquamarine : Color.clear;
            }

            #endregion

            #region Context Menus 

            /// <summary>
            /// An overridable Re-definition function for the Context Menu tied to this item.
            /// <br/> base implementation should be called in any overrides, as it is responsible for replacing Unity's default Duplicate and Delete Context Menu Items with ones that actually work in SuperLists.
            /// </summary>
            /// <param name="evt"></param>
            protected virtual void ContextMenu(ContextualMenuPopulateEvent evt)
            {
                var list = evt.menu.MenuItems();
                bool duplicateFound = false;
                bool deleteFound = false;
                for (int i = 0; i < list.Count; i++)
                {
                    if (list[i] is not DropdownMenuAction iAction) continue;

                    if (iAction.name == "Duplicate Array Element")
                    {
                        if (parent.allowDuplicate)
                        {
                            list[i] = new DropdownMenuAction("Duplicate", DuplicateContextMenu, DropDownMenuStatus);
                            duplicateFound = true;
                        }
                        else evt.menu.RemoveItemAt(i);
                    }
                    if (iAction.name == "Delete Array Element")
                    {
                        list[i] = new DropdownMenuAction("Delete", DeleteContextMenu, DropDownMenuStatus);
                        deleteFound = true;
                    }
                }

                if (!duplicateFound && parent.allowDuplicate)
                    list.Add(new DropdownMenuAction("Duplicate", DuplicateContextMenu, DropDownMenuStatus));
                if (!deleteFound)
                    list.Add(new DropdownMenuAction("Delete", DeleteContextMenu, DropDownMenuStatus));
            }

            /// <summary>
            /// The Action called when the "Duplicate" Context Menu Item is called.
            /// </summary>
            /// <param name="C"></param>
            public virtual void DuplicateContextMenu(DropdownMenuAction C)
            {
                if (parent.Selection.Count == 0) parent.Selection.Select(Index);
                parent.DuplicateCommand();
            }
            /// <summary>
            /// The Action called when the "Delete" Context Menu Item is called.
            /// </summary>
            /// <param name="C"></param>
            public virtual void DeleteContextMenu(DropdownMenuAction C)
            {
                if (parent == null) return;
                if (parent.Selection.Count == 0) parent.Selection.Select(Index);
                parent.RemoveCommand();
            }

            public static DropdownMenuAction.Status DropDownMenuStatus(DropdownMenuAction A) => DropdownMenuAction.Status.Normal;

            #endregion

            #region Delegates

            /// <summary>
            /// Delegate for the <see cref="Builder"/> functionality, should setup functionality and design visual elements. <br/>
            /// Takes in a <see cref="ListItem"/> and returns a <see cref="VisualElement"/>
            /// </summary>
            public delegate VisualElement ContentFactory(ListItem This);
            /// <summary>
            /// Delegate for functions that simply pass in a reference to this <see cref="ListItem"/>
            /// </summary>
            public delegate void SelfProvider(ListItem This);

            #endregion

        }

    }

}