using System.IO;
using UnityEditor;
using UnityEngine;

public class MusicTrack : ScriptableObject
{
    public AudioClip clip;

    public string title;
    public string source;

    [Tooltip("The beginning of the loop")]
    public int loopTime;
    [Tooltip("The end of the loop")]
    public int loopEnd;
}