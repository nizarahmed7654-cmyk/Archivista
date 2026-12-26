using System.Collections.Generic;
using UnityEngine;

/// One category in the light menu (e.g. "Floor Lamps", "Ceiling Lights", "Wall Sconces").
/// Add categories in the LightPlacer Inspector list.
[System.Serializable]
public class LightCategory
{
    public string           categoryName;
    public List<LightEntry> entries = new List<LightEntry>();
}
