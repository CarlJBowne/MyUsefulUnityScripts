using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine.UIElements;

namespace SLS.ListUtilities.Editor
{
	[CustomPropertyDrawer(typeof(ListWrapper<>), true)]
	public class BaseListDrawer : PropertyDrawer
	{
		public override VisualElement CreatePropertyGUI(SerializedProperty property)
		{
			Type objectType = fieldInfo.FieldType.GetGenericArguments(typeof(ListWrapper<>))[0];

			SuperListSerial list = new(property, fieldInfo, property.FindBackingFieldRelative("serializedValues"));

			return list;
		}
	}
}
