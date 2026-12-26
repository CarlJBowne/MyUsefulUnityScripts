using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization.Formatters.Binary;
using UnityEngine;
using System.Reflection;
using static Codice.CM.Common.CmCallContext;
using static Codice.Client.Common.EventTracking.TrackFeatureUseEvent.Features.DesktopGUI.Filters;



#if UNITY_EDITOR
using UnityEditor;
#endif

public delegate void Delegate();

public static class Xtensions_C
{
    // Boolean helpers
    public static bool Toggle(this ref bool boolean) => boolean = !boolean;
    public static bool IsTrue(this bool boolean) => boolean == true;
    public static bool IsFalse(this bool boolean) => boolean == false;
    public static bool True(this ref bool boolean) => boolean = true;
    public static bool False(this ref bool boolean) => boolean = false;

    public static int Int(this bool boolean) => boolean ? 1 : 0;
    public static bool Bool(this int integral) => integral > 0;

    public static bool NotNull<T>(this T obj, out T store) where T : class
    {
        store = obj as T;
        return store != null;
    }
    public static bool NotNull<T>(this T obj) where T : class => obj != null;

    /// <summary>
    /// Clones an object at the deepest Binary. <br/>
    /// Requires the type to be <see cref="SerializableAttribute"/>
    /// </summary>
    /// <typeparam name="T"></typeparam>
    /// <param name="input"></param>
    /// <returns></returns>
    public static T DeepClone<T>(this T input)
    {
        using var ms = new MemoryStream();
        var formatter = new BinaryFormatter();
        formatter.Serialize(ms, input);
        ms.Position = 0;
        return (T)formatter.Deserialize(ms);
    }
}

public static class Xtensions_String
{
    // String helpers
    public static string Join(this List<string> list, string buffer = null) => string.Join(buffer, list);
    public static string CamelCaseToDisplay(this string camelCase)
    {
        if (string.IsNullOrEmpty(camelCase))
            return string.Empty;

        var result = new System.Text.StringBuilder();

        if (char.IsLetter(result[0])) result[0] = char.ToUpper(result[0]);
        for (int i = 0; i < result.Length; i++)
            if (char.IsUpper(result[i]))
                result.Insert(i - 1, ' ');

        return result.ToString();
    }
    public static string PascalCaseToDisplay(this string pascalCase)
    {
        if (string.IsNullOrEmpty(pascalCase))
            return string.Empty;

        var result = new System.Text.StringBuilder();

        for (int i = 0; i < result.Length; i++)
            if (char.IsUpper(result[i]))
                result.Insert(i - 1, ' ');

        return result.ToString();
    }
    public static string DisplayToCamelCase(this string display)
    {
        if (string.IsNullOrEmpty(display))
            return string.Empty;

        var result = new System.Text.StringBuilder(display);
        if (char.IsUpper(result[0])) result[0] = char.ToLower(result[0]);

        for (int i = 0; i < result.Length; i++)
        {
            if (result[0] == ' ')
            {
                result.Remove(0, 1);
                i--;
            }
        }
        return result.ToString();
    }
    /// <summary>
    /// Adds the surrounding <>k__BackingField to a property name, to reference the backing field of an auto-property.
    /// </summary>
    /// <param name="propertyName">the input property name. Generally advised to use a "nameof()"</param>
    /// <returns>the identifier of the backing field for use in a FindProperty method.</returns>
    public static string BackingField(this string propertyName) => $"<{propertyName}>k__BackingField";

#if UNITY_EDITOR
    public static SerializedProperty FindBackingField(this SerializedObject obj, string propertyName) => obj.FindProperty($"<{propertyName}>k__BackingField");
    public static SerializedProperty FindBackingFieldRelative(this SerializedProperty property, string propertyName) => property.FindPropertyRelative($"<{propertyName}>k__BackingField");
#endif
}

