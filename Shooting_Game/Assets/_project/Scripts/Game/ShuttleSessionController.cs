using System;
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
/// TCP/5001: ND-JSONによるセッション制御
/// UDP/5001: aim/shotのリアルタイム受信
///
/// UnityがTCP/UDPの待受側になる実装です。
/// GameManagerには public bool StartPreparedSession() を追加してください。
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

    [Header("待受設定")]
    [SerializeField, Min(1)] private int tcpPort = 5001;
    [SerializeField, Min(1)] private int udpPort = 5001;
    [SerializeField] private bool startListeningOnEnable = true;

    [Header("セッション開始")]
    [Tooltip("session_prepareの設定完了後、session_readyを返してゲームを開始します。")]
    [SerializeField] private bool startGameAfterPrepare = true;

    [Header("受信イベント")]
    [Tooltip("playerIndex, podId, warheadId")]
    [SerializeField] private WarheadPreparedEvent onWarheadPrepared = new WarheadPreparedEvent();

    [Tooltip("AimEventDataを渡します。")]
    [SerializeField] private AimReceivedEvent onAimReceived = new AimReceivedEvent();

    [Tooltip("ShotEventDataを渡します。")]
    [SerializeField] private ShotReceivedEvent onShotReceived = new ShotReceivedEvent();

    [Header("現在の通信状態")]
    [SerializeField] private bool isListening;
    [SerializeField] private bool tcpConnected;
    [SerializeField] private int currentSessionId = -1;
    [SerializeField] private int connectedPodCount;
    [SerializeField, TextArea] private string lastCommunicationError;

    public bool IsListening => isListening;
    public bool TcpConnected => tcpConnected;
    public int CurrentSessionId => currentSessionId;

    private readonly ConcurrentQueue<Action> mainThreadActions = new ConcurrentQueue<Action>();
    private readonly Dictionary<int, PodRuntimeState> podsById = new Dictionary<int, PodRuntimeState>();
    private readonly object tcpSendLock = new object();

    private CancellationTokenSource cancellation;
    private TcpListener tcpListener;
    private TcpClient tcpClient;
    private StreamReader tcpReader;
    private StreamWriter tcpWriter;
    private UdpClient udpClient;
    private Task tcpAcceptTask;
    private Task udpReceiveTask;

    private void Awake()
    {
        if (gameManager == null)
            gameManager = FindFirstObjectByType<GameManager>();

        if (shooters == null || shooters.Length == 0)
            shooters = FindObjectsByType<Shooter>(FindObjectsSortMode.None);
    }

    private void OnEnable()
    {
        if (startListeningOnEnable)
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

    public void StartListening()
    {
        if (isListening)
            return;

        cancellation = new CancellationTokenSource();

        try
        {
            tcpListener = new TcpListener(IPAddress.Any, tcpPort);
            tcpListener.Start();

            udpClient = new UdpClient(udpPort);

            isListening = true;
            lastCommunicationError = string.Empty;

            tcpAcceptTask = AcceptTcpClientsAsync(cancellation.Token);
            udpReceiveTask = ReceiveUdpAsync(cancellation.Token);

            Debug.Log($"Shuttle通信待受を開始しました。TCP/{tcpPort}, UDP/{udpPort}", this);
        }
        catch (Exception exception)
        {
            lastCommunicationError = exception.Message;
            Debug.LogError($"Shuttle通信待受の開始に失敗しました: {exception}", this);
            StopListening();
        }
    }

    public void StopListening()
    {
        if (!isListening && cancellation == null)
            return;

        isListening = false;
        tcpConnected = false;

        try { cancellation?.Cancel(); } catch { }
        try { udpClient?.Close(); } catch { }
        try { tcpReader?.Dispose(); } catch { }
        try { tcpWriter?.Dispose(); } catch { }
        try { tcpClient?.Close(); } catch { }
        try { tcpListener?.Stop(); } catch { }

        udpClient = null;
        tcpReader = null;
        tcpWriter = null;
        tcpClient = null;
        tcpListener = null;

        cancellation?.Dispose();
        cancellation = null;
    }

    private async Task AcceptTcpClientsAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            try
            {
                TcpClient accepted = await tcpListener.AcceptTcpClientAsync();

                CloseCurrentTcpClient();
                tcpClient = accepted;
                tcpClient.NoDelay = true;

                NetworkStream stream = tcpClient.GetStream();
                tcpReader = new StreamReader(stream, new UTF8Encoding(false));
                tcpWriter = new StreamWriter(stream, new UTF8Encoding(false))
                {
                    AutoFlush = true,
                    NewLine = "\n"
                };

                tcpConnected = true;
                EnqueueMainThread(() => Debug.Log("ShuttleのTCP接続を受け付けました。", this));

                await ReceiveTcpLinesAsync(token);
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
                ReportBackgroundError("TCP通信エラー", exception);
                await DelayAfterError(token);
            }
            finally
            {
                CloseCurrentTcpClient();
            }
        }
    }

    private async Task ReceiveTcpLinesAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested && tcpClient != null && tcpClient.Connected)
        {
            string line = await tcpReader.ReadLineAsync();

            if (line == null)
                break;

            if (string.IsNullOrWhiteSpace(line))
                continue;

            ProcessIncomingJson(line, true);
        }
    }

    private async Task ReceiveUdpAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            try
            {
                UdpReceiveResult result = await udpClient.ReceiveAsync();
                string json = Encoding.UTF8.GetString(result.Buffer).Trim();

                if (!string.IsNullOrWhiteSpace(json))
                    ProcessIncomingJson(json, false);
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
                ReportBackgroundError("UDP通信エラー", exception);
                await DelayAfterError(token);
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
                Debug.LogWarning($"typeがないJSONを破棄しました: {json}", this);
                return;
            }

            switch (header.type)
            {
                case "session_prepare":
                    if (!receivedByTcp)
                    {
                        Debug.LogWarning("session_prepareをUDPで受信したため破棄しました。", this);
                        return;
                    }
                    HandleSessionPrepare(JsonUtility.FromJson<SessionPrepareMessage>(json));
                    break;

                case "aim":
                    HandleAim(JsonUtility.FromJson<AimMessage>(json));
                    break;

                case "shot":
                    HandleShot(JsonUtility.FromJson<ShotMessage>(json));
                    break;

                case "session_end_ack":
                    if (!receivedByTcp)
                    {
                        Debug.LogWarning("session_end_ackをUDPで受信したため破棄しました。", this);
                        return;
                    }
                    HandleSessionEndAck(JsonUtility.FromJson<SessionEndAckMessage>(json));
                    break;

                default:
                    Debug.LogWarning($"未対応のメッセージtypeです: {header.type}", this);
                    break;
            }
        }
        catch (Exception exception)
        {
            Debug.LogError($"受信JSONの解析に失敗しました。JSON: {json}\n{exception}", this);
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

            ResetSessionState();
            currentSessionId = message.sid;

            PodPrepareData[] receivedPods = message.pods ?? Array.Empty<PodPrepareData>();
            int count = Mathf.Min(3, receivedPods.Length);

            for (int playerIndex = 0; playerIndex < count; playerIndex++)
            {
                PodPrepareData pod = receivedPods[playerIndex];

                if (pod == null || podsById.ContainsKey(pod.podId))
                    continue;

                PodRuntimeState state = new PodRuntimeState
                {
                    PodId = pod.podId,
                    PlayerIndex = playerIndex,
                    WarheadId = Mathf.Max(0, pod.warheadId)
                };

                podsById.Add(state.PodId, state);
                Shooter shooter = FindShooterByPlayerIndex(state.PlayerIndex);
                if (shooter != null)
                    shooter.ConfigureShuttlePod(this, state.PodId, state.WarheadId);
                onWarheadPrepared.Invoke(state.PlayerIndex, state.PodId, state.WarheadId);
            }

            connectedPodCount = podsById.Count;
            bool success = connectedPodCount > 0 && connectedPodCount <= 3;

            SendSessionReady(currentSessionId, success);

            if (success && startGameAfterPrepare)
                StartPreparedGame();
        });
    }

    private void HandleAim(AimMessage message)
    {
        if (!IsMessageForCurrentSession(message?.sid ?? -1))
            return;

        EnqueueMainThread(() =>
        {
            if (!TryGetPod(message.podId, out PodRuntimeState pod))
                return;

            if (message.seq <= pod.LastAimSequence)
                return;

            pod.LastAimSequence = message.seq;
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
                shooter.ReceiveShuttleShot(eventData);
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
                Debug.Log($"セッション終了がShuttleに承認されました。sid={message.sid}", this);
                ResetSessionState();
            }
            else
            {
                Debug.LogError($"セッション終了登録に失敗しました。sid={message.sid}, error={message.error}", this);
            }
        });
    }

    private void StartPreparedGame()
    {
        if (gameManager == null)
        {
            Debug.LogError("GameManagerが設定されていません。", this);
            return;
        }

        // GameManager側に public bool StartPreparedSession() を追加すると呼び出される。
        // SendMessageを使うことで、メソッド追加前でもこのファイル単体はコンパイルできる。
        gameManager.SendMessage(
            "StartPreparedSession",
            SendMessageOptions.DontRequireReceiver);
    }

    public void SendElementario(int podId, int newWarheadId)
    {
        if (!TryGetPod(podId, out PodRuntimeState pod))
            return;

        pod.WarheadId = Mathf.Max(0, newWarheadId);

        ElementarioMessage message = new ElementarioMessage
        {
            type = "elementario",
            sid = currentSessionId,
            podId = podId,
            warheadId = pod.WarheadId
        };

        SendTcpJson(message);
    }

    public void RecordShotHit(int podId, string hitKind)
    {
        if (!TryGetPod(podId, out PodRuntimeState pod))
            return;

        pod.ShotsHit++;

        string normalizedKind = string.IsNullOrWhiteSpace(hitKind) ? "unknown" : hitKind.Trim();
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

        SessionEndMessage message = new SessionEndMessage
        {
            type = "session_end",
            sid = currentSessionId,
            reason = reason == "error" ? "error" : "completed",
            pods = results.ToArray()
        };

        SendTcpJson(message);
    }

    private void SendSessionReady(int sid, bool success)
    {
        SessionReadyMessage message = new SessionReadyMessage
        {
            type = "session_ready",
            sid = sid,
            success = success
        };

        SendTcpJson(message);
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
                    if (!tcpConnected || tcpWriter == null)
                    {
                        EnqueueMainThread(() =>
                            Debug.LogWarning($"TCP未接続のため送信できませんでした: {json}", this));
                        return;
                    }

                    tcpWriter.WriteLine(json);
                    tcpWriter.Flush();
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
        if (shooters == null) return null;
        foreach (Shooter shooter in shooters)
            if (shooter != null && shooter.PlayerIndex == playerIndex) return shooter;
        return null;
    }

    private Shooter FindShooterByPodId(int podId)
    {
        if (shooters == null) return null;
        foreach (Shooter shooter in shooters)
            if (shooter != null && shooter.PodId == podId) return shooter;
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
        podsById.Clear();
        connectedPodCount = 0;
        currentSessionId = -1;
    }

    private void CloseCurrentTcpClient()
    {
        tcpConnected = false;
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

    private void ReportBackgroundError(string title, Exception exception)
    {
        string message = $"{title}: {exception.Message}";
        lastCommunicationError = message;
        EnqueueMainThread(() => Debug.LogError($"{message}\n{exception}", this));
    }

    private static async Task DelayAfterError(CancellationToken token)
    {
        try
        {
            await Task.Delay(500, token);
        }
        catch (OperationCanceledException)
        {
        }
    }

    private sealed class PodRuntimeState
    {
        public int PodId;
        public int PlayerIndex;
        public int WarheadId;
        public long LastAimSequence = -1;
        public long LastShotSequence = -1;
        public int ShotsFired;
        public int ShotsHit;
        public readonly HashSet<int> ProcessedShotIds = new HashSet<int>();
        public readonly Dictionary<string, int> HitCounts = new Dictionary<string, int>();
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
        public int podId;
        public int warheadId;
    }

    [Serializable]
    private sealed class SessionReadyMessage
    {
        public string type;
        public int sid;
        public bool success;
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
