using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using System.Collections.Generic;

/// <summary>
/// Attach to ZoomContent — the RectTransform parent of RawImage and LineContainer.
/// Buttons and tool handles live OUTSIDE ZoomContent so they never scale with zoom.
///
/// Key fix: uses EventSystem.RaycastAll() to detect whether a touch/click started
/// on a UI element (line handle, button). If it did, ZoomPanController steps aside
/// and lets the EventSystem deliver the event to the handle. This allows Move,
/// Resize, Break, Delete, Draw, and Erase tools to all receive their pointer events
/// without fighting the pan gesture.
///
/// Two-finger pinch/zoom always works regardless of active tool.
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class ZoomPanController : MonoBehaviour, IScrollHandler
{
    [Header("References")]
    [Tooltip("Drag GameManager here so ZoomPan knows the current tool")]
    public SceneFlowManager manager;

    [Header("Zoom limits")]
    public float minZoom    = 0.4f;
    public float maxZoom    = 6f;
    public float scrollStep = 0.12f;

    private RectTransform rt;
    private Vector3 originalScale;
    private Vector2 originalPos;

    // Two-finger touch state
    private float   lastPinchDist = -1f;
    private Vector2 lastMidpoint;

    // One-finger pan state
    private bool    panning     = false;
    private int     panFingerId = -1;
    private Vector2 lastPanPos;

    // Double-tap reset
    private float lastTapTime;
    private const float DoubleTapTime = 0.3f;

    // Mouse middle/right drag pan
    private bool    mousePanning = false;
    private Vector2 mouseLastPos;

    // Reusable raycast list — avoids allocation every frame
    private readonly List<RaycastResult> raycastResults = new List<RaycastResult>();

    // ─────────────────────────────────────────────────────────────────
    void Awake()
    {
        rt = GetComponent<RectTransform>();

        // Ensure this object can receive raycasts (for scroll wheel + tap detection)
        var img = GetComponent<Image>();
        if (!img)
        {
            img       = gameObject.AddComponent<Image>();
            img.color = new Color(0, 0, 0, 0); // invisible but raycastable
        }
        img.raycastTarget = true;
    }

    void Start()
    {
        // Record original transform AFTER layout has settled (Start fires after Awake)
        originalScale           = rt.localScale;
        originalPos             = rt.anchoredPosition;
    }

    // ─────────────────────────────────────────────────────────────────
    void Update()
    {
        int tc = Input.touchCount;

        if (tc >= 2)
        {
            // Two-finger always handles zoom/pan regardless of tool
            HandleTwoFinger();
        }
        else if (tc == 1)
        {
            HandleOneFingerTouch();
        }
        else
        {
            // No touch — reset touch state
            lastPinchDist = -1f;
            panning       = false;

            HandleMouseInput();
        }
    }

    // ─────────────────────────────────────────────────────────────────
    // Two-finger: pinch = zoom, two-finger drag = pan
    // Always active so user can zoom in while any tool is selected
    // ─────────────────────────────────────────────────────────────────
    void HandleTwoFinger()
    {
        var t0 = Input.GetTouch(0);
        var t1 = Input.GetTouch(1);

        Vector2 mid  = (t0.position + t1.position) * 0.5f;
        float   dist = Vector2.Distance(t0.position, t1.position);

        if (lastPinchDist < 0f)
        {
            lastPinchDist = dist;
            lastMidpoint  = mid;
            panning       = false;
            return;
        }

        // Pinch zoom
        float factor = dist / lastPinchDist;
        ApplyZoom(factor, mid);

        // Two-finger pan
        rt.anchoredPosition += mid - lastMidpoint;

        lastPinchDist = dist;
        lastMidpoint  = mid;
    }

    // ─────────────────────────────────────────────────────────────────
    // One-finger: pan only when touch starts on EMPTY space.
    // If the touch hits any UI element (handle, button), do nothing —
    // the EventSystem will deliver the event to that element instead.
    // ─────────────────────────────────────────────────────────────────
    void HandleOneFingerTouch()
    {
        lastPinchDist = -1f;
        var touch = Input.GetTouch(0);

        if (touch.phase == TouchPhase.Began)
        {
            // Double-tap reset — always works
            if (Time.time - lastTapTime < DoubleTapTime)
            {
                ResetZoom();
                lastTapTime = Time.time;
                panning = false;
                return;
            }
            lastTapTime = Time.time;

            // Only start panning if touch is on empty space
            // (i.e. not on a line handle, button, or any other UI element)
            if (IsTouchOverOtherUI(touch.position))
            {
                panning = false;
                return;
            }

            // Also skip panning if any editing tool is active —
            // even on empty space, a draw tool might be starting a line
            if (IsEditToolActive())
            {
                panning = false;
                return;
            }

            panning     = true;
            panFingerId = touch.fingerId;
            lastPanPos  = touch.position;
        }

        if (panning && touch.fingerId == panFingerId)
        {
            if (touch.phase == TouchPhase.Moved)
            {
                rt.anchoredPosition += touch.position - lastPanPos;
                lastPanPos = touch.position;
            }
            if (touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled)
                panning = false;
        }
    }

    // ─────────────────────────────────────────────────────────────────
    // Mouse input — middle/right drag = pan, double left-click = reset
    // Left drag pan is blocked when any editing tool is active
    // ─────────────────────────────────────────────────────────────────
    void HandleMouseInput()
    {
        // Middle or right mouse button drag — always pans
        if (Input.GetMouseButtonDown(2) || Input.GetMouseButtonDown(1))
        {
            mousePanning = true;
            mouseLastPos = Input.mousePosition;
        }
        if (Input.GetMouseButtonUp(2) || Input.GetMouseButtonUp(1))
            mousePanning = false;

        if (mousePanning && (Input.GetMouseButton(2) || Input.GetMouseButton(1)))
        {
            Vector2 delta = (Vector2)Input.mousePosition - mouseLastPos;
            rt.anchoredPosition += delta;
            mouseLastPos = Input.mousePosition;
        }

        // Left mouse button — double-click reset, single-click pan on empty space
        if (Input.GetMouseButtonDown(0))
        {
            if (Time.time - lastTapTime < DoubleTapTime)
            {
                ResetZoom();
                lastTapTime = Time.time;
                return;
            }
            lastTapTime = Time.time;
        }
    }

    // ─────────────────────────────────────────────────────────────────
    // Mouse scroll wheel zoom
    // ─────────────────────────────────────────────────────────────────
    public void OnScroll(PointerEventData ped)
    {
        float s = ped.scrollDelta.y;
        if (Mathf.Abs(s) < 0.01f) return;
        ApplyZoom(1f + s * scrollStep, ped.position);
    }

    // ─────────────────────────────────────────────────────────────────
    // Core zoom towards a screen pivot point
    // ─────────────────────────────────────────────────────────────────
    void ApplyZoom(float factor, Vector2 screenPivot)
    {
        float cur    = rt.localScale.x;
        float next   = Mathf.Clamp(cur * factor, minZoom, maxZoom);
        float actual = next / cur;
        if (Mathf.Approximately(actual, 1f)) return;

        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            rt.parent as RectTransform, screenPivot, null, out Vector2 pivot);

        rt.anchoredPosition = pivot + (rt.anchoredPosition - pivot) * actual;
        rt.localScale       = new Vector3(next, next, 1f);
    }

    public void ResetZoom()
    {
        rt.localScale       = originalScale;
        rt.anchoredPosition = originalPos;
    }

    // ─────────────────────────────────────────────────────────────────
    // Returns true if the screen position hits any UI element OTHER than
    // ZoomContent itself. This means a handle, button, or line is there.
    // ─────────────────────────────────────────────────────────────────
    bool IsTouchOverOtherUI(Vector2 screenPos)
    {
        if (EventSystem.current == null) return false;

        var ped = new PointerEventData(EventSystem.current) { position = screenPos };
        raycastResults.Clear();
        EventSystem.current.RaycastAll(ped, raycastResults);

        foreach (var r in raycastResults)
        {
            // Ignore ZoomContent itself (that's the background)
            if (r.gameObject == gameObject) continue;
            // Any other hit = a real UI element is here, don't pan
            return true;
        }
        return false;
    }

    // ─────────────────────────────────────────────────────────────────
    // Returns true when a line-editing tool that needs pointer events
    // is currently active. In that case one-finger pan is suppressed.
    // ─────────────────────────────────────────────────────────────────
    bool IsEditToolActive()
    {
        if (manager == null) return false;
        var t = manager.CurrentTool;
        return t == EditTool.Move      ||
               t == EditTool.Resize    ||
               t == EditTool.Break     ||
               t == EditTool.Delete    ||
               t == EditTool.DrawWall  ||
               t == EditTool.DrawWindow||
               t == EditTool.DrawDoor  ||
               t == EditTool.Erase;
    }
}