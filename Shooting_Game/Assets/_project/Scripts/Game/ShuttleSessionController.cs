using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// ShuttleとUnityのセッション通信を管理します。
///
/// TCP:
///   shuttle.exeが待受側です。
///   UnityからShuttleのTCPポートへ接続します。
///
/// UDP:
///   受信ポートはOSに自動割当させます(固定ポートにするとshuttle.exeと同じPCで動かす場合に競合するため)。
///   割り当てられたポート番号はsession_readyでShuttleへ通知し、Shuttleはそのポート宛にaim/shotを送ります。
/// </summary>
public sealed class ShuttleSessionController : MonoBehaviour
{
    [Serializable]
    public sealed class AimReceivedEvent : UnityEvent<AimEventData> { }

    [Serializable]
    public sealed class ShotReceivedEvent : UnityEvent<ShotEventData> { }

    [Serializable]
    public sealed class AimEventData
    {
        public int podId;
        public float x;
        public float y;
        public string screen;
        public bool valid;
    }

    [Serializable]
    public sealed class ShotEventData
    {
        public int podId;
        public int shotId;
        public int warheadId;
        public float x;
        public float y;
        public string screen;
        public bool valid;
    }

    [Serializable]
    public sealed class WarheadPreparedEvent : UnityEvent<int, int, int> { }

    [Header("参照")]
    [SerializeField] private GameManager gameManager;
    [SerializeField] private Shooter[] shooters = new Shooter[3];

    [Header("ShuttleへのTCP接続")]
    [Tooltip("shuttle.exeが同じPCなら127.0.0.1を指定します。")]
    [SerializeField] private string shuttleHost = "127.0.0.1";

    [SerializeField, Min(1)] private int shuttleTcpPort = 5001;

    [Tooltip("TCP切断後に自動で再接続します。")]
    [SerializeField] private bool reconnectTcpAutomatically = true;

    [SerializeField, Min(0.1f)] private float reconnectIntervalSeconds = 1f;

    [Header("Unity側のUDP受信")]
    [Tooltip("Shuttleがaim/shotをUDPでUnityへ送る場合だけ有効にします。")]
    [SerializeField] private bool enableUdpReceive = true;

    [Tooltip("実行時にOSが割り当てたUDP受信ポート。表示専用で、Inspectorでの指定はできません。")]
    [SerializeField] private int unityUdpReceivePort;

    [Header("自動開始")]
    [SerializeField] private bool startConnectionOnEnable = true;

    [Tooltip("session_prepareの設定完了後、ゲームを開始します。")]
    [SerializeField] private bool startGameAfterPrepare = true;

    [Header("プレショー音")]
    [Tooltip("session_ready(success)を送る前に再生するAパートです。")]
    [SerializeField] private AudioClip preshowPartASound;
    [Tooltip("session_ready(success)送信の3秒後に再生し、終了後に上昇演出を開始するBパートです。")]
    [SerializeField] private AudioClip preshowPartBSound;
    [SerializeField] private AudioSource preshowSource;
    [SerializeField, Range(0f, 6f)] private float preshowVolume = 4f;
    [SerializeField, Min(0f)] private float preshowPartBDelaySeconds = 3f;

    [Header("受信イベント")]
    [Tooltip("playerIndex, podId, warheadId")]
    [SerializeField] private WarheadPreparedEvent onWarheadPrepared = new WarheadPreparedEvent();
    [SerializeField] private AimReceivedEvent onAimReceived = new AimReceivedEvent();
    [SerializeField] private ShotReceivedEvent onShotReceived = new ShotReceivedEvent();

    [Header("通信ログ")]
    [Tooltip("送受信したJSONと接続状態をUnity Consoleへ表示します。")]
    [SerializeField] private bool logToConsole = true;

    [Tooltip("送受信したJSONと接続状態をファイルへ追記します。")]
    [SerializeField] private bool logToFile = true;

    [Tooltip("保存するログファイル名。Application.persistentDataPath内に作成します。")]
    [SerializeField] private string logFileName = "ShuttleCommunication.log";

    [Tooltip("実行時に使用しているログファイルの絶対パス")]
    [SerializeField] private string currentLogFilePath;