public static class Xtensions_Collections
{
    public static T Random<T>(this T[] array) => array[UnityEngine.Random.Range(0, array.Length)];
    public static T Random<T>(this List<T> array) => array[UnityEngine.Random.Range(0, array.Count)];
    public static void RemoveAtLast<T>(this List<T> array, int i = 1)
    {
        if (array == null || array.Count == 0) return;
        int index = array.Count - i;
        if (index >= 0 && index < array.Count) array.RemoveAt(index);
    }
    public static void ClearNull<T>(this List<T> list) where T : class
    {
        if (list == null) return;
        for (int i = list.Count - 1; i >= 0; i--)
            if (list[i] == null)
                list.RemoveAt(i);
    }
    public static void Add<T>(this List<T> list, T item, bool unique)
    {
        if (list == null) return;
        if (unique && list.Contains(item)) return;
        list.Add(item);
    }
    public static void Add<T>(this IList<T> list, T item, bool unique)
    {
        if (list == null) return;
        if (unique && list.Contains(item)) return;
        list.Add(item);
    }

}

public static class Xtensions_Color
{
    public static Color Lighter(this Color color, float value, bool clamp = true)
    {
        color.MakeLighter(value, clamp);
        return color;
    }
    public static void MakeLighter(this ref Color color, float value, bool clamp = true)
    {
        color.r += value;
        color.g += value;
        color.b += value;
        if (clamp)
        {
            if (color.r < 0f) color.r = 0f; if (color.r > 1f) color.r = 1f;
            if (color.g < 0f) color.g = 0f; if (color.g > 1f) color.g = 1f;
            if (color.b < 0f) color.b = 0f; if (color.b > 1f) color.b = 1f;
        }
    }

    public static void Set(this ref Color color, float? r = null, float? g = null, float? b = null, float? a = null)
    {
        if (r != null) color.r = r.Value;
        if (g != null) color.g = g.Value;
        if (b != null) color.b = b.Value;
        if (a != null) color.a = a.Value;
    }
    public static Color Changed(this Color color, float? r = null, float? g = null, float? b = null, float? a = null) => new Color(r ?? color.r, g ?? color.g, b ?? color.b, a ?? color.a);

    public static void Shift(this ref Color color, float? r = null, float? g = null, float? b = null, float? a = null, bool clamp = true)
    {
        if (r != null)
        {
            color.r += r.Value;
            if (clamp && color.r < 0f) color.r = 0f;
            if (clamp && color.r > 1f) color.r = 1f;
        }
        if (g != null)
        {
            color.g += g.Value;
            if (clamp && color.g < 0f) color.g = 0f;
            if (clamp && color.g > 1f) color.g = 1f;
        }
        if (b != null)
        {
            color.b += b.Value;
            if (clamp && color.b < 0f) color.b = 0f;
            if (clamp && color.b > 1f) color.b = 1f;
        }
        if (a != null)
        {
            color.a += a.Value;
            if (clamp && color.a < 0f) color.a = 0f;
            if (clamp && color.a > 1f) color.a = 1f;
        }
    }

    public static Color Shifted(this Color color, float? r = null, float? g = null, float? b = null, float? a = null, bool clamp = true)
    {
        color.Shift(r, g, b, a, clamp);
        return color;
    }
}

public static class Xtensions_Types
{
    public static bool Inherits(this Type derived, Type upper)
    {
        if (upper is null)
            return false;

        if (!upper.IsGenericType || !upper.IsGenericTypeDefinition)
            return upper.IsAssignableFrom(derived);

        if (upper.IsInterface)
            foreach (Type @interface in derived.GetInterfaces())
                if (@interface.IsGenericType && @interface.GetGenericTypeDefinition() == upper)
                    return true;

        if (derived.IsGenericType && derived.GetGenericTypeDefinition() == upper)
            return true;

        return derived.BaseType != null && Inherits(derived.BaseType, upper);
    }

