using UnityEngine;
using UnityEngine.UI;

// Presentation only: reads the original game state without changing gameplay,
// scoring, weapons, input, preparation UI or results.
public sealed class MainPlayHud : MonoBehaviour
{
    private static readonly Color[] PlayerColors = {
        new Color(0.24f, 0.9f, 1f), new Color(1f, 0.76f, 0.3f), new Color(1f, 0.45f, 0.69f)
    };
    private static readonly string[] WeaponNames = { "POWER", "SPLIT", "RAPID", "HOMING" };
    private static readonly Color Muted = new Color(0.52f, 0.65f, 0.75f);
    private static readonly Color White = new Color(0.92f, 0.97f, 1f);
    private static readonly Color Panel = new Color(0.025f, 0.045f, 0.09f, 0.93f);
    private GameManager manager;
    private Shooter shooter;
    private Font font;
    private int player;
    private GameObject content;
    private Text stage, score, timer, teamScore, weapon, multiplier;
    private RectTransform reloadFill;
    private float previousCooldown;
    private float cooldownPeak = 1f;

    public void Initialize(GameManager gameManager, int playerIndex, int display)
    {
        manager = gameManager;
        player = playerIndex;
        font = Font.CreateDynamicFontFromOSFont(new[] { "Yu Gothic", "Meiryo", "Arial" }, 32);
        Canvas canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.targetDisplay = display;
        canvas.sortingOrder = 100;
        CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        RectTransform layer = Box(transform, "Main play bars", 0, 0, 1920, 1080, Color.clear);
        layer.anchorMin = Vector2.zero;
        layer.anchorMax = Vector2.one;
        layer.offsetMin = layer.offsetMax = Vector2.zero;
        content = layer.gameObject;
        Color accent = PlayerColors[player];

        Box(layer, "Header", 0, 0, 1920, 114, Panel);
        Box(layer, "Accent", 0, 0, 1920, 3, accent);
        Label(layer, "Brand", "ELEMENTARIO / ORBITAL RESCUE", 42, 19, 680, 26, 19, Muted);
        stage = Label(layer, "Stage", "", 42, 50, 680, 43, 30, White);
        Label(layer, "Score label", $"P{player + 1}  /  SCORE", 1260, 18, 340, 27, 18, accent, TextAnchor.MiddleRight);
        score = Label(layer, "Score", "0", 1190, 43, 410, 56, 42, White, TextAnchor.MiddleRight);
        Label(layer, "Time label", "TIME LEFT", 1640, 17, 235, 24, 15, Muted, TextAnchor.MiddleRight);
        timer = Label(layer, "Timer", "00:00", 1660, 40, 215, 58, 38, White, TextAnchor.MiddleRight);

        RectTransform footer = Box(layer, "Footer", 0, 0, 1920, 106, Panel);
        footer.anchorMin = footer.anchorMax = Vector2.zero;
        footer.anchoredPosition = new Vector2(0, 106);
        teamScore = Label(footer, "Team score", "TEAM SCORE / 0", 42, 13, 560, 34, 24, White);
        Box(footer, "Team rule", 42, 64, 540, 3, accent);
        weapon = Label(footer, "Weapon", "STANDARD", 682, 13, 510, 33, 26, accent);
        Label(footer, "Weapon label", "WEAPON SYSTEM", 682, 56, 340, 25, 15, Muted);
        RectTransform reload = Box(footer, "Reload", 1040, 63, 150, 4, Muted * 0.3f);
        reloadFill = Box(reload, "Fill", 0, 0, 150, 4, accent);
        multiplier = Label(footer, "Multiplier", "SCORE / ×10", 1310, 12, 560, 37, 28, White, TextAnchor.MiddleRight);
        Label(footer, "Multiplier label", "SCORE MULTIPLIER", 1430, 56, 440, 25, 15, Muted, TextAnchor.MiddleRight);
        content.SetActive(manager.IsPlaying);
    }

    private void Start()
    {
        foreach (Shooter candidate in FindObjectsByType<Shooter>(FindObjectsSortMode.None))
            if (candidate.PlayerIndex == player) { shooter = candidate; break; }
    }

    private void Update()
    {
        if (manager == null || content == null) return;
        content.SetActive(manager.IsPlaying);
        if (!manager.IsPlaying) return;
        stage.text = StageTitle(manager.CurrentState);
        score.text = manager.GetScore(player).ToString("N0");
        int seconds = Mathf.CeilToInt(manager.RemainingPlaySeconds);
        timer.text = $"{seconds / 60:00}:{seconds % 60:00}";
        long total = (long)manager.GetScore(0) + manager.GetScore(1) + manager.GetScore(2);
        teamScore.text = $"TEAM SCORE / {total:N0}";
        int mode = shooter != null ? shooter.ExternalEffectMode : -1;
        weapon.text = mode >= 0 && mode < WeaponNames.Length ? WeaponNames[mode] : "STANDARD";
        multiplier.text = $"SCORE / ×{(shooter != null ? shooter.ScoreMultiplier : 1)}";
        float remaining = shooter != null ? shooter.CurrentShotCount : 0;
        if (remaining > previousCooldown) cooldownPeak = remaining;
        reloadFill.localScale = new Vector3(1f - Mathf.Clamp01(remaining / Mathf.Max(0.0001f, cooldownPeak)), 1, 1);
        previousCooldown = remaining;
    }

    private static RectTransform Box(Transform parent, string name, float x, float y, float width, float height, Color color)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        obj.transform.SetParent(parent, false);
        RectTransform rect = obj.GetComponent<RectTransform>();
        Place(rect, x, y, width, height);
        Image image = obj.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return rect;
    }

    private Text Label(Transform parent, string name, string text, float x, float y,
        float width, float height, int size, Color color, TextAnchor alignment = TextAnchor.MiddleLeft)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
        obj.transform.SetParent(parent, false);
        Place(obj.GetComponent<RectTransform>(), x, y, width, height);
        Text label = obj.GetComponent<Text>();
        label.font = font;
        label.text = text;
        label.fontSize = size;
        label.color = color;
        label.alignment = alignment;
        label.raycastTarget = false;
        return label;
    }

    private static void Place(RectTransform rect, float x, float y, float width, float height)
    {
        rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
        rect.pivot = new Vector2(0, 1);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(width, height);
    }

    private static string StageTitle(GameManager.GameState state)
    {
        switch (state)
        {
            case GameManager.GameState.Wave1: return "01 / FIRST CONTACT";
            case GameManager.GameState.Wave2: return "02 / ELEMENT SHIFT";
            case GameManager.GameState.Wave3: return "03 / CHAIN REACTION";
            case GameManager.GameState.Wave4: return "04 / THE LAST SIGNAL";
            case GameManager.GameState.BeforeStart: return "LAUNCH / SYSTEM ONLINE";
            case GameManager.GameState.ReturningToResult:
            case GameManager.GameState.CameraDescending: return "RETURN / HOMEBOUND";
            default: return "TRANSIT / KEEP FIRING";
        }
    }

    private void OnDestroy() { if (font != null) Destroy(font); }
}