    [Header("現在の通信状態")]
    [SerializeField] private bool isRunning;
    [SerializeField] private bool tcpConnected;
    [SerializeField] private bool udpReceiving;
    [SerializeField] private int currentSessionId = -1;
    [SerializeField] private int connectedPodCount;
    [SerializeField] private string connectedTcpEndpoint;
    [SerializeField, TextArea] private string lastCommunicationError;

    public bool IsListening => isRunning;
    public bool IsRunning => isRunning;
    public bool TcpConnected => tcpConnected;
    public bool UdpReceiving => udpReceiving;
    public int CurrentSessionId => currentSessionId;

    private readonly ConcurrentQueue<Action> mainThreadActions =
        new ConcurrentQueue<Action>();

    // Keep one pending position per pod instead of replaying every received position.
    private readonly Dictionary<int, AimMessage> pendingAims =
        new Dictionary<int, AimMessage>();

    private readonly Dictionary<int, PodRuntimeState> podsById =
        new Dictionary<int, PodRuntimeState>();

    private readonly object tcpSendLock = new object();
    private readonly object tcpClientLock = new object();
    private readonly object logFileLock = new object();

    private CancellationTokenSource cancellation;
    private TcpClient tcpClient;
    private StreamReader tcpReader;
    private StreamWriter tcpWriter;
    private UdpClient udpClient;
    private Task tcpConnectionTask;
    private Task udpReceiveTask;
    private Coroutine preparingCoroutine;
    // A/Bパートの再生および上昇開始待ち中のsid。準備中でなければ-1。
    private int preparingSessionId = -1;
    // session_ready(success)送信後、上昇演出を開始するまで保護するsid。該当しなければ-1。
    private int acknowledgedSessionId = -1;

    private void Awake()
    {
        // フォーカスがShuttle等の別ウィンドウにあってもプレイヤーループを止めない。
        // 止まるとTCP接続・受信の継続やsession_prepareの処理(Update経由)が進まず、
        // Unityをクリックするまで準備が完了しなくなる。
        Application.runInBackground = true;

        ConfigureLogFilePath();

        if (gameManager == null)
            gameManager = FindFirstObjectByType<GameManager>();

        if (shooters == null || shooters.Length == 0)
            shooters = FindObjectsByType<Shooter>(FindObjectsSortMode.None);
    }

    private void OnEnable()
    {
        if (startConnectionOnEnable)
            StartListening();
    }

    private void Update()
    {
        while (mainThreadActions.TryDequeue(out Action action))
        {
            try
            {
                action?.Invoke();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
            }
        }
    }

    private void OnDisable()
    {
        StopListening();
    }

    private void OnDestroy()
    {
        StopListening();
    }

    /// <summary>
    /// 既存シーンとの互換性のため名前を維持しています。
    /// 実際には待受開始ではなく、ShuttleへのTCP接続を開始します。
    /// </summary>
    public void StartListening()
    {
        if (isRunning)
            return;

        cancellation = new CancellationTokenSource();
        isRunning = true;
        tcpConnected = false;
        udpReceiving = false;
        connectedTcpEndpoint = string.Empty;
        lastCommunicationError = string.Empty;

        tcpConnectionTask = ConnectTcpLoopAsync(cancellation.Token);

        if (enableUdpReceive)
            TryStartUdpReceiver(cancellation.Token);

        Debug.Log(
            $"Shuttleへの接続処理を開始しました。TCP={shuttleHost}:{shuttleTcpPort}, " +
            $"UDP受信={(enableUdpReceive ? unityUdpReceivePort.ToString() : "無効")}",
            this);
    }

    public void StopListening()
    {
        if (!isRunning && cancellation == null)
            return;

        isRunning = false;
        tcpConnected = false;
        udpReceiving = false;
        connectedTcpEndpoint = string.Empty;

        try { cancellation?.Cancel(); } catch { }
        try { udpClient?.Close(); } catch { }

        CloseCurrentTcpConnection();

        udpClient = null;

        try { cancellation?.Dispose(); } catch { }
        cancellation = null;
    }

    public void RestartConnection()
    {
        StopListening();
        StartListening();
    }

