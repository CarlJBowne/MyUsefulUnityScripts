using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using System.Reflection;
using System.Collections.Generic;
using SLS.ObjectUtilities;



#if UNITY_EDITOR
using UnityEditor.UIElements;
#endif

[System.Serializable, ClassIcon("Packages/com.starlightshadows.objectutilities/Editor/Icons/PolymorphRootIcon.png")]
public abstract partial class Polymorph
{


    public static List<Type> GetSubtypes(Type baseType) => baseType.GetAllInheritors(true, false, !baseType.IsAbstract);

#if UNITY_EDITOR
    public virtual void OverrideBody(VisualElement container, SerializedProperty property)
    {
        // PropertyField supplies the serialized child fields; overrides may customize the generated body.
    }
#endif

    public class ShowHeaderAttribute : PropertyAttribute
    {

    }
}
