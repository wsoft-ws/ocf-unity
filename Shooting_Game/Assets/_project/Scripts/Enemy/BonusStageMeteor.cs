using UnityEngine;

// ボーナスステージ(ReturningToResult)の演出。巨大な隕石を1つだけ出し、カメラの背後から前方へ、
// ゆっくり追い越していくように動かす。位置はカメラの移動ルート(GameManagerのCamera Parent)から見た位置で決めるので、
// カーブ中にカメラが高速で動いていても一緒についてくる。カメラが下降し始めたらその場に置いていき、結果画面で消す。
public class BonusStageMeteor : MonoBehaviour
{
    [Header("参照")]
    [SerializeField] private GameManager gameManager;
    [Tooltip("出す隕石のプレハブ。撃ち落とされないようにHPを高くしておく。")]
    [SerializeField] private GameObject meteorPrefab;
    [Tooltip("生成した隕石の親。未設定ならシーン直下に置きます。")]
    [SerializeField] private Transform meteorParent;

    [Header("動き(カメラの移動ルートから見た位置。Zが前、Xが右、Yが上)")]
    [Tooltip("出発位置。背後(Zがマイナス)にして、最初は見えないようにします。")]
    [SerializeField] private Vector3 startOffset = new Vector3(-45f, 15f, -150f);
    [Tooltip("到着位置。前方(Zがプラス)にします。")]
    [SerializeField] private Vector3 endOffset = new Vector3(-30f, 10f, 250f);
    [Tooltip("出発位置から到着位置まで動く秒数。")]
    [SerializeField, Min(0.1f)] private float travelSeconds = 8f;

    private GameObject meteor;
    private bool spawnedThisRun;
    private bool following;
    private float elapsed;

    private void Awake()
    {
        if (gameManager == null) gameManager = FindFirstObjectByType<GameManager>();
    }

    private void Update()
    {
        if (gameManager == null) return;

        switch (gameManager.CurrentState)
        {
            case GameManager.GameState.ReturningToResult:
                if (!spawnedThisRun) Spawn();
                break;
            case GameManager.GameState.CameraDescending:
                // 下降中はその場に置いていく
                following = false;
                break;
            case GameManager.GameState.Result:
            case GameManager.GameState.None:
            case GameManager.GameState.BeforeStart:
                Cleanup();
                // 次のセッションでまた出せるようにする
                if (gameManager.CurrentState != GameManager.GameState.Result) spawnedThisRun = false;
                break;
        }
    }

    // カメラはコルーチン(Updateの後)で動くので、動いた後のLateUpdateで位置を合わせる
    private void LateUpdate()
    {
        if (!following || meteor == null || gameManager.CameraParent == null) return;

        elapsed += Time.deltaTime;
        float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / travelSeconds));
        meteor.transform.position = gameManager.CameraParent.TransformPoint(Vector3.Lerp(startOffset, endOffset, t));
    }

    private void Spawn()
    {
        spawnedThisRun = true;
        if (meteorPrefab == null || gameManager.CameraParent == null)
        {
            Debug.LogWarning("ボーナスステージの隕石のプレハブ、またはGameManagerのCamera Parentが設定されていません。", this);
            return;
        }

        Vector3 position = gameManager.CameraParent.TransformPoint(startOffset);
        meteor = Instantiate(meteorPrefab, position, Random.rotationUniform, meteorParent);
        meteor.name = "BONUS_Meteor";
        elapsed = 0f;
        following = true;
    }

    private void Cleanup()
    {
        following = false;
        if (meteor != null)
        {
            Destroy(meteor);
            meteor = null;
        }
    }

    private void OnValidate()
    {
        travelSeconds = Mathf.Max(0.1f, travelSeconds);
    }
}
