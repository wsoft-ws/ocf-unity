#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// Run only in an isolated copy; never takes over the user's open editor/session.
// Unity -batchmode -projectPath <copy> -executeMethod ArcadeSmokeTest.Run -arcadeSmoke -logFile <log>
[InitializeOnLoad]
public static class ArcadeSmokeTest
{
    private const string Key = "Elementario.ArcadeSmoke";
    private static GameManager manager;
    private static int run;
    private static float runStart;
    private static float realStart;
    private static bool began;
    private static bool checkedHud;
    private static bool capturedFlight;
    private static bool capturedBoss;
    private static bool checkedCombo;
    private static int errors;
    private static int peakTargets;
    private static int lastStage;
    private static int stageMask;
    private static int finalScore;
    private static int finalKills;
    private static ShuttleSessionController testShuttle;
    private static readonly Dictionary<int, Vector3> fixedDebris = new Dictionary<int, Vector3>();
    private static readonly Dictionary<int, int> visibility = new Dictionary<int, int>();
    private static readonly Dictionary<int, Vector2> sidePositions = new Dictionary<int, Vector2>();
    private static int leftFlowSamples, rightFlowSamples, bossViews;
    private static bool crossedScreens;
    private static int motionFrame = -1, motionState = -1;
    private static float motionTime, minimumSpeed = float.PositiveInfinity;
    private static Vector3 motionPosition;
    private static readonly MethodInfo Fire = typeof(Shooter).GetMethod("ShootAtScreenPosition", BindingFlags.NonPublic | BindingFlags.Instance);

    static ArcadeSmokeTest()
    {
        if (SessionState.GetBool(Key, false) && Environment.GetCommandLineArgs().Contains("-arcadeSmoke"))
        {
            EditorApplication.update += Tick;
            Application.logMessageReceived += Log;
            realStart = (float)EditorApplication.timeSinceStartup;
        }
    }

    public static void Run()
    {
        string project = Path.GetFullPath(Path.Combine(Application.dataPath, "..")).Replace('\\', '/');
        if (!project.EndsWith("/Temp/ArcadeSmokeProject", StringComparison.Ordinal))
            throw new InvalidOperationException("Run smoke tests in Temp/ArcadeSmokeProject only.");
        EditorSceneManager.OpenScene("Assets/_project/Scenes/Game.unity");
        foreach (ShuttleSessionController shuttle in UnityEngine.Object.FindObjectsByType<ShuttleSessionController>(FindObjectsSortMode.None))
        {
            SerializedObject serialized = new SerializedObject(shuttle);
            serialized.FindProperty("startConnectionOnEnable").boolValue = false;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            shuttle.enabled = false;
        }
        SessionState.SetBool(Key, true);
        EditorApplication.update -= Tick;
        EditorApplication.update += Tick;
        Application.logMessageReceived -= Log;
        Application.logMessageReceived += Log;
        realStart = (float)EditorApplication.timeSinceStartup;
        EditorApplication.EnterPlaymode();
    }

