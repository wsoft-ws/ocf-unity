using UnityEngine;
using UnityEngine.UI;

// Presentation only: full-screen backdrop shown while the camera rig ascends from the base into the sky.
public sealed class AscentBackdrop : MonoBehaviour
{
    private const float ReferenceWidth = 1920f, ReferenceHeight = 1080f, HorizontalZoom = 1.5f, FadeStart = 0.7f;
    private GameManager manager;
    private GameObject content;
    private CanvasGroup contentGroup;
    private RectTransform image;
    private float imageHeight, horizontalOffset;

    public void Initialize(GameManager gameManager, Sprite sprite, int display)
    {
        manager = gameManager;
        Canvas canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.targetDisplay = display;
        canvas.sortingOrder = 50;
        CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(ReferenceWidth, ReferenceHeight);
        scaler.matchWidthOrHeight = 0.5f;

        content = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D), typeof(Image), typeof(CanvasGroup));
        content.transform.SetParent(transform, false);
        contentGroup = content.GetComponent<CanvasGroup>();
        RectTransform viewport = content.GetComponent<RectTransform>();
        viewport.anchorMin = Vector2.zero;
        viewport.anchorMax = Vector2.one;
        viewport.offsetMin = viewport.offsetMax = Vector2.zero;
        Image background = content.GetComponent<Image>();
        background.color = Color.black;
        background.raycastTarget = false;

        GameObject obj = new GameObject("Image", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        obj.transform.SetParent(content.transform, false);
        image = obj.GetComponent<RectTransform>();
        image.anchorMin = image.anchorMax = Vector2.zero;
        image.pivot = Vector2.zero;
        Image img = obj.GetComponent<Image>();
        img.sprite = sprite;
        img.raycastTarget = false;
        float zoomedWidth = ReferenceWidth * HorizontalZoom;
        imageHeight = zoomedWidth * sprite.rect.height / sprite.rect.width;
        horizontalOffset = -(zoomedWidth - ReferenceWidth) / 2f;
        image.sizeDelta = new Vector2(zoomedWidth, imageHeight);

        content.SetActive(manager.ShowAscentBackdrop);
    }

    private void Update()
    {
        if (manager == null || content == null) return;
        bool visible = manager.ShowAscentBackdrop;
        content.SetActive(visible);
        if (!visible) return;
        // Image bottom = base, top = sky; pan it downward as ascent progresses to reveal higher parts.
        float progress = manager.AscentProgress;
        image.anchoredPosition = new Vector2(horizontalOffset, Mathf.Lerp(0, ReferenceHeight - imageHeight, progress));
        // Stay opaque for the base/cloud portion of the ascent, only fading away as the pan reaches the sky near the top.
        contentGroup.alpha = 1f - Mathf.InverseLerp(FadeStart, 1f, progress);
    }
}
