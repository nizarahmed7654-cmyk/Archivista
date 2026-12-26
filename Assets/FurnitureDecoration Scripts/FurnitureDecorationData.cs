using System.Collections.Generic;
using UnityEngine;

/// One decoration model entry.
[System.Serializable]
public class DecorationEntry
{
    public string     label;
    public GameObject prefab;
    public Sprite     thumbnail;
}

/// One category in the decoration menu (e.g. "Vases", "Plants", "Figurines").
[System.Serializable]
public class DecorationCategory
{
    public string               categoryName;
    public List<DecorationEntry> entries = new List<DecorationEntry>();
}
