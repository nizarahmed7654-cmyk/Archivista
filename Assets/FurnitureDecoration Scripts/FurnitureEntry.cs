using UnityEngine;

/// One model entry inside a FurnitureCategory.
[System.Serializable]
public class FurnitureEntry
{
    public string     label;
    public GameObject prefab;
    public Sprite     thumbnail;   // drag generated _thumb sprite here in Inspector
}