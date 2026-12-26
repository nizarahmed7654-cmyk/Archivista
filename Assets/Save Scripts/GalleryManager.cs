using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections.Generic;
using System.IO;

public class GalleryManager : MonoBehaviour
{
    [Header("References")]
    public SaveManager saveManager;
    public SceneFlowManager sceneFlowManager;

    [Header("UI Elements")]
    public Transform galleryGridParent;  // The container (e.g. GridLayoutGroup) where items will spawn

    // Card appearance (Bigger than furniture cards)
    static readonly Color CardBg         = new Color(0.063f, 0.067f, 0.125f, 1f); 
    static readonly Color BorderNormal   = new Color(0.118f, 0.149f, 0.251f, 1f); 
    static readonly Color ThumbBg        = new Color(0.118f, 0.149f, 0.251f, 1f); 
    static readonly Color LabelColor     = new Color(0.886f, 0.910f, 0.941f, 1f); 
    static readonly Color LabelMuted     = new Color(0.392f, 0.455f, 0.545f, 1f); 

    const float CARD_W = 200f; // Bigger width
    const float CARD_H = 220f; // Bigger height
    const float THUMB_H_RATIO = 0.70f; // 70% image, 30% label

    private void OnEnable()
    {
        RefreshGallery();
    }

    public void RefreshGallery()
    {

        // Clear old items
        foreach (Transform child in galleryGridParent)
        {
            Destroy(child.gameObject);
        }

        if (saveManager == null) return;

        List<RoomSaveData> projects = saveManager.GetSavedProjects();

        foreach (RoomSaveData project in projects)
        {
            GameObject card = BuildCard(project.projectName, project.thumbnailPath);
            card.transform.SetParent(galleryGridParent, false);

            Button loadBtn = card.GetComponent<Button>();
            string jsonPath = Path.Combine(Application.persistentDataPath, "Saves", project.projectId + ".json");
            
            loadBtn.onClick.AddListener(() => 
            {
                saveManager.LoadProject(jsonPath);
                // Switch out of the Home panel entirely and into the 3D Model panel
                sceneFlowManager.ShowMainPanel(sceneFlowManager.modelPanel);
            });
        }

        LayoutRebuilder.ForceRebuildLayoutImmediate(galleryGridParent as RectTransform);
    }

    GameObject BuildCard(string label, string thumbnailPath)
    {
        // Root card
        var card = new GameObject(label);
        var cardRT = card.AddComponent<RectTransform>();
        cardRT.sizeDelta = new Vector2(CARD_W, CARD_H);

        var cardImg = card.AddComponent<Image>();
        cardImg.color = CardBg;

        var outline = card.AddComponent<Outline>();
        outline.effectColor    = BorderNormal;
        outline.effectDistance = new Vector2(2f, -2f);
        outline.useGraphicAlpha = false;

        var btn = card.AddComponent<Button>();
        btn.transition = Selectable.Transition.ColorTint;
        
        ColorBlock cb = btn.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(0.8f, 0.8f, 1f);
        cb.pressedColor = new Color(0.6f, 0.6f, 1f);
        btn.colors = cb;

        // Thumbnail area
        var thumbGO = new GameObject("Thumb");
        thumbGO.transform.SetParent(card.transform, false);

        var thumbRT = thumbGO.AddComponent<RectTransform>();
        thumbRT.anchorMin        = new Vector2(0f, 1f - THUMB_H_RATIO);
        thumbRT.anchorMax        = Vector2.one;
        thumbRT.offsetMin        = new Vector2(8f,  4f);
        thumbRT.offsetMax        = new Vector2(-8f, -8f);

        var thumbImg = thumbGO.AddComponent<RawImage>();

        if (File.Exists(thumbnailPath))
        {
            byte[] bytes = File.ReadAllBytes(thumbnailPath);
            Texture2D tex = new Texture2D(2, 2);
            tex.LoadImage(bytes);
            thumbImg.texture = tex;
            thumbImg.color = Color.white;
        }
        else
        {
            thumbImg.color = ThumbBg;
        }

        thumbImg.raycastTarget = false;

        // Label area
        var lblGO = new GameObject("Label");
        lblGO.transform.SetParent(card.transform, false);

        var lblRT = lblGO.AddComponent<RectTransform>();
        lblRT.anchorMin  = new Vector2(0f, 0f);
        lblRT.anchorMax  = new Vector2(1f, 1f - THUMB_H_RATIO);
        lblRT.offsetMin  = new Vector2(8f,  4f);
        lblRT.offsetMax  = new Vector2(-8f, -2f);

        var lbl = lblGO.AddComponent<TextMeshProUGUI>();
        lbl.text               = label;
        lbl.fontSize           = 22f; // Bigger text
        lbl.color              = LabelColor;
        lbl.alignment          = TextAlignmentOptions.Center;
        lbl.overflowMode       = TextOverflowModes.Truncate;
        lbl.enableWordWrapping = true;
        lbl.raycastTarget      = false;

        return card;
    }
}