using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.Serialization;

namespace SLS.ListUtilities
{
    /// <summary>
    /// A Serializable Dictionary
    /// </summary>
    /// <typeparam name="TK"></typeparam>
    /// <typeparam name="TV"></typeparam>
    [Serializable]
    public class DictionaryS<TK, TV> : ILookupTable,
        IDictionary, IDictionary<TK, TV>, IEnumerable<KeyValuePair<TK, TV>>,
        IReadOnlyList<TV>, IReadOnlyCollection<TV>
    {
        [field: SerializeField]
        protected virtual List<TK> serializedKeys { get; set; } = new();
        [field: SerializeField]
        protected virtual List<TV> serializedValues { get; set; } = new();

        public void Clone(DictionaryS<TK, TV> source, DictionaryCloneOp op = DictionaryCloneOp.Transfer)
        {
            if (source == null) return;
            if (Count == 0) op = DictionaryCloneOp.TransferAndAdd;
            if (op is DictionaryCloneOp.ReplaceEntirely) Clear();
            for (int i = 0; i < source; i++)
                if (serializedKeys.Contains(source.serializedKeys[i]) || op is not DictionaryCloneOp.Transfer)
                    this[source.serializedKeys[i]] = source.serializedValues[i];
        }


        public virtual IReadOnlyList<TK> Keys => serializedKeys;
        public virtual IReadOnlyList<TV> Values => serializedValues;
        public virtual IReadOnlyList<KeyValuePair<TK, TV>> KeyValuePairs()
        {
            List<TK> keys = new();
            List<KeyValuePair<TK, TV>> result = new();
            for (int i = 0; i < serializedKeys.Count; i++)
            {
                if (!keys.Contains(serializedKeys[i]))
                {
                    result.Add(new(serializedKeys[i], serializedValues[i]));
                    keys.Add(serializedKeys[i]);
                }
            }
            return result;
        }

        public virtual TV Get(TK key) => serializedKeys.Contains(key) ? serializedValues[serializedKeys.IndexOf(key)] : default;

        public virtual bool TryGet(TK key, out TV result)
        {
            result = default;
            if (!serializedKeys.Contains(key)) return false;
            result = serializedValues[serializedKeys.IndexOf(key)];
            return true;
        }

        public virtual TV this[TK key]
        {
            get => Get(key);
            set
            {
                if (IsReadOnly) return;
                if (serializedKeys.Contains(key))
                    serializedValues[serializedKeys.IndexOf(key)] = value;
                else Add(key, value);
            }
        }

        public virtual int Count => serializedValues.Count;
        public virtual bool IsReadOnly { get; protected set; }

        public virtual void Add(TK key, TV value)
        {
            if (IsReadOnly) return;
            if (serializedKeys.Contains(key)) return;
            serializedKeys.Add(key);
            serializedValues.Add(value);
        }
        public virtual void Add(KeyValuePair<TK, TV> item) => Add(item.Key, item.Value);
        protected virtual void OnAddKeyAndValue() { }

        public virtual void Remove(TK key)
        {
            if (IsReadOnly || !serializedKeys.Contains(key)) return;
            RemoveAt(IndexOf(key));
        }
        public virtual void Remove(TV val)
        {
            if (IsReadOnly || !serializedValues.Contains(val)) return;
            RemoveAt(IndexOf(val));
        }
        public virtual void RemoveAt(int i)
        {
            if (IsReadOnly || i < 0 || i >= serializedValues.Count) return;
            serializedKeys.RemoveAt(i);
            serializedValues.RemoveAt(i);
        }
        public virtual void Clear()
        {
            serializedKeys.Clear();
            serializedValues.Clear();
        }

        public bool ContainsKey(TK i) => serializedKeys.Contains(i);
        public bool ContainsValue(TV i) => serializedValues.Contains(i);
        public bool ContainsPair(KeyValuePair<TK, TV> test) => ContainsKey(test.Key) && this[test.Key].Equals(test.Value);
        public bool Contains(TK i) => ContainsKey(i);
        public bool Contains(TV i) => ContainsValue(i);
        public bool Contains(KeyValuePair<TK, TV> test) => ContainsPair(test);

        public int IndexOfKey(TK i) => serializedKeys.IndexOf(i);
        public int IndexOfValue(TV i) => serializedValues.IndexOf(i);
        public int IndexOf(TK i) => IndexOfKey(i);
        public int IndexOf(TV i) => IndexOfValue(i);

        public Dictionary<TK, TV> ToNativeDictionary() => serializedKeys.Zip(serializedValues, (n, v) => new { n, v }).ToDictionary(x => x.n, x => x.v);

        public virtual List<bool> Duplicates()
        {
            List<TK> firstOccurences = new();
            List<bool> DuplicateValues = Enumerable.Repeat(false, serializedKeys.Count).ToList();
            for (int i = 0; i < serializedKeys.Count; i++)
            {
                if (!firstOccurences.Contains(serializedKeys[i]))
                {
                    firstOccurences.Add(serializedKeys[i]);
                    DuplicateValues[i] = false;
                }
                else
                {
                    DuplicateValues[i] = true;
                }
            }
            return DuplicateValues;
        }
        public virtual void RemoveDuplicates()
        {
            List<TK> firstOccurences = new();
            for (int i = 0; i < serializedKeys.Count; i++)
            {
                if (!firstOccurences.Contains(serializedKeys[i]))
                    firstOccurences.Add(serializedKeys[i]);
                else
                {
                    RemoveAt(i);
                    i--;
                }
            }
        }

        public static implicit operator int(DictionaryS<TK, TV> dict) => dict.Count;

        #region Interface
        ICollection IDictionary.Keys => Keys as ICollection;
        ICollection IDictionary.Values => Values as ICollection;
        ICollection<TK> IDictionary<TK, TV>.Keys => Keys as ICollection<TK>;
        ICollection<TV> IDictionary<TK, TV>.Values => Values as ICollection<TV>;
        int ICollection<KeyValuePair<TK, TV>>.Count => Count;

        public bool IsFixedSize => false;
        public bool IsSynchronized => false;
        public object SyncRoot => this;

        TV IReadOnlyList<TV>.this[int index] => ((IReadOnlyList<TV>)serializedValues)[index];

        object IDictionary.this[object key]
        {
            get => this[(TK)key];
            set => this[(TK)key] = (TV)value;
        }

        void IDictionary.Add(object key, object value) => Add((TK)key, (TV)value);
        bool IDictionary.Contains(object key) => ContainsKey((TK)key);
        IDictionaryEnumerator IDictionary.GetEnumerator() => new DictionaryEnumeratorAdapter(KeyValuePairs());
        void IDictionary.Remove(object key) => Remove((TK)key);
        IEnumerator IEnumerable.GetEnumerator() => ((IEnumerable<KeyValuePair<TK, TV>>)this).GetEnumerator();
        bool IDictionary<TK, TV>.Remove(TK key)
        {
            if (!ContainsKey(key)) return false;
            Remove(key);
            return true;
        }
        bool IDictionary<TK, TV>.TryGetValue(TK key, out TV value) => TryGet(key, out value);
        void ICollection<KeyValuePair<TK, TV>>.CopyTo(KeyValuePair<TK, TV>[] array, int arrayIndex)
        {
            if (array == null) throw new ArgumentNullException(nameof(array));
            if (arrayIndex < 0 || arrayIndex > array.Length) throw new ArgumentOutOfRangeException(nameof(arrayIndex));
            if (array.Length - arrayIndex < Count) throw new ArgumentException("Destination array is not long enough.", nameof(array));
            int i = arrayIndex;
            foreach (var kv in KeyValuePairs())
                array[i++] = kv;
        }
        bool ICollection<KeyValuePair<TK, TV>>.Remove(KeyValuePair<TK, TV> item)
        {
            if (!ContainsPair(item)) return false;
            Remove(item.Key);
            return true;
        }
        IEnumerator<KeyValuePair<TK, TV>> IEnumerable<KeyValuePair<TK, TV>>.GetEnumerator() => KeyValuePairs().GetEnumerator();
        public void CopyTo(Array array, int index)
        {
            if (array == null) throw new ArgumentNullException(nameof(array));
            if (index < 0) throw new ArgumentOutOfRangeException(nameof(index));
            if (array.Rank != 1) throw new ArgumentException("Only single dimensional arrays are supported.", nameof(array));
            if (array.Length - index < Count) throw new ArgumentException("Destination array is not long enough.", nameof(array));

            if (array is DictionaryEntry[] deArray)
            {
                int i = index;
                foreach (var kv in KeyValuePairs())
                {
                    deArray[i++] = new DictionaryEntry(kv.Key, kv.Value);
                }
                return;
            }

            if (array is KeyValuePair<TK, TV>[] kvArray)
            {
                ((ICollection<KeyValuePair<TK, TV>>)this).CopyTo(kvArray, index);
                return;
            }

            if (array is object[] objArray)
            {
                int i = index;
                foreach (var kv in KeyValuePairs())
                    objArray[i++] = kv;
                return;
            }

            throw new ArgumentException("Invalid array type", nameof(array));
        }
        public IEnumerator<TV> GetEnumerator() => ((IEnumerable<TV>)serializedValues).GetEnumerator();

        // Adapter to expose a IDictionaryEnumerator from an IEnumerable<KeyValuePair<,>>
        private class DictionaryEnumeratorAdapter : IDictionaryEnumerator
        {
            private readonly IEnumerator<KeyValuePair<TK, TV>> _enumerator;

            public DictionaryEnumeratorAdapter(IEnumerable<KeyValuePair<TK, TV>> source)
            {
                _enumerator = source.GetEnumerator();
            }

            public DictionaryEntry Entry => new(_enumerator.Current.Key, _enumerator.Current.Value);
            public object Key => _enumerator.Current.Key;
            public object Value => _enumerator.Current.Value;
            public object Current => Entry;
            public bool MoveNext() => _enumerator.MoveNext();
            public void Reset() => _enumerator.Reset();
        }
        #endregion
    }
    /// <summary>
    /// A Serializable Dictionary that uses <see cref="SerializeReference"/> on the Values.
    /// </summary>
    /// <typeparam name="TK"></typeparam>
    /// <typeparam name="TV"></typeparam>
    [Serializable]
    public class DictionarySReference<TK, TV> : DictionaryS<TK, TV>
    {
        [field: SerializeField, SerializeReference] 
        protected override List<TV> serializedValues { get; set; } = new();
    }
}
