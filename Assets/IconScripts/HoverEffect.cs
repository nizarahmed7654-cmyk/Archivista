using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Attach to any UI element (card, button) to get a smooth
/// scale-up effect on hover and scale-down on press.
/// No extra setup needed — just attach and it works.
/// </summary>
public class HoverEffect : MonoBehaviour,
    IPointerEnterHandler, IPointerExitHandler,
    IPointerDownHandler, IPointerUpHandler
{
    [Header("Scale Settings")]
    public float hoverScale   = 1.04f;  // scale on mouse enter
    public float pressScale   = 0.97f;  // scale on mouse down
    public float duration     = 0.15f;  // animation duration

    [Header("Optional: Highlight color change")]
    public bool  changeColor  = false;
    public UnityEngine.UI.Image targetImage;
    public Color hoverColor   = new Color(1,1,1,0.08f); // additive tint
    
    private Vector3 _originalScale;
    private Color   _originalColor;
    private Coroutine _current;

    void Awake()
    {
        _originalScale = transform.localScale;
        if (targetImage == null)
            targetImage = GetComponent<UnityEngine.UI.Image>();
        if (targetImage != null)
            _originalColor = targetImage.color;
    }

    public void OnPointerEnter(PointerEventData e)
    {
        ScaleTo(hoverScale);
        if (changeColor && targetImage != null)
            targetImage.color = new Color(
                Mathf.Min(_originalColor.r + hoverColor.r, 1f),
                Mathf.Min(_originalColor.g + hoverColor.g, 1f),
                Mathf.Min(_originalColor.b + hoverColor.b, 1f),
                _originalColor.a);
    }

    public void OnPointerExit(PointerEventData e)
    {
        ScaleTo(1f);
        if (changeColor && targetImage != null)
            targetImage.color = _originalColor;
    }

    public void OnPointerDown(PointerEventData e) => ScaleTo(pressScale);

    public void OnPointerUp(PointerEventData e)   => ScaleTo(hoverScale);

    void ScaleTo(float target)
    {
        if (_current != null) StopCoroutine(_current);
        _current = StartCoroutine(AnimateScale(_originalScale * target));
    }

    IEnumerator AnimateScale(Vector3 target)
    {
        Vector3 start = transform.localScale;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / duration;
            // Smooth step for natural feel
            t = t * t * (3f - 2f * t);
            transform.localScale = Vector3.Lerp(start, target, t);
            yield return null;
        }
        transform.localScale = target;
    }
}
