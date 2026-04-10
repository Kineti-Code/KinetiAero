using System;
using UnityEditor;
using UnityEngine;

[Serializable]
public struct Rib
{
    public float z;
    public Vector2 scale;
    [Min(0)] public float shapeFactor;
}

public class FuselageCreator : EditorWindow
{
    
}
