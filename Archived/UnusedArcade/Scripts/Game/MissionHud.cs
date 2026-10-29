using UnityEngine;
using UnityEngine.UI;

// One scalable HUD per output, built from native UGUI so no scene wiring or
// imported UI package is needed. Interactive input remains in Shooter/Shuttle.
public sealed class MissionHud : MonoBehaviour
{
    public int Player { get; private set; }
    private MissionDirector mission;
    private Font font;
    private RectTransform root;
    private GameObject flight;
    private GameObject ready;
    private GameObject result;
    private GameObject bossPanel;
    private GameObject announcement;
    private Text score, timer, stage, objective, combo, weapon, chain, bossText;
    private Text announcementTitle, announcementSubtitle;
    private Text resultTitle, resultScore, resultRank, resultBest, resultDetail, resultPlayers;
    private RectTransform goalFill, comboFill, bossFill, reloadFill;
    private readonly RectTransform[] aims = new RectTransform[3];
    private readonly Text[] aimLabels = new Text[3];
    private readonly Text[] hitMarkers = new Text[3];
    private float announcementUntil;
    private readonly float[] hitUntil = new float[3];
    private Color accent;
    private readonly Color ink = new Color(0.025f, 0.045f, 0.09f, 0.93f);
    private readonly Color muted = new Color(0.52f, 0.65f, 0.75f);
    private readonly Color white = new Color(0.92f, 0.97f, 1f);
    private float displayedScore;
    private Text shipStatus;
    private readonly Text[] targetLabels = new Text[16];

    public void Initialize(MissionDirector director, int player, int display)
    {
        mission = director;
        Player = player;
        accent = MissionDirector.PlayerColors[player];
        font = Font.CreateDynamicFontFromOSFont(new[] { "Yu Gothic", "Meiryo", "Arial" }, 32);
        Canvas canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.targetDisplay = display;
        canvas.sortingOrder = 100;
        CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        root = GetComponent<RectTransform>();
        BuildFlight();
        BuildReady();
        BuildResult();
    }

