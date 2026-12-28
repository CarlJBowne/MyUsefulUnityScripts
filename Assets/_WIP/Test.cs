using System;
using System.Collections.Generic;
using UnityEngine;
using SLS.ListUtilities;
using SLS.ObjectUtilities;

#if UNITY_EDITOR
#endif

public class Test : MonoBehaviour, ITestable
{
    [HeaderComponent]
    public GameObject gameObjectDirect;
    [HeaderComponent, InlineComponent]
    public Collider Collider;
    [HeaderComponent]
    public Prefab gameObjPrefab = new();
    [HeaderComponent, InlineComponent]
    public Interface<ITestable> interfaceRef;
    [HeaderComponent, GetButton]
    public List<Component> componentList;
    [HeaderComponent]
    public HashedListS<Component> componentDicitonary;
    [HeaderComponent]
    public List<Interface<ITestable>> interfaceList;
    [HeaderComponent]
    public Polymorph.Single<PolymorphTest> polySingle;
    [HeaderComponent]
    public Polymorph.ListOf<PolymorphTest> polyList;

    public void SOUP()
    {
        Debug.Log("AAA");
    }
}


[System.Serializable]
public class Yeett
{
    public int test1;
    public bool test2;
    public Yeet2 test3;
    [System.Serializable]
    public class Yeet2
    {
        public int AAA;
    }
}


[System.Serializable]
public abstract class PolymorphTest : Polymorph
{
    public string str = "";

    [System.Serializable]
    public class Int : PolymorphTest
    {
        public int I = 1;
    }
    [System.Serializable]
    public class Float : PolymorphTest
    {
        public float F = 1.0f;
    }
    [System.Serializable]
    public class Char : PolymorphTest
    {
        public char C = 'a';
    }
}