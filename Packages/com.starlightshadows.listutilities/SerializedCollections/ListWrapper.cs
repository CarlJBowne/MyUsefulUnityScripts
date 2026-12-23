using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace SLS.ListUtilities
{
    /// <summary>
    /// A Base class for other custom Serializable Collections. <br/>
    /// Use <see cref="List{T}"/> instead unless creating new types or if you want the SuperList to be used in editor.
    /// </summary>
    /// <typeparam name="T"></typeparam>
    [Serializable]
    public class ListWrapper<T> : IList<T>, IReadOnlyList<T>, ICollection<T>, IReadOnlyCollection<T>, ICollection, IList, IEnumerable, IWrappedList
    {
        [field: SerializeField]
        protected virtual List<T> serializedValues { get; set; } = new();


        public virtual T this[int i]
        {
            get => serializedValues[i];
            set => serializedValues[i] = value;
        }

        public virtual int Count => serializedValues.Count;

        bool ICollection<T>.IsReadOnly => false;

        public virtual void Add(T item) => serializedValues.Add(item);
        public virtual void Add(T item, bool unique)
        {
            if (serializedValues.Contains(item)) return;
            serializedValues.Add(item);
        }
        public virtual void Clear() => serializedValues.Clear();
        public virtual bool Contains(T item) => serializedValues.Contains(item);
        public virtual void CopyTo(T[] array, int arrayIndex) => serializedValues.CopyTo(array, arrayIndex);
        public virtual int IndexOf(T item) => serializedValues.IndexOf(item);
        public virtual void Insert(int index, T item) => serializedValues.Insert(index, item);
        public virtual bool Remove(T item) => serializedValues.Remove(item);
        public virtual void RemoveAt(int index) => serializedValues.RemoveAt(index);



        public IEnumerator<T> GetEnumerator() => serializedValues.GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
        public void CopyTo(Array array, int index) => serializedValues.CopyTo((T[])array, index);
        public int Add(object value) => ((IList)serializedValues).Add(value);
        public bool Contains(object value) => ((IList)serializedValues).Contains(value);
        public int IndexOf(object value) => ((IList)serializedValues).IndexOf(value);
        public void Insert(int index, object value) => ((IList)serializedValues).Insert(index, value);
        public void Remove(object value) => ((IList)serializedValues).Remove(value);

        public bool IsSynchronized { get; }
        public object SyncRoot { get; }

        public bool IsFixedSize => ((IList)serializedValues).IsFixedSize;

        public bool IsReadOnly => ((IList)serializedValues).IsReadOnly;

        object IList.this[int index] { get => ((IList)serializedValues)[index]; set => ((IList)serializedValues)[index] = value; }

        public void TryPopulate<I>(List<I> input)
        {
            if (input.Count == 0 || typeof(I) != typeof(T)) return;
            for (int i = 0; i < input.Count; i++) Add(input[i]);
        }
    }

    public interface IWrappedList
    {
        public int Count { get; }
        public void TryPopulate<I>(List<I> input);
    }
}