    public static bool IsInteritedBy(this Type upper, Type derived)
    {
        if (upper is null)
            return false;

        if (!upper.IsGenericType || !upper.IsGenericTypeDefinition)
            return upper.IsAssignableFrom(derived);

        if (upper.IsInterface)
            foreach (Type @interface in derived.GetInterfaces())
                if (@interface.IsGenericType && @interface.GetGenericTypeDefinition() == upper)
                    return true;

        if (derived.IsGenericType && derived.GetGenericTypeDefinition() == upper)
            return true;

        return derived.BaseType != null && Inherits(derived.BaseType, upper);
    }

    public static bool IsSubclassOfRawGeneric(this Type toCheck, Type generic)
    {
        while (toCheck != null && toCheck != typeof(object))
        {
            var cur = toCheck.IsGenericType ? toCheck.GetGenericTypeDefinition() : toCheck;
            if (generic == cur)
            {
                return true;
            }
            toCheck = toCheck.BaseType;
        }
        return false;
    }

    public static List<Type> GetAllInheritors(this Type Top,
        bool excludeAbstracts = true, bool excludeGenerics = true, bool excludeSelf = true)
    {
        return AppDomain.CurrentDomain.GetAssemblies()
                    .SelectMany(assembly => assembly.GetTypes())
                    .Where(i => i.Inherits(Top)
                    && (!i.IsAbstract || !excludeAbstracts)
                    && (!i.IsGenericType || !excludeGenerics)
                    && (i != Top || !excludeSelf)
                    ).ToList();
    }

