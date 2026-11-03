using Sentry.Unity;
using UnityEngine;

/// <summary>
/// 起動時にSentry(Bugsink)を初期化し、未処理例外やエラーログを送信する。
/// </summary>
public static class SentryBootstrap
{
    private const string Dsn = "https://6374464d0ec54408bb7dec96579c9860@bugsink.wsnet.jp/6";

    // SDK側のプラットフォーム設定(SubsystemRegistration)の後、最初のシーン読み込み前に初期化する
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Initialize()
    {
        SentrySdk.Init(options =>
        {
            options.Dsn = Dsn;
            options.Release = $"{Application.productName}@{Application.version}";
            options.Environment = Application.isEditor ? "editor" : (Debug.isDebugBuild ? "development" : "production");
            // Debug.LogError / 未処理例外をイベントとして送信する(既定値)
            options.AttachStacktrace = true;
            // Bugsinkはパフォーマンス計測やセッションに非対応のため無効化
            options.TracesSampleRate = 0;
            options.AutoSessionTracking = false;
        });
    }
}
