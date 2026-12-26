using UnityEngine;

/// One window model entry — mirrors FurnitureEntry so the card system works the same way.
[System.Serializable]
public class WindowEntry
{
    public string     label;       // display name shown on the card
    public GameObject prefab;      // the window 3-D model
    public Sprite     thumbnail;   // drag generated _thumb sprite here in Inspector (optional)
}
