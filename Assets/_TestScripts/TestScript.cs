using SLS.ObjectUtilities;
using UnityEngine;

public class TestScript : MonoBehaviour, ITestable
{
    public IMonoList<Test> val;
}

public interface ITestable { }