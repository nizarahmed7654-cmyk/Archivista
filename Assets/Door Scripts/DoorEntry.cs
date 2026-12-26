using UnityEngine;

/// One door model entry — mirrors WindowEntry and FurnitureEntry so the card system works the same way.
[System.Serializable]
public class DoorEntry
{
    public string     label;       // display name shown on the card
    public GameObject prefab;      // the door 3-D model
    public Sprite     thumbnail;   // drag generated _thumb sprite here in Inspector (optional)
}