    private static void Log(string message, string trace, LogType type)
    {
        // Unity 6 Search indexing can fail during a first import in batch mode.
        // This is an editor-only cache issue, not an exception from the game.
        if (trace.Contains("UnityEditor.Search.SearchDatabase")) return;
        if (type == LogType.Exception || type == LogType.Error || type == LogType.Assert) errors++;
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static void Tick()
    {
        if (!SessionState.GetBool(Key, false)) return;
        try
        {
            Assert(EditorApplication.timeSinceStartup - realStart < 180, "Smoke test exceeded wall-clock deadline.");
            if (!EditorApplication.isPlaying || EditorApplication.isCompiling) return;
            Application.runInBackground = true;
            EditorApplication.isPaused = false;
            EditorApplication.QueuePlayerLoopUpdate();
            if (manager == null) manager = UnityEngine.Object.FindFirstObjectByType<GameManager>();
            if (manager == null || manager.Mission == null || manager.Mission.Shooters[0] == null) return;
            Time.timeScale = 4f;
            if (!began)
            {
                manager.Mission.PersistBest = false;
                fixedDebris.Clear(); visibility.Clear(); sidePositions.Clear();
                motionFrame = motionState = -1;
                if (run == 2)
                {
                    testShuttle = UnityEngine.Object.FindFirstObjectByType<ShuttleSessionController>();
                    typeof(ShuttleSessionController).GetMethod("ResetSessionState", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(testShuttle, null);
                    typeof(ShuttleSessionController).GetField("currentSessionId", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(testShuttle, 4242);
                    manager.Mission.Shooters[0].ConfigureShuttlePod(testShuttle, 100, 0);
                    Assert(!manager.Mission.Shooters[1].HasShuttlePod && !manager.Mission.Shooters[2].HasShuttlePod,
                        "Previous session left phantom connected pods.");
                    for (int i = 1; i < 3; i++) manager.Mission.Shooters[i].ConfigureShuttlePod(testShuttle, 100 + i, 0);
                }
                Capture("lobby");
                Assert(manager.StartPreparedSession(), "Mission did not start from lobby.");
                began = true;
                runStart = Time.time;
                stageMask = 0;
                lastStage = -1;
                return;
            }
            MissionDirector mission = manager.Mission;
            peakTargets = Mathf.Max(peakTargets, mission.Targets.Count);
            Assert(mission.Targets.Count <= 181, "Active target budget exceeded.");
            Assert(Time.time - runStart < 125f, "Mission exceeded 125 seconds or stopped advancing.");
            VerifyWorldFlight(mission);
            Assert(mission.Targets.All(t => t == null || !t.IsThreat), "An enemy attack was spawned.");
            if (!checkedHud)
            {
                MissionHud[] huds = UnityEngine.Object.FindObjectsByType<MissionHud>(FindObjectsSortMode.None);
                Assert(huds.Length == 3, "Expected one HUD per output.");
                Assert(huds.Select(h => h.GetComponent<Canvas>().targetDisplay).Distinct().Count() == 3, "HUD outputs overlap.");
                checkedHud = true;
            }
            int stage = (int)manager.CurrentState;
            stageMask |= 1 << stage;
            if (stage != lastStage) { Debug.Log($"ARCADE TEST run={run} state={manager.CurrentState} elapsed={Time.time - runStart:F1}"); lastStage = stage; }
            if (!capturedFlight && manager.CurrentState == GameManager.GameState.Wave2 && manager.WaveProgress > 0.2f)
            { Capture("flight-port", 0); Capture("flight-forward", 1); Capture("flight-starboard", 2); capturedFlight = true; }
            if (!capturedBoss && manager.CurrentState == GameManager.GameState.Wave4 && mission.BossMaxHealth > 0)
            { Capture("boss", 1); capturedBoss = true; }

            if (run == 2)
            {
                // Route real Shuttle aim/shot payloads across station boundaries.
                // No network socket is opened by the disabled test controller.
                for (int i = 0; i < 3 && manager.CanShoot; i++)
                {
                    Shooter shooter = mission.Shooters[i];
                    int screen = (i + 1) % 3;
                    Camera camera = manager.GetPlayerCamera(screen);
                    MissionTarget target = mission.Targets.FirstOrDefault(t => t != null && t.VisibleOn(camera) && !t.Enemy.IsDead);
                    if (target == null || !shooter.CanFire) continue;
                    Vector3 point = camera.WorldToViewportPoint(target.Center);
                    string screenName = screen == 0 ? "left" : screen == 1 ? "center" : "right";
                    shooter.ReceiveShuttleAim(new ShuttleSessionController.AimEventData {
                        podId = 100 + i, x = point.x, y = point.y, screen = screenName, valid = true });
                    shooter.ReceiveShuttleShot(new ShuttleSessionController.ShotEventData {
                        podId = 100 + i, x = point.x, y = point.y, screen = screenName, valid = true, warheadId = 0 });
                    Assert(shooter.ArcadeAimScreen == screen, "Cross-screen reticle selected the wrong output.");
                }
                if (Time.time - runStart < 11f) return;
                for (int i = 0; i < 3; i++)
                    Assert(mission.Kills[i] > 0 && mission.Hits[i] > 0 && manager.GetScore(i) > 0, "Shuttle routing did not score for player " + i);
                Assert(leftFlowSamples > 10 && rightFlowSamples > 10 && crossedScreens,
                    "Did not observe world debris flowing rearwards on both sides and crossing between screens.");
                Assert(bossViews == 7, "The single UFO did not traverse all three views.");
                Capture("cooperative");
                typeof(ShuttleSessionController).GetField("currentSessionId", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(testShuttle, -1);
                manager.ResetGame();
                Assert(!mission.Running && mission.Targets.Count == 0 && manager.GetScore(0) == 0, "Mid-run replay cleanup failed.");
                Assert(errors == 0, $"Observed {errors} runtime errors.");
                Directory.CreateDirectory("ArcadeReports");
                File.WriteAllText("ArcadeReports/report.txt", $"PASS\nIdle and autoplay runs completed.\nWorld-fixed debris and continuous forward flight verified.\nPort/starboard rearward flow and cross-screen continuity verified.\nNo enemy attacks or game-over; idle run reached final battle.\nSingle UFO traversed all three screens and was defeated.\nReal projectile hits, combo and all three Shuttle input routes verified.\nReplay cleanup verified.\nMinimum sampled flight speed: {minimumSpeed:F2}\nPeak targets: {peakTargets}\nScore: {finalScore}\nKills: {finalKills}\nRuntime errors: {errors}\n");
                Finish(0);
                return;
            }

            if (run == 1 && manager.CanShoot && manager.CurrentState != GameManager.GameState.ReturningToResult)
            {
                Shooter shooter = mission.Shooters[0];
                // Exercise real projectile physics, including homing and split modes.
                int mode = manager.CurrentState == GameManager.GameState.Wave4 ? 2 :
                    manager.CurrentState == GameManager.GameState.Wave1 ? 0 :
                    manager.CurrentState == GameManager.GameState.Wave2 ? 1 : 3;
                shooter.SetExternalEffectMode(mode);
                Camera camera = manager.GetPlayerCamera(0);
                MissionTarget target = mission.Targets.Where(t => t != null && t.VisibleOn(camera) && !t.Enemy.IsDead)
                    .OrderByDescending(t => t.IsThreat).ThenByDescending(t => t.IsBoss).ThenBy(t => Vector3.Distance(camera.transform.position, t.Center)).FirstOrDefault();
                if (target != null && shooter.CanFire)
                {
                    Vector3 point = camera.WorldToScreenPoint(target.Center);
                    Fire.Invoke(shooter, new object[] { camera, new Vector2(point.x, point.y) });
                }
                if (mission.Combos[0] >= 5)
                {
                    Assert(mission.ComboMultiplier(0) >= 2, "Five kills did not activate the combo multiplier.");
                    checkedCombo = true;
                }
            }
            if (manager.CurrentState != GameManager.GameState.Result) return;
            Assert((stageMask & (1 << (int)GameManager.GameState.Wave4)) != 0, "Skipped final battle.");
            Assert((stageMask & (1 << (int)GameManager.GameState.ReturningToResult)) != 0, "Skipped return animation.");
            if (run == 0)
            {
                Assert(!mission.BossDefeated && mission.TeamScore == 0, "Idle run should finish without a false victory.");
                Capture("result-idle");
                manager.ResetGame();
                run++;
                began = false;
            }
            else
            {
                Assert(mission.Shots[0] > 0 && mission.Hits[0] > 0 && mission.Kills[0] > 0, "Real shooting did not produce hits, kills and scores.");
                Assert(mission.BossDefeated, "Autoplay could not defeat the UFO.");
                Assert(checkedCombo && mission.ComboMultiplier(0) >= 1, "Combo scoring was not exercised.");
                Capture("result-clear");
                finalScore = mission.TeamScore;
                finalKills = mission.TeamKills;
                manager.ResetGame();
                Assert(!mission.Running && mission.Targets.Count == 0 && manager.GetScore(0) == 0, "Replay cleanup failed.");
                run++;
                began = false;
            }
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            Directory.CreateDirectory("ArcadeReports");
            File.WriteAllText("ArcadeReports/report.txt", "FAIL\n" + exception);
            Finish(1);
        }
    }

    private static void VerifyWorldFlight(MissionDirector mission)
    {
        int state = (int)manager.CurrentState;
        bool moving = manager.CanShoot && manager.CurrentState != GameManager.GameState.ReturningToResult;
        if (Time.frameCount != motionFrame)
        {
            float elapsed = Time.time - motionTime;
            if (moving && state == motionState && elapsed > 0.001f)
            {
                float speed = Vector3.Distance(manager.CameraParent.position, motionPosition) / elapsed;
                Assert(speed > manager.FlightSpeed * 0.5f, $"Ship stopped moving forward during flight/turn: {speed:F2} m/s, dt={elapsed:F3}, state={manager.CurrentState}.");
                minimumSpeed = Mathf.Min(minimumSpeed, speed);
            }
            motionFrame = Time.frameCount;
            motionTime = Time.time;
            motionPosition = manager.CameraParent.position;
            motionState = moving ? state : -1;
        }
        foreach (MissionTarget target in mission.Targets)
        {
            if (target == null) continue;
            int id = target.GetInstanceID();
            int mask = visibility.TryGetValue(id, out int previousMask) ? previousMask : 0;
            for (int i = 0; i < 3; i++) if (target.VisibleOn(manager.GetPlayerCamera(i))) mask |= 1 << i;
            visibility[id] = mask;
            if (target.IsBoss) { bossViews |= mask; continue; }
            if (target.IsThreat) continue;
            if (fixedDebris.TryGetValue(id, out Vector3 previous))
                Assert(Vector3.Distance(previous, target.Center) < 0.01f, "Ordinary debris followed the camera instead of staying in world space.");
            fixedDebris[id] = target.Center;
            if ((mask & 2) != 0 && (mask & 5) != 0) crossedScreens = true;
            if (manager.CurrentState != GameManager.GameState.Wave1) continue;
            Camera port = manager.GetPlayerCamera(0), starboard = manager.GetPlayerCamera(2);
            Vector2 positions = new Vector2(port.WorldToViewportPoint(target.Center).x, starboard.WorldToViewportPoint(target.Center).x);
            if (sidePositions.TryGetValue(id, out Vector2 old))
            {
                if (target.VisibleOn(port) && positions.x < old.x - 0.0001f) leftFlowSamples++;
                if (target.VisibleOn(starboard) && positions.y > old.y + 0.0001f) rightFlowSamples++;
            }
            sidePositions[id] = positions;
        }
    }

    private static void Capture(string name, int screen = 0)
    {
        foreach (MissionHud hud in UnityEngine.Object.FindObjectsByType<MissionHud>(FindObjectsSortMode.None))
            hud.SendMessage("Update", SendMessageOptions.DontRequireReceiver);
        Directory.CreateDirectory("ArcadeReports");
        Camera camera = manager.GetPlayerCamera(screen);
        RenderTexture render = new RenderTexture(1920, 1080, 24);
        RenderTexture oldTarget = camera.targetTexture;
        RenderTexture oldActive = RenderTexture.active;
        Canvas[] canvases = UnityEngine.Object.FindObjectsByType<MissionHud>(FindObjectsSortMode.None)
            .Where(h => h.Player == screen).Select(h => h.GetComponent<Canvas>()).ToArray();
        foreach (Canvas canvas in canvases)
        {
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 1f;
        }
        Canvas.ForceUpdateCanvases();
        camera.targetTexture = render;
        camera.Render();
        RenderTexture.active = render;
        Texture2D image = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
        image.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
        image.Apply();
        File.WriteAllBytes("ArcadeReports/" + name + ".png", image.EncodeToPNG());
        camera.targetTexture = oldTarget;
        RenderTexture.active = oldActive;
        foreach (Canvas canvas in canvases) canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        UnityEngine.Object.DestroyImmediate(image);
        render.Release();
        UnityEngine.Object.DestroyImmediate(render);
    }

    private static void Finish(int code)
    {
        SessionState.SetBool(Key, false);
        Time.timeScale = 1f;
        EditorApplication.update -= Tick;
        Application.logMessageReceived -= Log;
        EditorApplication.Exit(code);
    }
}
#endif