    private RectTransform Box(Transform parent, string name, float x, float y, float w, float h, Color color)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        obj.transform.SetParent(parent, false);
        RectTransform rect = obj.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
        rect.pivot = new Vector2(0, 1);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(w, h);
        Image image = obj.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return rect;
    }

    private RectTransform Layer(string name)
    {
        RectTransform layer = Box(root, name, 0, 0, 1920, 1080, Color.clear);
        layer.anchorMin = Vector2.zero;
        layer.anchorMax = Vector2.one;
        layer.offsetMin = layer.offsetMax = Vector2.zero;
        return layer;
    }

    private Text Label(Transform parent, string name, string text, float x, float y,
        float width, float height, int size, Color color, TextAnchor alignment = TextAnchor.MiddleLeft)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
        obj.transform.SetParent(parent, false);
        RectTransform rect = obj.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
        rect.pivot = new Vector2(0, 1);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(width, height);
        Text label = obj.GetComponent<Text>();
        label.font = font;
        label.text = text;
        label.fontSize = size;
        label.color = color;
        label.alignment = alignment;
        label.raycastTarget = false;
        label.horizontalOverflow = HorizontalWrapMode.Wrap;
        label.verticalOverflow = VerticalWrapMode.Truncate;
        label.supportRichText = true;
        return label;
    }

    private RectTransform Bar(Transform parent, string name, float x, float y, float w, float h, Color color)
    {
        RectTransform background = Box(parent, name, x, y, w, h, new Color(0.15f, 0.23f, 0.3f, 0.85f));
        RectTransform fill = Box(background, "Fill", 0, 0, w, h, color);
        fill.anchorMin = Vector2.zero;
        fill.anchorMax = Vector2.one;
        fill.offsetMin = fill.offsetMax = Vector2.zero;
        fill.pivot = new Vector2(0, 0.5f);
        return fill;
    }

    private void BuildFlight()
    {
        RectTransform layer = Layer("Flight");
        flight = layer.gameObject;
        Box(layer, "Header", 0, 0, 1920, 114, ink);
        Box(layer, "Accent", 0, 0, 1920, 3, accent);
        Label(layer, "Brand", "ELEMENTARIO / ORBITAL RESCUE", 42, 19, 680, 26, 19, muted);
        stage = Label(layer, "Stage", "01 / FIRST CONTACT", 42, 50, 680, 43, 30, white);
        Label(layer, "Score label", $"P{Player + 1}  /  SCORE", 1260, 18, 340, 27, 18, accent, TextAnchor.MiddleRight);
        score = Label(layer, "Score", "000000", 1190, 43, 410, 56, 42, white, TextAnchor.MiddleRight);
        timer = Label(layer, "Timer", "01:30", 1660, 40, 215, 58, 38, white, TextAnchor.MiddleRight);
        Label(layer, "Timer label", "SECTOR TIME LEFT", 1640, 17, 235, 24, 15, muted, TextAnchor.MiddleRight);

        RectTransform footer = Box(layer, "Footer", 0, 974, 1920, 106, ink);
        footer.anchorMin = footer.anchorMax = new Vector2(0, 0);
        footer.anchoredPosition = new Vector2(0, 106);
        objective = Label(footer, "Objective", "TEAM / 00 / 60", 42, 13, 560, 34, 24, white);
        goalFill = Bar(footer, "Team progress", 42, 60, 540, 6, accent);
        weapon = Label(footer, "Weapon", "POWER", 682, 13, 510, 33, 26, accent);
        Label(footer, "Weapon hint", "WEAPON SYSTEM", 682, 56, 340, 25, 15, muted);
        reloadFill = Bar(footer, "Reload", 1040, 63, 150, 4, accent);
        combo = Label(footer, "Combo", "CHAIN / READY", 1310, 12, 560, 37, 28, white, TextAnchor.MiddleRight);
        comboFill = Bar(footer, "Combo timer", 1430, 64, 440, 4, MissionDirector.Gold);
        chain = Label(layer, "Chain prompt", "4秒以内に続けて倒すとコンボ！", 44, 137, 700, 30, 20, muted);
        shipStatus = Label(layer, "Ship status", "CRUISING / 36 m/s", 44, 875, 720, 35, 22, white);

        RectTransform boss = Box(layer, "Boss", 560, 139, 800, 86, ink);
        bossPanel = boss.gameObject;
        bossText = Label(boss, "Boss title", "UFO / SHARED HULL", 20, 8, 760, 33, 21, MissionDirector.Gold, TextAnchor.MiddleCenter);
        bossFill = Bar(boss, "Boss hull", 22, 54, 756, 9, MissionDirector.Gold);

        RectTransform message = Box(layer, "Announcement", 360, 260, 1200, 130, ink);
        announcement = message.gameObject;
        Box(message, "Stripe", 0, 0, 4, 130, accent);
        announcementTitle = Label(message, "Title", "", 30, 12, 1140, 55, 38, white, TextAnchor.MiddleCenter);
        announcementSubtitle = Label(message, "Subtitle", "", 30, 73, 1140, 35, 23, accent, TextAnchor.MiddleCenter);

        for (int i = 0; i < 3; i++)
        {
            RectTransform aim = Box(layer, "Aim P" + (i + 1), 960, 540, 60, 60, Color.clear);
            aims[i] = aim;
            aim.pivot = new Vector2(0.5f, 0.5f);
            Color tint = MissionDirector.PlayerColors[i];
            Label(aim, "Reticle", "+", 0, 0, 60, 60, 44, tint, TextAnchor.MiddleCenter);
            aimLabels[i] = Label(aim, "Pilot", "P" + (i + 1), -70, 66, 200, 30, 14, tint, TextAnchor.MiddleCenter);
            hitMarkers[i] = Label(aim, "Hit marker", "×", -10, -10, 80, 80, 66, MissionDirector.Gold, TextAnchor.MiddleCenter);
        }
        for (int i = 0; i < targetLabels.Length; i++)
        {
            Text label = Label(layer, "Target tag " + i, "", 0, 0, 260, 35, 17, MissionDirector.Gold, TextAnchor.MiddleCenter);
            Outline outline = label.gameObject.AddComponent<Outline>();
            outline.effectColor = Color.black;
            outline.effectDistance = new Vector2(2, -2);
            targetLabels[i] = label;
        }
    }

    private void BuildReady()
    {
        RectTransform layer = Layer("Ready");
        ready = layer.gameObject;
        Box(layer, "Shade", 0, 0, 1920, 1080, new Color(0.015f, 0.025f, 0.06f, 0.82f));
        Box(layer, "Rail", 100, 118, 5, 720, accent);
        Label(layer, "Eyebrow", "A THREE-PILOT ARCADE EXPEDITION", 145, 140, 1400, 40, 22, accent);
        Label(layer, "Title", "ELEMENTARIO", 137, 215, 1550, 150, 112, white);
        Label(layer, "Subtitle", "ORBITAL RESCUE", 147, 360, 1450, 70, 45, accent);
        Label(layer, "Description", "撃って、つないで、全員で帰還する。", 148, 464, 1500, 66, 36, white);
        Label(layer, "Briefing", "01  デブリを撃破     02  光る敵で武器を強化     03  UFOを協力撃破", 148, 570, 1550, 62, 26, muted);
        Box(layer, "Start plate", 148, 702, 850, 104, new Color(0.06f, 0.16f, 0.22f, 0.95f));
        Label(layer, "Start", "SPACE / START MISSION", 177, 713, 790, 55, 36, white);
        Label(layer, "Controls", "マウス長押しで連射  /  1–4で武器を試す  /  Shuttleにも対応", 150, 843, 1600, 47, 24, muted);
        Label(layer, "Station", $"STATION 0{Player + 1}   •   約90秒の協力ミッション", 150, 942, 1600, 42, 22, accent);
    }

    private void BuildResult()
    {
        RectTransform layer = Layer("Result");
        result = layer.gameObject;
        Box(layer, "Shade", 0, 0, 1920, 1080, new Color(0.015f, 0.025f, 0.06f, 0.97f));
        Box(layer, "Rule", 90, 103, 1740, 3, accent);
        Label(layer, "Debrief", "ELEMENTARIO / FLIGHT DEBRIEF", 90, 55, 1500, 33, 22, accent);
        resultTitle = Label(layer, "Result title", "MISSION COMPLETE", 90, 135, 1350, 80, 60, white);
        resultRank = Label(layer, "Rank", "S", 1510, 146, 290, 225, 180, MissionDirector.Gold, TextAnchor.MiddleCenter);
        Label(layer, "Rank label", "TEAM RANK", 1510, 360, 290, 40, 23, muted, TextAnchor.MiddleCenter);
        Label(layer, "Team score label", "TEAM SCORE", 95, 263, 800, 40, 23, muted);
        resultScore = Label(layer, "Team score", "0", 89, 304, 1280, 115, 88, white);
        resultBest = Label(layer, "Personal best", "NEW TEAM BEST", 95, 435, 1350, 47, 27, accent);
        resultDetail = Label(layer, "Summary", "", 95, 510, 1700, 68, 29, white);
        Box(layer, "Stats panel", 90, 611, 1740, 235, new Color(0.055f, 0.09f, 0.15f, 1f));
        resultPlayers = Label(layer, "Players", "", 125, 635, 1670, 188, 27, white);
        Label(layer, "Replay", "SPACE / RETURN TO LOBBY", 95, 906, 1700, 52, 33, accent);
        Label(layer, "Replay hint", "同じメンバーでもう一度。次はコンボとチームベストを更新しよう。", 95, 969, 1700, 40, 22, muted);
    }

    private void Update()
    {
        if (mission == null) return;
        GameManager manager = mission.Manager;
        bool inFlight = manager.CurrentScreen == GameManager.GameScreen.Game;
        flight.SetActive(inFlight);
        ready.SetActive(manager.CurrentScreen == GameManager.GameScreen.Preparation);
        result.SetActive(manager.CurrentScreen == GameManager.GameScreen.Result);
        if (result.activeSelf) UpdateResult();
        if (!inFlight) return;
        displayedScore = Mathf.MoveTowards(displayedScore, manager.GetScore(Player), Time.deltaTime * Mathf.Max(2000, manager.GetScore(Player) * 3));
        score.text = Mathf.RoundToInt(displayedScore).ToString("N0");
        int seconds = Mathf.CeilToInt(manager.TotalRemainingTime / manager.RouteSpeedMultiplier);
        timer.text = $"{seconds / 60:00}:{seconds % 60:00}";
        stage.text = StageTitle(manager.CurrentState);
        objective.text = $"TEAM / {mission.TeamKills:00} / {MissionDirector.TeamGoal}   " +
            (mission.TeamKills >= MissionDirector.TeamGoal ? "CLEAR" : "TARGETS");
        SetFill(goalFill, mission.TeamKills / (float)MissionDirector.TeamGoal);
        int count = mission.Combos[Player];
        combo.text = count > 0 ? $"{count} CHAIN   /   ×{mission.ComboMultiplier(Player)}" : "CHAIN / READY";
        SetFill(comboFill, count > 0 ? (mission.ComboExpires[Player] - Time.time) / MissionDirector.ComboWindow : 0);
        Shooter shooter = mission.Shooters[Player];
        int mode = shooter != null ? shooter.ExternalEffectMode : 4;
        weapon.text = MissionDirector.WeaponNames[mode >= 0 && mode < 4 ? mode : 4] + "  /  " +
            (shooter != null && shooter.HasShuttlePod ? "SHUTTLE" : "LOCAL");
        SetFill(reloadFill, shooter != null && shooter.CanFire ? 1f : 0.2f);
        bool bossActive = manager.CurrentState == GameManager.GameState.Wave4 && !mission.BossDefeated;
        bossPanel.SetActive(bossActive);
        bossText.text = $"UFO / SHARED HULL   {mission.BossHealth:N0} / {mission.BossMaxHealth:N0}";
        SetFill(bossFill, mission.BossHealth / (float)Mathf.Max(1, mission.BossMaxHealth));
        chain.text = bossActive ? mission.BossHint : count >= 5 ? "コンボ倍率アップ！ 次の標的へ。" : "4秒以内に続けて倒すとコンボ！";
        shipStatus.text = $"CRUISING / {manager.FlightSpeed:0} m/s";
        announcement.SetActive(Time.time < announcementUntil);
        for (int i = 0; i < 3; i++)
        {
            Shooter pilot = mission.Shooters[i];
            bool visible = pilot != null && pilot.ArcadeAimValid && pilot.ArcadeAimScreen == Player && manager.CanShoot;
            aims[i].gameObject.SetActive(visible);
            if (!visible) continue;
            Vector2 point = pilot.ArcadeAim;
            aims[i].anchoredPosition = new Vector2(point.x * root.rect.width, -point.y * root.rect.height);
            aimLabels[i].text = Time.time < hitUntil[i] ? "HIT / P" + (i + 1) : "P" + (i + 1);
            hitMarkers[i].gameObject.SetActive(Time.time < hitUntil[i]);
        }
        UpdateTargetLabels();
    }

    private void UpdateTargetLabels()
    {
        Camera camera = mission.Manager.GetPlayerCamera(Player);
        int index = 0;
        foreach (MissionTarget target in mission.Targets)
        {
            if (target == null || !target.VisibleOn(camera) || target.IsBoss ||
                (!target.IsElemental && !target.IsArmored && !target.IsThreat) || index >= targetLabels.Length) continue;
            Vector3 point = camera.WorldToViewportPoint(target.Center);
            if (point.z <= 0) continue;
            Text label = targetLabels[index++];
            label.gameObject.SetActive(true);
            label.text = target.IsThreat ? "INTERCEPT / 迎撃" : target.IsElemental ? "◇ ELEMENT / 武器強化" : $"ARMORED / {target.Enemy.CurrentHealth}";
            label.rectTransform.anchoredPosition = new Vector2(point.x * root.rect.width - 130,
                -(1f - point.y) * root.rect.height - 45);
        }
        for (; index < targetLabels.Length; index++) targetLabels[index].gameObject.SetActive(false);
    }

    private void UpdateResult()
    {
        resultTitle.text = mission.BossDefeated ? "MISSION COMPLETE" : "FLIGHT COMPLETE";
        resultScore.text = mission.TeamScore.ToString("N0");
        resultRank.text = mission.Rank;
        resultBest.text = mission.NewBest ? "NEW TEAM BEST  /  チームベスト更新！" : $"TEAM BEST  /  {mission.PreviousBest:N0}";
        resultDetail.text = $"撃破数  {mission.TeamKills}     /     協力目標  {(mission.TeamKills >= MissionDirector.TeamGoal ? "CLEAR" : mission.TeamKills + " / 60")}     /     UFO  {(mission.BossDefeated ? "DESTROYED" : "ESCAPED")}";
        resultPlayers.text = "";
        for (int i = 0; i < 3; i++)
        {
            string color = ColorUtility.ToHtmlStringRGB(MissionDirector.PlayerColors[i]);
            resultPlayers.text += $"<color=#{color}>P{i + 1}</color>     {mission.Manager.GetScore(i),9:N0} 点       撃破 {mission.Kills[i],3}       BEST CHAIN {mission.BestCombos[i],3}\n";
        }
    }

    public void Announce(string title, string subtitle, float duration)
    {
        announcementTitle.text = title;
        announcementSubtitle.text = subtitle;
        announcementUntil = Time.time + duration;
    }

    public void HitMarker(int player) { if (player >= 0 && player < 3) hitUntil[player] = Time.time + 0.13f; }
    public void ClearTransient()
    {
        announcementUntil = displayedScore = 0;

        for (int i = 0; i < 3; i++) hitUntil[i] = 0;
    }
    private static void SetFill(RectTransform rect, float amount) { rect.localScale = new Vector3(Mathf.Clamp01(amount), 1, 1); }

    private static string StageTitle(GameManager.GameState state)
    {
        switch (state)
        {
            case GameManager.GameState.Wave1: return "01 / FIRST CONTACT";
            case GameManager.GameState.Wave2: return "02 / ELEMENT SHIFT";
            case GameManager.GameState.Wave3: return "03 / CHAIN REACTION";
            case GameManager.GameState.Wave4: return "04 / THE LAST SIGNAL";
            case GameManager.GameState.ReturningToResult: return "RETURN / HOMEBOUND";
            case GameManager.GameState.BeforeStart: return "LAUNCH / SYSTEM ONLINE";
            default: return "TRANSIT / KEEP FIRING";
        }
    }

    private void OnDestroy() { if (font != null) Destroy(font); }
}