    private async Task ConnectTcpLoopAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            TcpClient client = null;
            try
            {
                client = new TcpClient();
                client.NoDelay = true;

                WriteCommunicationLog(
                    "TCP CONNECT",
                    $"接続開始 {shuttleHost}:{shuttleTcpPort}");

                // メインスレッドに戻さない。戻すとUnityのプレイヤーループが動いていない間、接続・受信が止まる。
                await client.ConnectAsync(shuttleHost, shuttleTcpPort).ConfigureAwait(false);

                if (token.IsCancellationRequested)
                {
                    client.Close();
                    client = null;
                    break;
                }

                NetworkStream stream = client.GetStream();
                StreamReader reader = new StreamReader(
                    stream,
                    new UTF8Encoding(false));

                StreamWriter writer = new StreamWriter(
                    stream,
                    new UTF8Encoding(false))
                {
                    AutoFlush = true,
                    NewLine = "\n"
                };

                lock (tcpClientLock)
                {
                    CloseCurrentTcpConnectionWithoutLock();
                    tcpClient = client;
                    client = null;
                    tcpReader = reader;
                    tcpWriter = writer;
                    tcpConnected = true;
                    connectedTcpEndpoint = $"{shuttleHost}:{shuttleTcpPort}";
                }

                lastCommunicationError = string.Empty;

                EnqueueMainThread(() =>
                    Debug.Log(
                        $"ShuttleへTCP接続しました。{shuttleHost}:{shuttleTcpPort}",
                        this));

                await ReceiveTcpLinesAsync(reader, token).ConfigureAwait(false);
            }
            catch (ObjectDisposedException) when (token.IsCancellationRequested)
            {
                break;
            }
            catch (SocketException exception)
            {
                if (!token.IsCancellationRequested)
                    ReportConnectionFailure(exception);
            }
            catch (IOException exception)
            {
                if (!token.IsCancellationRequested)
                    ReportConnectionFailure(exception);
            }
            catch (Exception exception)
            {
                if (!token.IsCancellationRequested)
                    ReportBackgroundError("TCP通信エラー", exception);
            }
            finally
            {
                // 接続に失敗したクライアントはtcpClientに入らないため、ここで破棄する。
                try { client?.Close(); } catch { }
                CloseCurrentTcpConnection();
            }

            if (!reconnectTcpAutomatically || token.IsCancellationRequested)
                break;

