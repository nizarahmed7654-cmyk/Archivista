using System.Collections.Generic;
using UnityEngine;

/// One furniture-light model entry.
[System.Serializable]
public class FurnitureLightEntry
{
    public string     label;
    public GameObject prefab;
    public Sprite     thumbnail;
}

/// One category in the furniture light menu (e.g. "Table Lamps", "Candles", "Desk Lamps").
[System.Serializable]
public class FurnitureLightCategory
{
    public string                    categoryName;
    public List<FurnitureLightEntry> entries = new List<FurnitureLightEntry>();
}
