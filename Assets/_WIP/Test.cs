using System;
using System.Collections.Generic;
using UnityEngine;
using SLS.ListUtilities;
using System.Diagnostics;
//using SLS.ObjectUtilities;

#if UNITY_EDITOR
#endif

public class Test : MonoBehaviour, ITestable
{
    //[Required, InlineComponent]
    public Rigidbody rb;

    //private void Reset() => this.ResetComponents();
}


[System.Serializable]
public class Yeet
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

/*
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
}*/