            await DelaySeconds(reconnectIntervalSeconds, token).ConfigureAwait(false);
        }
    }

    private async Task ReceiveTcpLinesAsync(
        StreamReader reader,
        CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            string line = await reader.ReadLineAsync().ConfigureAwait(false);

            if (line == null)
                break;

            if (string.IsNullOrWhiteSpace(line))
                continue;

            WriteCommunicationLog("TCP RECEIVE", line);
            ProcessIncomingJson(line, true);
        }
    }

    private void TryStartUdpReceiver(CancellationToken token)
    {
        try
        {
            udpClient = new UdpClient(0);
            unityUdpReceivePort = ((IPEndPoint)udpClient.Client.LocalEndPoint).Port;
            udpReceiving = true;
            udpReceiveTask = ReceiveUdpAsync(token);

            Debug.Log(
                $"UnityのUDP受信を開始しました。UDP/{unityUdpReceivePort}",
                this);
        }
        catch (Exception exception)
        {
            udpReceiving = false;
            lastCommunicationError =
                $"UDP/{unityUdpReceivePort}: {exception.Message}";

            Debug.LogError(
                $"UnityのUDP受信開始に失敗しました。UDP/{unityUdpReceivePort}\n{exception}",
                this);
        }
    }

    private async Task ReceiveUdpAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested && udpClient != null)
        {
            try
            {
                // Drain incoming input independently of the render frame rate.
                // Unity object updates are dispatched through mainThreadActions below.
                UdpReceiveResult result = await udpClient.ReceiveAsync().ConfigureAwait(false);
                string json = Encoding.UTF8.GetString(result.Buffer).Trim();

                if (!string.IsNullOrWhiteSpace(json))
                {
                    WriteCommunicationLog(
                        "UDP RECEIVE",
                        $"From={result.RemoteEndPoint} {json}");
                    ProcessIncomingJson(json, false);
                }
            }
            catch (ObjectDisposedException) when (token.IsCancellationRequested)
            {
                break;
            }
            catch (SocketException) when (token.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                if (!token.IsCancellationRequested)
                    ReportBackgroundError("UDP通信エラー", exception);

                await DelaySeconds(0.5f, token);
            }
        }
    }

    private void ProcessIncomingJson(string json, bool receivedByTcp)
    {
        try
        {
            MessageHeader header = JsonUtility.FromJson<MessageHeader>(json);

            if (header == null || string.IsNullOrWhiteSpace(header.type))
            {
                EnqueueMainThread(() =>
                    Debug.LogWarning($"typeがないJSONを破棄しました: {json}", this));
                return;
            }

            switch (header.type)
            {
                case "session_prepare":
                    if (!receivedByTcp)
                    {
                        EnqueueMainThread(() =>
                            Debug.LogWarning(
                                "session_prepareをUDPで受信したため破棄しました。",
                                this));
                        return;
                    }
                    HandleSessionPrepare(
                        JsonUtility.FromJson<SessionPrepareMessage>(json));
                    break;

                case "aim":
                    HandleAim(JsonUtility.FromJson<AimMessage>(json));
                    break;

                case "shot":
                    HandleShot(JsonUtility.FromJson<ShotMessage>(json));
                    break;

                case "session_end_ack":
                    if (!receivedByTcp)
                        return;
                    HandleSessionEndAck(
                        JsonUtility.FromJson<SessionEndAckMessage>(json));
                    break;

                default:
                    EnqueueMainThread(() =>
                        Debug.LogWarning(
                            $"未対応のメッセージtypeです: {header.type}",
                            this));
                    break;
            }
        }
        catch (Exception exception)
        {
            EnqueueMainThread(() =>
                Debug.LogError(
                    $"受信JSONの解析に失敗しました。JSON: {json}\n{exception}",
                    this));
        }
    }

    private void HandleSessionPrepare(SessionPrepareMessage message)
    {
        EnqueueMainThread(() =>
        {
            if (message == null || message.sid < 0)
            {
                SendSessionReady(message != null ? message.sid : -1, false);
                return;
            }

            // session_ready(success)済みのセッションは、Bパート再生と上昇開始まで置き換えない。
            // この間はGameManagerがまだPreparation/Noneのため、CanStartPreparedGameだけでは保護できない。
            if (acknowledgedSessionId >= 0 && message.sid != acknowledgedSessionId)
            {
                Debug.LogWarning(
                    $"session_ready送信済みのセッションを保護するため、別SIDのsession_prepareを拒否しました。" +
                    $"acknowledgedSid={acknowledgedSessionId}, sid={message.sid}",
                    this);
                SendSessionReady(message.sid, false);
                return;
            }

            // プレショー中に同じsession_prepareが再送された場合は、進行中の準備をそのまま使う。
            if (preparingSessionId >= 0 && preparingSessionId == message.sid)
            {
                Debug.LogWarning(
                    $"準備中のsession_prepareを再度受信したため無視しました。sid={message.sid}",
                    this);
                return;
            }

            // ゲームを開始できない状態(プレイ中やポストショー中など)なら、現在のセッションには触れずに失敗を返す。
            if (startGameAfterPrepare && !CanStartPreparedGame())
            {
                Debug.LogWarning(
                    $"GameManagerが開始可能な状態ではないため、session_readyで失敗を返します。sid={message.sid}",
                    this);
                SendSessionReady(message.sid, false);
                return;
            }

            // 別のsidで準備し直す場合は、進行中の準備を取り消してから新しい準備を始める。
            StopPreparing();
            ResetSessionState();
            currentSessionId = message.sid;

            PodPrepareData[] receivedPods =
                message.pods ?? Array.Empty<PodPrepareData>();

            int count = Mathf.Min(3, receivedPods.Length);

            for (int playerIndex = 0; playerIndex < count; playerIndex++)
            {
                PodPrepareData pod = receivedPods[playerIndex];

                if (pod == null || podsById.ContainsKey(pod.id))
                    continue;

                PodRuntimeState state = new PodRuntimeState
                {
                    PodId = pod.id,
                    PlayerIndex = playerIndex,
                    WarheadId = Mathf.Max(0, pod.warheadId)
                };

                podsById.Add(state.PodId, state);

                Shooter shooter = FindShooterByPlayerIndex(state.PlayerIndex);
                if (shooter != null)
                {
                    shooter.ConfigureShuttlePod(
                        this,
                        state.PodId,
                        state.WarheadId);
                }

                onWarheadPrepared.Invoke(
                    state.PlayerIndex,
                    state.PodId,
                    state.WarheadId);
            }

            connectedPodCount = podsById.Count;
            bool success = connectedPodCount > 0 && connectedPodCount <= 3;

            if (success)
            {
                preparingSessionId = currentSessionId;
                preparingCoroutine = StartCoroutine(PlayPreshowThenSendSessionReady(currentSessionId));
            }
            else
                SendSessionReady(currentSessionId, false);
        });
    }

    private void HandleAim(AimMessage message)
    {
        if (!IsMessageForCurrentSession(message?.sid ?? -1))
            return;

        int podId = message.podId;
        lock (pendingAims)
        {
            if (pendingAims.TryGetValue(podId, out AimMessage previous))
            {
                if (previous.sid != message.sid || message.seq > previous.seq)
                    pendingAims[podId] = message;
                return;
            }

            pendingAims[podId] = message;
        }

        EnqueueMainThread(() =>
        {
            lock (pendingAims)
            {
                if (!pendingAims.TryGetValue(podId, out message))
                    return;
                pendingAims.Remove(podId);
            }

            if (!IsMessageForCurrentSession(message.sid))
                return;

            if (!TryGetPod(message.podId, out PodRuntimeState pod))
                return;

            if (message.seq <= pod.LastPointerSequence)
                return;

            pod.LastPointerSequence = message.seq;

            AimEventData eventData = new AimEventData
            {
                podId = pod.PodId,
                x = Mathf.Clamp01(message.x),
                y = Mathf.Clamp01(message.y),
                screen = NormalizeScreen(message.screen),
                valid = message.valid
            };

            Shooter shooter = FindShooterByPodId(pod.PodId);
            if (shooter != null)
                shooter.ReceiveShuttleAim(eventData);

            onAimReceived.Invoke(eventData);
        });
    }

    private void HandleShot(ShotMessage message)
    {
        if (!IsMessageForCurrentSession(message?.sid ?? -1))
            return;

        EnqueueMainThread(() =>
        {
            if (!TryGetPod(message.podId, out PodRuntimeState pod))
                return;

            if (message.seq <= pod.LastShotSequence)
                return;

            if (!pod.ProcessedShotIds.Add(message.shotId))
                return;

            pod.LastShotSequence = message.seq;
            pod.ShotsFired++;
            pod.WarheadId = Mathf.Max(0, message.warheadId);
            bool updatePointer = message.seq > pod.LastPointerSequence;
            if (updatePointer)
                pod.LastPointerSequence = message.seq;

            ShotEventData eventData = new ShotEventData
            {
                podId = pod.PodId,
                shotId = message.shotId,
                warheadId = pod.WarheadId,
                x = Mathf.Clamp01(message.x),
                y = Mathf.Clamp01(message.y),
                screen = NormalizeScreen(message.screen),
                valid = message.valid
            };

            Shooter shooter = FindShooterByPodId(pod.PodId);
            if (shooter != null)
                shooter.ReceiveShuttleShot(eventData, updatePointer);

            onShotReceived.Invoke(eventData);
        });
    }

    private void HandleSessionEndAck(SessionEndAckMessage message)
    {
        EnqueueMainThread(() =>
        {
            if (message == null || message.sid != currentSessionId)
                return;

            if (message.success)
            {
                Debug.Log(
                    $"セッション終了がShuttleに承認されました。sid={message.sid}",
                    this);
                ResetSessionState();
            }
            else
            {
                Debug.LogError(
                    $"セッション終了登録に失敗しました。sid={message.sid}, " +
                    $"error={message.error}",
                    this);
            }
        });
    }

    /// <summary>
    /// スペースキーでのデバッグ開始時など、Shuttle通信を介さずにプレショー音を鳴らしてから
    /// 処理を続けたい場合に呼び出します。
    /// </summary>
    public void PlayPreshowThen(Action onComplete)
    {
        StartCoroutine(PlayPreshowThenInvoke(onComplete));
    }

    private IEnumerator PlayPreshowThenInvoke(Action onComplete)
    {
        yield return PlayPreshowRoutine();
        onComplete?.Invoke();
    }

    private IEnumerator PlayPreshowThenSendSessionReady(int sid)
    {
        // Aパートが完了した時点で、Shuttleに入力送信先を知らせる。
        yield return PlayPreshowPart(preshowPartASound);

        // Aパートの間に状態が変わった場合は、successを送らない。
        if (startGameAfterPrepare && !CanStartPreparedGame())
        {
            if (currentSessionId == sid)
                ResetSessionState();

            preparingCoroutine = null;
            preparingSessionId = -1;
            SendSessionReady(sid, false);
            yield break;
        }

        acknowledgedSessionId = sid;
        SendSessionReady(sid, true);

        yield return new WaitForSecondsRealtime(preshowPartBDelaySeconds);
        yield return PlayPreshowPart(preshowPartBSound);

        // Bパートの終了後に、既存の上昇演出からゲームを開始する。
        if (startGameAfterPrepare && !StartPreparedGame())
        {
            Debug.LogWarning(
                "Bパート再生中にゲーム開始条件が変わったため、上昇演出を開始できませんでした。",
                this);

            if (currentSessionId == sid)
                ResetSessionState();
        }

        preparingCoroutine = null;
        preparingSessionId = -1;
        acknowledgedSessionId = -1;
    }

    private void StopPreparing()
    {
        if (preparingSessionId >= 0 && preparingCoroutine != null)
        {
            StopCoroutine(preparingCoroutine);
            if (preshowSource != null)
                preshowSource.Stop();
        }

        preparingCoroutine = null;
        preparingSessionId = -1;
    }

    private bool CanStartPreparedGame()
    {
        return gameManager != null && gameManager.CanStartPreparedSession;
    }

    private IEnumerator PlayPreshowRoutine()
    {
        yield return PlayPreshowPart(preshowPartASound);
        yield return new WaitForSecondsRealtime(preshowPartBDelaySeconds);
        yield return PlayPreshowPart(preshowPartBSound);
    }

    private IEnumerator PlayPreshowPart(AudioClip clip)
    {
        if (clip == null)
            yield break;

        if (preshowSource == null)
            preshowSource = gameObject.AddComponent<AudioSource>();

        preshowSource.playOnAwake = false;
        preshowSource.loop = false;
        preshowSource.spatialBlend = 0;
        preshowSource.volume = preshowVolume;
        preshowSource.clip = clip;
        preshowSource.Play();

        yield return new WaitWhile(() => preshowSource.isPlaying);
    }

    private bool StartPreparedGame()
    {
        if (gameManager == null)
        {
            Debug.LogError("GameManagerが設定されていません。", this);
            return false;
        }

        bool started = gameManager.StartPreparedSession();
        if (!started)
        {
            Debug.LogWarning(
                "GameManagerは現在の状態ではセッションを開始できませんでした。",
                this);
        }

        return started;
    }

    public void SendElementario(int podId, int newWarheadId)
    {
        if (!TryGetPod(podId, out PodRuntimeState pod))
            return;

        pod.WarheadId = Mathf.Max(0, newWarheadId);

        SendTcpJson(new ElementarioMessage
        {
            type = "elementario",
            sid = currentSessionId,
            podId = podId,
            warheadId = pod.WarheadId
        });
    }

    public void RecordShotHit(int podId, string hitKind)
    {
        if (!TryGetPod(podId, out PodRuntimeState pod))
            return;

        pod.ShotsHit++;

        string normalizedKind = string.IsNullOrWhiteSpace(hitKind)
            ? "unknown"
            : hitKind.Trim();

        if (pod.HitCounts.TryGetValue(normalizedKind, out int count))
            pod.HitCounts[normalizedKind] = count + 1;
        else
            pod.HitCounts.Add(normalizedKind, 1);
    }

    public void SendSessionEndCompleted()
    {
        SendSessionEnd("completed");
    }

    public void SendSessionEndError()
    {
        SendSessionEnd("error");
    }

    public void SendSessionEnd(string reason)
    {
        if (currentSessionId < 0)
            return;

        List<PodResultData> results = new List<PodResultData>();

        foreach (PodRuntimeState pod in podsById.Values)
        {
            List<HitCountData> hits = new List<HitCountData>();

            foreach (KeyValuePair<string, int> pair in pod.HitCounts)
            {
                hits.Add(new HitCountData
                {
                    kind = pair.Key,
                    count = pair.Value
                });
            }

            int score = gameManager != null
                ? gameManager.GetScore(pod.PlayerIndex)
                : 0;

            results.Add(new PodResultData
            {
                podId = pod.PodId,
                score = score,
                shotsFired = pod.ShotsFired,
                shotsHit = pod.ShotsHit,
                hits = hits.ToArray()
            });
        }

        SendTcpJson(new SessionEndMessage
        {
            type = "session_end",
            sid = currentSessionId,
            reason = reason == "error" ? "error" : "completed",
            pods = results.ToArray()
        });
    }

    private void SendSessionReady(int sid, bool success)
    {
        SendTcpJson(new SessionReadyMessage
        {
            type = "session_ready",
            sid = sid,
            success = success,
            udpPort = udpReceiving ? unityUdpReceivePort : 0
        });
    }

    private void SendTcpJson(object message)
    {
        if (message == null)
            return;

        string json = JsonUtility.ToJson(message);

        Task.Run(() =>
        {
            lock (tcpSendLock)
            {
                try
                {
                    StreamWriter writer;

                    lock (tcpClientLock)
                        writer = tcpWriter;

                    if (!tcpConnected || writer == null)
                    {
                        EnqueueMainThread(() =>
                            Debug.LogWarning(
                                $"TCP未接続のため送信できませんでした: {json}",
                                this));
                        return;
                    }

                    writer.WriteLine(json);
                    writer.Flush();
                    WriteCommunicationLog("TCP SEND", json);
                }
                catch (Exception exception)
                {
                    ReportBackgroundError("TCP送信エラー", exception);
                }
            }
        });
    }

    private Shooter FindShooterByPlayerIndex(int playerIndex)
    {
        if (shooters == null)
            return null;

        foreach (Shooter shooter in shooters)
        {
            if (shooter != null && shooter.PlayerIndex == playerIndex)
                return shooter;
        }

        return null;
    }

    private Shooter FindShooterByPodId(int podId)
    {
        if (shooters == null)
            return null;

        foreach (Shooter shooter in shooters)
        {
            if (shooter != null && shooter.PodId == podId)
                return shooter;
        }

        return null;
    }

    private bool TryGetPod(int podId, out PodRuntimeState pod)
    {
        return podsById.TryGetValue(podId, out pod);
    }

    private bool IsMessageForCurrentSession(int sid)
    {
        return currentSessionId >= 0 && sid == currentSessionId;
    }

    private static string NormalizeScreen(string screen)
    {
        switch (screen)
        {
            case "left":
            case "center":
            case "right":
                return screen;
            default:
                return "center";
        }
    }

    private void ResetSessionState()
    {
        lock (pendingAims)
            pendingAims.Clear();

        if (shooters != null)
        {
            foreach (Shooter shooter in shooters)
                if (shooter != null)
                    shooter.ClearShuttlePod();
        }

        podsById.Clear();
        connectedPodCount = 0;
        currentSessionId = -1;
        acknowledgedSessionId = -1;
    }

    private void CloseCurrentTcpConnection()
    {
        lock (tcpClientLock)
            CloseCurrentTcpConnectionWithoutLock();
    }

    private void CloseCurrentTcpConnectionWithoutLock()
    {
        tcpConnected = false;
        connectedTcpEndpoint = string.Empty;

        try { tcpReader?.Dispose(); } catch { }
        try { tcpWriter?.Dispose(); } catch { }
        try { tcpClient?.Close(); } catch { }

        tcpReader = null;
        tcpWriter = null;
        tcpClient = null;
    }

    private void EnqueueMainThread(Action action)
    {
        if (action != null)
            mainThreadActions.Enqueue(action);
    }

    private void ReportConnectionFailure(Exception exception)
    {
        string message =
            $"Shuttleへ接続できません。{shuttleHost}:{shuttleTcpPort} - " +
            exception.Message;

        lastCommunicationError = message;
        WriteCommunicationLog("TCP ERROR", message);

        EnqueueMainThread(() =>
            Debug.LogWarning(message, this));
    }

    private void ReportBackgroundError(string title, Exception exception)
    {
        string message = $"{title}: {exception.Message}";
        lastCommunicationError = message;
        WriteCommunicationLog("ERROR", $"{message}\n{exception}");

        EnqueueMainThread(() =>
            Debug.LogError($"{message}\n{exception}", this));
    }

    private static async Task DelaySeconds(
        float seconds,
        CancellationToken token)
    {
        try
        {
            int milliseconds = Mathf.Max(1, Mathf.RoundToInt(seconds * 1000f));
            await Task.Delay(milliseconds, token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
        }
    }

    private void ConfigureLogFilePath()
    {
        string safeFileName = string.IsNullOrWhiteSpace(logFileName)
            ? "ShuttleCommunication.log"
            : Path.GetFileName(logFileName.Trim());

        currentLogFilePath = Path.Combine(
            Application.persistentDataPath,
            safeFileName);
    }

    private void WriteCommunicationLog(string category, string content)
    {
        string line =
            $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] [{category}] {content}";

        if (logToConsole)
        {
            EnqueueMainThread(() =>
                Debug.Log($"[ShuttleCommunication] {line}", this));
        }

        if (!logToFile)
            return;

        if (string.IsNullOrWhiteSpace(currentLogFilePath))
            ConfigureLogFilePath();

        try
        {
            lock (logFileLock)
            {
                File.AppendAllText(
                    currentLogFilePath,
                    line + Environment.NewLine,
                    new UTF8Encoding(false));
            }
        }
        catch (Exception exception)
        {
            EnqueueMainThread(() =>
                Debug.LogError(
                    $"通信ログファイルへの書き込みに失敗しました。" +
                    $"Path={currentLogFilePath}\\n{exception}",
                    this));
        }
    }

    private void OnValidate()
    {
        shuttleTcpPort = Mathf.Clamp(shuttleTcpPort, 1, 65535);
        reconnectIntervalSeconds = Mathf.Max(0.1f, reconnectIntervalSeconds);
        preshowPartBDelaySeconds = Mathf.Max(0f, preshowPartBDelaySeconds);

        if (string.IsNullOrWhiteSpace(shuttleHost))
            shuttleHost = "127.0.0.1";

        if (string.IsNullOrWhiteSpace(logFileName))
            logFileName = "ShuttleCommunication.log";
    }

    private sealed class PodRuntimeState
    {
        public int PodId;
        public int PlayerIndex;
        public int WarheadId;
        public long LastPointerSequence = -1;
        public long LastShotSequence = -1;
        public int ShotsFired;
        public int ShotsHit;
        public readonly HashSet<int> ProcessedShotIds = new HashSet<int>();
        public readonly Dictionary<string, int> HitCounts =
            new Dictionary<string, int>();
    }

    [Serializable]
    private sealed class MessageHeader
    {
        public string type;
    }

    [Serializable]
    private sealed class SessionPrepareMessage
    {
        public string type;
        public int sid;
        public PodPrepareData[] pods;
    }

    [Serializable]
    private sealed class PodPrepareData
    {
        // Shuttle側(PreparedPod)のプロパティ名はIdだが、JsonはWeb規定でcamelCaseになる
        public int id;
        public int warheadId;
    }

    [Serializable]
    private sealed class SessionReadyMessage
    {
        public string type;
        public int sid;
        public bool success;
        // Shuttleがaim/shotを送る宛先ポート。OSに自動割当させたUnity側の受信ポート
        public int udpPort;
    }

    [Serializable]
    private sealed class AimMessage
    {
        public string type;
        public int sid;
        public int podId;
        public long seq;
        public bool valid;
        public float x;
        public float y;
        public string screen;
    }

    [Serializable]
    private sealed class ShotMessage
    {
        public string type;
        public int sid;
        public int podId;
        public long seq;
        public int shotId;
        public int warheadId;
        public bool valid;
        public float x;
        public float y;
        public string screen;
    }

    [Serializable]
    private sealed class ElementarioMessage
    {
        public string type;
        public int sid;
        public int podId;
        public int warheadId;
    }

    [Serializable]
    private sealed class SessionEndMessage
    {
        public string type;
        public int sid;
        public string reason;
        public PodResultData[] pods;
    }

    [Serializable]
    private sealed class PodResultData
    {
        public int podId;
        public int score;
        public int shotsFired;
        public int shotsHit;
        public HitCountData[] hits;
    }

    [Serializable]
    private sealed class HitCountData
    {
        public string kind;
        public int count;
    }

    [Serializable]
    private sealed class SessionEndAckMessage
    {
        public string type;
        public int sid;
        public bool success;
        public string error;
    }
}
