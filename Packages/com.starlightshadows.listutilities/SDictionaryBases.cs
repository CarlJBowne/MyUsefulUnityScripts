using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.Windows;

namespace SLS.ListUtilities
{
    /// <summary>
    /// Like a <see cref="KeyValuePair"/> but with a string Name and a int Hash.
    /// </summary>
    /// <typeparam name="T"></typeparam>
    [Serializable]
    public struct NameHashValueTrio<T>
    {
        public NameHashValueTrio(string name, T value)
        {
            Name = name;
            Hash = name.Hash();
            Value = value;
        }
        public NameHashValueTrio(int hash, T value)
        {
            Name = null;
            Hash = hash;
            Value = value;
        }
        public string Name { get; private set; }
        public int Hash { get; private set; }
        public T Value { get; private set; }
    }

    /// <summary>
    /// The intended operation when cloning a Dictionary
    /// </summary>
    public enum DictionaryCloneOp
    {
        /// <summary>
        /// Simply transfer the Values from one dictionary to another, ignoring Keys not included in the target dictionary.
        /// </summary>
        Transfer,
        /// <summary>
        /// Transfer the Values from one dictionary to another, adding any missing Keys to the target dictionary.
        /// </summary>
        TransferAndAdd,
        /// <summary>
        /// Clears the target dictionary and replaces it entirely with the Keys and Values from the source dictionary.
        /// </summary>
        ReplaceEntirely
    }

    /// <summary>
    /// An interface for Dictionary types that provides a means of Checking/Removing what values have a duplicate KEY.
    /// </summary>
    public interface ILookupTable
    {
        public List<bool> Duplicates();
        public void RemoveDuplicates();
    }
}
