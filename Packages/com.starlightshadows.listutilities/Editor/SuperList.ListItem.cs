using SLS.EditorUtilities;
using UnityEngine;
using UnityEngine.UIElements;
using static UnityEngine.GraphicsBuffer;

namespace SLS.ListUtilities.Editor
{
    public abstract partial class SuperList
    {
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

                    dragHandle.RegisterCallback<MouseDownEvent>(MouseClick);
                    dragHandle.RegisterCallback<MouseUpEvent>(MouseUnClick);
                    dragHandle.RegisterCallback<MouseEnterEvent>(MouseEnter);
                    dragHandle.RegisterCallback<MouseLeaveEvent>(MouseLeave);
                }
                hierarchy.Add(dragHandle);

                //Register PointerDownEvent that allows trickledown so that tapping anywhere on the Item will select it. :)
                RegisterCallback<MouseDownEvent>((evt) =>
                {
                    if (evt.target is VisualElement target && dragHandle.Contains(target)) return;

                    PerformClick(evt);

                }, TrickleDown.TrickleDown);

                var glyph = new Label("≡") { name = "superlist-item-grab-glyph" };
                {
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
            public int Index => parent != null ? parent.IndexOf(this) : -1;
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
            private bool reorderingSelected;

            public virtual void UpdateBackground() => style.backgroundColor = parent == null ? InvalidColor :
                    reorderingSelected ? ReorderingSelectionColor
                    : Selected ? Invalid ? SelectionInvalidColor : SelectionColor
                    : Invalid ? InvalidColor : Color.clear;

            public static Color SelectionColor => EditorColors.ButtonClickedBack;
            public static Color ReorderingSelectionColor => Color.Lerp(SelectionColor, Color.white, .25f);
            public static Color InvalidColor = new(.44f, .24f, .24f);
            public static Color SelectionInvalidColor = new(.486f, .274f, .428f);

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

            void PerformClick(IMouseEvent evt)
            {
                SelectionOp op =
                    evt.ctrlKey ? SelectionOp.Control
                    : evt.shiftKey ? SelectionOp.Shift
                    : SelectionOp.Normal;
                parent.Selection.Select(Index, op);
            }

            public override string ToString() => $"{(parent != null ? Index : "")} --- {GetType()}";

            #region Reordering Functionality.
            void MouseClick(MouseDownEvent evt)
            {
                if (evt.button != 0) return;
                dragHandle.RegisterCallbackOnce<MouseLeaveEvent>(BeginDrag);
            }
            void MouseUnClick(MouseUpEvent evt)
            {
                if (evt.button != 0) return;
                dragHandle.UnregisterCallback<MouseLeaveEvent>(BeginDrag);
                if (!parent.ReorderingModeActive) { PerformClick(evt); return; }
                dragHandle.ReleaseMouse();
                dragHandle.UnregisterCallback<MouseMoveEvent>(MouseDragPosition);
                parent.EndReorder(evt);
            }
            void MouseEnter(MouseEnterEvent evt)
            {
                if (!parent.ReorderingModeActive) return;
                if (parent.reorderItems.Contains(this))
                {
                    parent.reorderTarget = null;
                    return;
                }
                parent.reorderTarget = this;
                dragHandle.CaptureMouse();
                MouseDragPosition(evt.localMousePosition);
                dragHandle.RegisterCallback<MouseMoveEvent>(MouseDragPosition);
            }
            void MouseLeave(MouseLeaveEvent evt)
            {
                if (!parent.ReorderingModeActive) return;
                if (parent.reorderTarget == this) parent.reorderTarget = null;
                style.Border(0, color: Color.clear);
                dragHandle.UnregisterCallback<MouseMoveEvent>(MouseDragPosition);
            }
            void BeginDrag(MouseLeaveEvent evt)
            {
                if (evt.button != 0) return;
                if (!Selected && parent.Selection.Count == 0) parent.Selection[Index] = true;
                parent.BeginReorder(evt);
            }
            void MouseDragPosition(Vector2 pos)
            {
                if (!parent.ReorderingModeActive) return;
                float centerY = this.layout.height * 0.5f;
                parent.reorderingBelow = pos.y > centerY;
                style.borderTopWidth = pos.y > centerY ? 0 : 2;
                style.borderTopColor = pos.y > centerY ? Color.clear : Color.aquamarine;
                style.borderBottomWidth = pos.y > centerY ? 2 : 0;
                style.borderBottomColor = pos.y > centerY ? Color.aquamarine : Color.clear;
            }
            void MouseDragPosition(MouseMoveEvent evt) => MouseDragPosition(evt.localMousePosition);
            #endregion
        }

    }

}