using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.Serialization;

namespace SLS.ListUtilities
{
    /// <summary>
    /// Like a Serialized Dictionary, but stores both a name and an integer hash for even faster looking up of the value.
    /// </summary>
    /// <typeparam name="T"></typeparam>
    [Serializable]
    public class HashedListS<T> : DictionaryS<string, T>
    {
        [field: SerializeField, FormerlySerializedAs("serializedHashes")]
        protected virtual List<int> serializedHashes { get; set; } = new();

        public const string serializedHashesName = nameof(serializedHashes);

        public IReadOnlyList<int> Hashes => serializedHashes;


        public T Get(string name, bool DoHash = false)
        {
            if (!DoHash)
            {
                return ContainsKey(name)
                    ? serializedValues[serializedKeys.IndexOf(name)]
                    : default;
            }
            else
            {
                int hash = name.Hash();
                return serializedHashes.Contains(hash)
                    ? serializedValues[serializedHashes.IndexOf(hash)]
                    : default;
            }
        }

        public bool TryGet(string name, out T result, bool DoHash = false)
        {
            result = default;
            if (!DoHash)
            {
                if (ContainsKey(name))
                {
                    result = serializedValues[serializedKeys.IndexOf(name)];
                    return true;
                }
                else return false;
            }
            else
            {
                int hash = name.Hash();
                if (ContainsHash(hash))
                {
                    result = serializedValues[serializedHashes.IndexOf(hash)];
                    return true;
                }
                else return false;
            }
        }

        public override T this[string name]
        {
            get => Get(name);
            set
            {
                if (IsReadOnly) return;
                if (serializedKeys.Contains(name))
                    serializedValues[serializedKeys.IndexOf(name)] = value;
                else
                {
                    serializedKeys.Add(name);
                    // keep hash list in sync
                    serializedHashes.Add(name.Hash());
                    serializedValues.Add(value);
                }
            }
        }

        public T Get(int hash)
        {
            return serializedHashes.Contains(hash)
                    ? serializedValues[serializedHashes.IndexOf(hash)]
                    : default;
        }

        public bool TryGet(int hash, out T result)
        {
            result = default;
            if (ContainsHash(hash))
            {
                result = serializedValues[serializedHashes.IndexOf(hash)];
                return true;
            }
            else return false;
        }

        public T this[int hash]
        {
            get => Get(hash);
            set
            {
                if (IsReadOnly) return;
                if (serializedHashes.Contains(hash))
                    serializedValues[serializedHashes.IndexOf(hash)] = value;
                else
                {
                    serializedKeys.Add("HASHED_ONLY_ITEM");
                    // keep hash list in sync
                    serializedHashes.Add(hash);
                    serializedValues.Add(value);
                }
            }
        }


        public override void Add(string name, T value)
        {
            if (IsReadOnly) return;
            if (serializedKeys.Contains(name)) return;
            serializedKeys.Add(name);
            serializedHashes.Add(name.Hash());
            serializedValues.Add(value);
        }
        protected override void OnAddKeyAndValue()
        {
            serializedHashes.Add(serializedKeys[^1].Hash());
        }
        public void Add(T value)
        {
            if (IsReadOnly) return;
            Guid G = Guid.NewGuid();
            serializedKeys.Add(G.ToString());
            serializedHashes.Add(G.ToString().Hash());
            serializedValues.Add(value);
        }
        public override void Add(KeyValuePair<string, T> item) => Add(item.Key, item.Value);

        public override void Remove(string name)
        {
            if (IsReadOnly || !serializedKeys.Contains(name)) return;
            RemoveAt(IndexOf(name));
        }
        public override void RemoveAt(int i)
        {
            if (IsReadOnly || i < 0 || i >= serializedValues.Count) return;
            serializedKeys.RemoveAt(i);
            serializedHashes.RemoveAt(i);
            serializedValues.RemoveAt(i);
        }
        public override void Clear()
        {
            serializedKeys.Clear();
            serializedHashes.Clear();
            serializedValues.Clear();
        }


        public bool ContainsHash(int i) => serializedHashes.Contains(i);
        public bool Contains(int i) => ContainsHash(i);

        public int IndexOfHash(int i) => serializedHashes.IndexOf(i);
        public int IndexOf(int i) => IndexOfHash(i);

        public Dictionary<string, T> ToNameDictionary() => serializedKeys.Zip(serializedValues, (n, v) => new { n, v }).ToDictionary(x => x.n, x => x.v);
        public Dictionary<string, T> ToKeyDictionary() => ToNativeDictionary();
        public Dictionary<string, int> ToHashDictionary() => serializedKeys.Zip(serializedHashes, (n, k) => new { n, k }).ToDictionary(x => x.n, x => x.k);

        // Access to secondary integer hashes
        public IReadOnlyList<int> Hash => serializedHashes;
        public int HashOf(string name) => !serializedKeys.Contains(name)
            ? name.Hash()
            : serializedHashes[serializedKeys.IndexOf(name)];
        public bool TryGetHash(string name, out int hash)
        {
            hash = default;
            if (!serializedKeys.Contains(name)) return false;
            hash = serializedHashes[serializedKeys.IndexOf(name)];
            return true;
        }
        public void Clone(HashedListS<T> source, DictionaryCloneOp op = DictionaryCloneOp.Transfer)
        {
            if (source == null) return;
            if (Count == 0) op = DictionaryCloneOp.TransferAndAdd;
            if (op is DictionaryCloneOp.ReplaceEntirely) Clear();
            for (int i = 0; i < source; i++)
                if (serializedHashes.Contains(source.serializedHashes[i]) || op is not DictionaryCloneOp.Transfer)
                    this[source.serializedKeys[i]] = source.serializedValues[i];
        }
    }

    /// <summary>
    /// Like a Serialized Dictionary (using <see cref="SerializeReference"/>), but stores both a name and an integer hash for even faster looking up of the value.
    /// </summary>
    /// <typeparam name="T"></typeparam>
    [Serializable]
    public class HashedListSReference<T> : HashedListS<T>
    {
        [field: SerializeField, SerializeReference] protected override List<T> serializedValues { get; set; } = new();
    }

}
