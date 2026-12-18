using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UIElements;
using static UnityEditor.FilePathAttribute;

namespace SLS.GeneralUtilities
{
    /// <summary>
    /// A "Wizard", for lack of a better term, for getting <see cref="UnityEngine.Object"/>s of various types in various contexts.
    /// </summary>
    public class GetterWizard
    {
        /// <summary>
        /// The target type trying to be acquired.
        /// </summary>
        public Type TargetType;
        /// <summary>
        /// Whether this Wizard is meant for <see cref="ScriptableObject"/> context or not.
        /// </summary>
        public bool AssetContext;
        /// <summary>
        /// This Wizard has a Custom Getter assigned, which will be applied to the Context via reflection. <br/>
        /// See <see cref="CustomGetter"/>
        /// </summary>
        public bool HasCustomGetter => !string.IsNullOrEmpty(CustomGetter);
        /// <summary>
        /// This Wizard has a custom Location string assigned. <br/>
        /// See <see cref="LocationString"/>
        /// </summary>
        public bool HasLocationString => !string.IsNullOrEmpty(LocationString);

        /// <summary>
        /// The string idenfier for a custom reflection-based get function to be called on the context.
        /// </summary>
        public string CustomGetter;
        /// <summary>
        /// A string location to attempt to get objects from. 
        /// <br/> For ScriptableObjects, this is first used as a name to search for already loaded assets, then as a path to search in the Resources folder.
        /// <br/> For Components, this is used as a Game Object Heirarchy path.
        /// </summary>
        public string LocationString;
        /// <summary>
        /// Whether this Wizard is being used to obtain all valid items rather than just one.
        /// </summary>
        public bool Multiple;

        /// <summary>
        /// Returns: Whether this Wizard is valid for use in the current context
        /// </summary>
        public bool Valid
        {
            get
            {
                if (!typeof(UnityEngine.Object).IsAssignableFrom(TargetType)) return false;

                if (HasCustomGetter) return true;

                bool playing = Application.isPlaying;

                if (TargetType.IsScriptableObjectType())
                {
                    //if (typeof(GlobalAsset<>).IsAssignableFrom(findType)) return true;

                    if (!playing) return true;
                    if (HasLocationString) return true;
                    return false;
                }
                if (TargetType.IsSceneObjectType() && !AssetContext)
                {
                    if (typeof(Component).IsAssignableFrom(TargetType)) return true;
                    if (TargetType == typeof(GameObject) && (HasLocationString || Multiple)) return true;
                    if (typeof(ScriptableObject).IsAssignableFrom(TargetType) && HasLocationString) return true;
                }

                return false;
            }
        }

        public List<UnityEngine.Object> Get(UnityEngine.Object Context)
        {
            throw new NotImplementedException();
        }

        public List<UnityEngine.Object> Get(UnityEngine.Object Context, Type keyType)
        {
            throw new NotImplementedException();
        }
    }
}
