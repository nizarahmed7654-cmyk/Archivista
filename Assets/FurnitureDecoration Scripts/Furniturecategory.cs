using System.Collections.Generic;
using UnityEngine;

/// One category in the furniture menu (e.g. "Bed", "Sofa", "Table").
/// Add categories in the FurniturePlacer Inspector list.
[System.Serializable]
public class FurnitureCategory
{
    public string               categoryName;
    public List<FurnitureEntry> entries = new List<FurnitureEntry>();
}