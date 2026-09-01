using UnityEngine;
using UnityEngine.InputSystem;

public class Shooter : MonoBehaviour
{
    [Header("サウンド")]
    [SerializeField]
    private SoundManager soundManager;

    [Header("射撃に使用するカメラ")]
    [SerializeField]
    private Camera aimCamera;

    [Header("カメラから見たShooterの位置")]
    [SerializeField]
    private Vector3 cameraOffset =
        new Vector3(0f, -2f, 0f);

    [Header("カメラの移動")]
    [SerializeField]
    private Vector3 cameraVelocity =
        new Vector3(1f, 0f, 0f);

    [Header("発射設定")]
    [SerializeField]
    private Bullet1 bulletPrefab;

    [SerializeField, Min(1f)]
    private float maximumAimDistance = 1000f;

    [Header("照準対象")]
    [SerializeField]
    private LayerMask aimLayerMask = ~0;

    [Header("弾の管理番号")]
    [SerializeField]
    private int currentBulletNumber = 0;

    [SerializeField, Min(1)]
    private int bulletNumberInterval = 1000;

    [Header("現在の状態・確認用")]
    [SerializeField]
    private bool shootRequested;

    [SerializeField]
    private Vector2 requestedMousePosition;

    private void Awake()
    {
        if (aimCamera == null)
        {
            aimCamera = Camera.main;
        }

        if (soundManager == null)
        {
            soundManager = FindFirstObjectByType<SoundManager>();
        }

        if (soundManager == null)
        {
            Debug.LogWarning(
                "シーン内にSoundManagerが見つかりません。",
                this
            );
        }
    }

    private void Start()
    {
        if (aimCamera == null)
        {
            Debug.LogError(
                "Aim Cameraが設定されていません。",
                this
            );

            return;
        }

        if (bulletPrefab == null)
        {
            Debug.LogError(
                "Bullet Prefabが設定されていません。",
                this
            );

            return;
        }

        Debug.Log(
            $"Shooterを開始しました。" +
            $" 最初の弾番号: {currentBulletNumber}",
            this
        );
    }

    private void Update()
    {
        if (Mouse.current == null)
        {
            return;
        }

        if (Mouse.current.leftButton.wasPressedThisFrame)
        {
            shootRequested = true;

            requestedMousePosition =
                Mouse.current.position.ReadValue();
        }
    }

    private void LateUpdate()
    {
        FollowCamera();

        if (!shootRequested)
        {
            return;
        }

        shootRequested = false;

        Shoot(requestedMousePosition);
    }

    private void FollowCamera()
    {
        if (aimCamera == null)
        {
            return;
        }

        Vector3 cameraPosition =
            aimCamera.transform.position;

        transform.position =
            cameraPosition + cameraOffset;
    }

    private void Shoot(Vector2 mousePosition)
    {
        if (aimCamera == null)
        {
            Debug.LogError(
                "Aim Cameraが設定されていません。",
                this
            );

            return;
        }

        if (bulletPrefab == null)
        {
            Debug.LogError(
                "Bullet Prefabが設定されていません。",
                this
            );

            return;
        }

        Ray aimRay =
            aimCamera.ScreenPointToRay(mousePosition);

        Vector3 targetPoint;

        if (Physics.Raycast(
            aimRay,
            out RaycastHit hit,
            maximumAimDistance,
            aimLayerMask,
            QueryTriggerInteraction.Ignore))
        {
            targetPoint = hit.point;
        }
        else
        {
            targetPoint =
                aimRay.origin +
                aimRay.direction * maximumAimDistance;
        }

        Vector3 spawnPosition =
            transform.position;

        Vector3 shootDirection =
            (targetPoint - spawnPosition).normalized;

        // 今回発射する弾へ渡す番号を保存する
        int assignedBulletNumber =
            currentBulletNumber;

        Bullet1 bullet = Instantiate(
            bulletPrefab,
            spawnPosition,
            Quaternion.LookRotation(shootDirection)
        );

        // 方向、継承速度、管理番号を渡す
        bullet.Initialize(
        shootDirection,
        cameraVelocity,
        assignedBulletNumber
        );

        if (soundManager != null)
        {
            soundManager.PlayShotSE();
        }
        else
        {
            Debug.LogWarning(
                "SoundManagerを取得できなかったため、" +
                "発射SEを再生できません。",
                this
            );
        }   

        // 次に発射する弾の番号を1000増やす
        currentBulletNumber +=
            bulletNumberInterval;
    }
}