    public static Type FindGenericAncestor(this Type type)
    {
        do
        {
            if (type.IsGenericType) return type;
            type = type.BaseType;
        } while (type != typeof(object));
        return null;
    }
    /// <summary>
    /// Walks up the inheritance hierarchy (and interfaces) of a type to find a matching 
    /// open generic target type, returning its concrete generic type arguments.
    /// </summary>
    public static Type[] GetGenericArguments(this Type type, Type targetGenericDefinition)
    {
        if (type == null)
            throw new ArgumentNullException(nameof(type));
        if (targetGenericDefinition == null)
            throw new ArgumentNullException(nameof(targetGenericDefinition));
        if (!targetGenericDefinition.IsGenericTypeDefinition)
            throw new ArgumentException("Target type must be an open generic type definition (e.g., typeof(Dictionary<,>)).", nameof(targetGenericDefinition));

        if (targetGenericDefinition.IsInterface)
        {
            if (type.IsGenericType && type.GetGenericTypeDefinition() == targetGenericDefinition) return type.GetGenericArguments();
            Type matchingInterface = type.GetInterfaces()
                .FirstOrDefault(i => i.IsGenericType && i.GetGenericTypeDefinition() == targetGenericDefinition);
            return matchingInterface?.GetGenericArguments() ?? default;
        }

        do
        {
            if (type.IsGenericType && type.GetGenericTypeDefinition() == targetGenericDefinition) return type.GetGenericArguments();
            type = type.BaseType;
        }
        while (type != typeof(object));

        return default;
    }
    /// <summary>
    /// Walks up the inheritance hierarchy (and interfaces) of a type to find a matching 
    /// open generic target type, returning its concrete generic type arguments.
    /// </summary>
    public static Type[] GetGenericArguments<T>(this Type type)
    {
        Type targetGenericDefinition = typeof(T).GetGenericTypeDefinition();
        if (type == null)
            throw new ArgumentNullException(nameof(type));
        if (targetGenericDefinition == null)
            throw new ArgumentNullException(nameof(targetGenericDefinition));
        if (!targetGenericDefinition.IsGenericTypeDefinition)
            throw new ArgumentException("Target type must be an open generic type definition (e.g., typeof(Dictionary<,>)).", nameof(targetGenericDefinition));

        if (targetGenericDefinition.IsInterface)
        {
            if (type.IsGenericType && type.GetGenericTypeDefinition() == targetGenericDefinition) return type.GetGenericArguments();
            Type matchingInterface = type.GetInterfaces()
                .FirstOrDefault(i => i.IsGenericType && i.GetGenericTypeDefinition() == targetGenericDefinition);
            return matchingInterface?.GetGenericArguments() ?? default;
        }

        do
        {
            if (type.IsGenericType && type.GetGenericTypeDefinition() == targetGenericDefinition) return type.GetGenericArguments();
            type = type.BaseType;
        }
        while (type != typeof(object));

        return default;
    }
    public static Type GetGenericArgument(this Type type, Type targetGenericDefinition, int specify = 0)
    {
        if (type == null)
            throw new ArgumentNullException(nameof(type));
        if (targetGenericDefinition == null)
            throw new ArgumentNullException(nameof(targetGenericDefinition));
        if (!targetGenericDefinition.IsGenericTypeDefinition)
            throw new ArgumentException("Target type must be an open generic type definition (e.g., typeof(Dictionary<,>)).", nameof(targetGenericDefinition));

        if (targetGenericDefinition.IsInterface)
        {
            if (type.IsGenericType && type.GetGenericTypeDefinition() == targetGenericDefinition) return type.GetGenericArguments()[specify];
            Type matchingInterface = type.GetInterfaces()
                .FirstOrDefault(i => i.IsGenericType && i.GetGenericTypeDefinition() == targetGenericDefinition);
            return matchingInterface?.GetGenericArguments()[specify] ?? default;
        }

        do
        {
            if (type.IsGenericType && type.GetGenericTypeDefinition() == targetGenericDefinition) return type.GetGenericArguments()[specify];
            type = type.BaseType;
        }
        while (type != typeof(object));

        return default;
    }
    /// <summary>
    /// Walks up the inheritance hierarchy (and interfaces) of a type to find a matching 
    /// open generic target type, returning its concrete generic type arguments.
    /// </summary>
    public static Type GetGenericArgument<T>(this Type type, int specify = 0)
    {
        Type targetGenericDefinition = typeof(T).GetGenericTypeDefinition();
        if (type == null)
            throw new ArgumentNullException(nameof(type));
        if (targetGenericDefinition == null)
            throw new ArgumentNullException(nameof(targetGenericDefinition));
        if (!targetGenericDefinition.IsGenericTypeDefinition)
            throw new ArgumentException("Target type must be an open generic type definition (e.g., typeof(Dictionary<,>)).", nameof(targetGenericDefinition));

        if (targetGenericDefinition.IsInterface)
        {
            if (type.IsGenericType && type.GetGenericTypeDefinition() == targetGenericDefinition) return type.GetGenericArguments()[specify];
            Type matchingInterface = type.GetInterfaces()
                .FirstOrDefault(i => i.IsGenericType && i.GetGenericTypeDefinition() == targetGenericDefinition);
            return matchingInterface?.GetGenericArguments()[specify] ?? default;
        }

        do
        {
            if (type.IsGenericType && type.GetGenericTypeDefinition() == targetGenericDefinition) return type.GetGenericArguments()[specify];
            type = type.BaseType;
        }
        while (type != typeof(object));

        return default;
    }

    public static bool IsAssignableTo(this Type t, Type upper) => upper.IsAssignableFrom(t);
    public static bool IsAssignableTo<T>(this Type t) => typeof(T).IsAssignableFrom(t);
    public static bool IsAssignableTo(this Type t, Type upper, bool disregardGenerics) => upper.IsAssignableFrom(t);

    /// <summary>
    /// Determines whether <paramref name="target"/> inherits from or implements <paramref name="TTarget"/>,
    /// supporting interfaces and closed generics. (Use type object version for unbound generic support.)
    /// </summary>
    public static bool Is<TTarget>(this Type target)
    {
        Type other = typeof(TTarget);
        if (target == null || other == null) return false;

        // 1. Direct match or standard assignability (handles all closed generics, classes, and interfaces)
        if (target == other || other.IsAssignableFrom(target)) return true;

        return false;
    }

