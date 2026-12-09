using System;
using UnityEngine.UIElements;
using static SLS.ListUtilities.Editor.SuperList;

namespace SLS.ListUtilities.Editor
{
    public class SuperListDirect : SuperList
    {
        /// <summary>
        /// Constructor for entirely custom editor lists.
        /// </summary>
        /// <param name="title">The desired title to be displayed on the header.</param>
        /// <param name="itemFactory"> The factory to create individual item elements with.<br/>
        /// A function returning a <see cref="SuperList.ListItem"/>.
        /// </param>
        public SuperListDirect(string title, ItemFactoryDel itemFactory) : base(title)
        {
            BuildDesign(title);
            this.itemFactory ??= itemFactory;
            Populate();
        }
        /// <summary>
        /// Constructor for entirely custom editor lists.
        /// </summary>
        /// <param name="title">The desired title to be displayed on the header.</param>
        /// <param name="itemContentFactory">The factory to create an item element's content with.<br/>
        /// A function returning a <see cref="VisualElement"/>.
        /// </param>
        /// <param name="update">The definition of the callback to be called when this item is updated.
        /// </param>
        public SuperListDirect(string title, ListItem.ContentFactory itemContentFactory, ListItem.SelfProvider update) : base(title)
        {
            BuildDesign(title);
            itemFactory = () => new ListItem(itemContentFactory, update);
            Populate();
        }

        /// <summary>
        /// Basic Constructor that does not perform <see cref="Populate"/>. Do that manually after setting important data.
        /// </summary>
        /// <param name="title"></param>
        public SuperListDirect(string title) : base(title) { }

        public override SuperList.ListItem ItemFactory() =>
            itemFactory != null ? itemFactory() : throw new Exception("Neither Item Factory nor ItemContentFactory have been correctly setup.");

        public ItemFactoryDel itemFactory = null;
        public CountDel CountSource;
        public ValueFactoryDel valueFactory;
        public ValueFurnaceDel valueFurnace;
        public ValueReorderDel valueReorder;


        public override int Count => CountSource();


        public override void ValueFactory(int i, int source = -1) => valueFactory?.Invoke(i, source);
        public override void ValueFurnace(int i) => valueFurnace?.Invoke(i);
        public override void ValueReorder(int index, int destination) => valueReorder?.Invoke(index, destination);

        #region Delegates
        /// <summary>
        /// Delegate for the <see cref="ItemFactory"/> function. <br/>
        /// No parameters, returns <see cref="ListItem"/>
        /// </summary>
        new public delegate ListItem ItemFactoryDel();
        /// <summary>
        /// Delegate for functions that simply pass in a reference to this <see cref="SuperListDirect"/>
        /// </summary>
        new public delegate void SelfProvider(SuperListDirect list);

        #endregion


        new public class ListItem : SuperList.ListItem
        {
            public ListItem(ContentFactory ContentFactory, SelfProvider Update) : base()
            {
                contentFactory = ContentFactory;
                update = Update;
            }

            public ContentFactory contentFactory;
            public SelfProvider update;
            protected override void Builder() => content = contentFactory(this);
            public override void Update() => update(this);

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