using UnityEngine;
using UnityEngine.InputSystem;

public class Shooter : MonoBehaviour
{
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

        Debug.Log("Shooterを開始しました。", this);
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

        Bullet1 bullet = Instantiate(
            bulletPrefab,
            spawnPosition,
            Quaternion.LookRotation(shootDirection)
        );

        bullet.Initialize(
            shootDirection,
            cameraVelocity
        );

        Debug.Log(
            $"弾を発射しました。" +
            $" Shooter位置: {transform.position}," +
            $" 弾の生成位置: {bullet.transform.position}," +
            $" 発射方向: {shootDirection}," +
            $" カメラ速度: {cameraVelocity}",
            bullet
        );
    }
}