    /// <summary>
    /// Determines whether <paramref name="target"/> inherits from or implements <paramref name="other"/>,
    /// supporting interfaces, closed generics, fully unbound generics, and partially bound generics.
    /// </summary>
    public static bool Is(this Type target, Type other)
    {
        if (target == null || other == null) return false;

        // 1. Direct match or standard assignability (handles all closed generics, classes, and interfaces)
        if (target == other || other.IsAssignableFrom(target)) return true;

        // 2. Optimization: If 'other' has no open generic parameters (it is fully closed or non-generic)
        // and IsAssignableFrom already returned false, no amount of lineage traversal can make it match.
        if (!other.ContainsGenericParameters) return false;

        // 3. 'other' is an open or partially bound generic type (e.g., List<> or Dictionary<string, T>)
        Type otherGenericDef = other.GetGenericTypeDefinition();
        Type[] otherArgs = other.GetGenericArguments();

        if (other.IsInterface)
        {
            // Avoid LINQ allocations for hot-path performance
            Type[] interfaces = target.GetInterfaces();
            for (int i = 0; i < interfaces.Length; i++)
                if (MatchesGenericTemplate(interfaces[i], otherGenericDef, otherArgs)) 
                    return true;
            return false;
        }

        // Walk up the class inheritance chain
        Type current = target;
        while (current != null && current != typeof(object))
        {
            if (MatchesGenericTemplate(current, otherGenericDef, otherArgs)) return true;
            current = current.BaseType;
        }

        return false;
    }

    private static bool MatchesGenericTemplate(Type candidate, Type otherGenericDef, Type[] otherArgs)
    {
        if (!candidate.IsGenericType || candidate.GetGenericTypeDefinition() != otherGenericDef) return false;

        // Fast-path: If 'other' was completely unbound (e.g., typeof(Dictionary<,>)), all arguments are
        // generic parameters, so matching the definition is sufficient.
        Type[] candidateArgs = candidate.GetGenericArguments();
        for (int i = 0; i < otherArgs.Length; i++)
        {
            Type expectedArg = otherArgs[i];

            // If 'other' specified a concrete type at this position (partially bound), verify it matches
            if (!expectedArg.IsGenericParameter)
            {
                Type actualArg = candidateArgs[i];

                // If the candidate still has an unresolved generic parameter here, it cannot satisfy a concrete type
                if (actualArg.IsGenericParameter || !actualArg.Is(expectedArg)) return false;
            }
        }

        return true;
    }

    public static bool IsUnityObjectType(this Type t) => typeof(UnityEngine.Object).IsAssignableFrom(t);
    public static bool IsComponentType(this Type t) => typeof(Component).IsAssignableFrom(t);
    public static bool IsScriptableObjectType(this Type t) => typeof(ScriptableObject).IsAssignableFrom(t);
    public static bool IsSceneObjectType(this Type t) => typeof(Component).IsAssignableFrom(t) || t == typeof(GameObject);
    public static bool IsGameObject(this Type t) => t == typeof(GameObject);

    public static PropertyInfo GetFrontingProperty(this FieldInfo f)
    {
        return f.Name.EndsWith(">k__BackingField")
            ? f.DeclaringType.GetProperty(f.Name.Replace(">k_BackingField", "").Replace("<", ""))
            : null;
    }
    public static bool TryGetFrontingProperty(this FieldInfo f, out PropertyInfo p)
    {
        p = f.GetFrontingProperty();
        return p != null;
    }
    public static T GetCustomAttributeInFrontOrBack<T>(this FieldInfo f) where T : Attribute
        => f.TryGetFrontingProperty(out PropertyInfo p)
            ? p.GetCustomAttribute<T>() ?? f.GetCustomAttribute<T>() ?? null
            : f.GetCustomAttribute<T>() ?? null;

}