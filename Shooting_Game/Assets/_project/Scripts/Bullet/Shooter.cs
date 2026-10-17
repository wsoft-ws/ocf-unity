using UnityEngine;
using UnityEngine.InputSystem;

public class Shooter : MonoBehaviour
{
    [SerializeField] private GameManager gameManager;
    [SerializeField] private Camera shooterCamera;
    [SerializeField] private CameraPartyController cameraController;
    [SerializeField] private Bullet bulletPrefab;
    [SerializeField] private PlayerScore owner;
    [SerializeField] private float bulletSpeed = 30f;

    private void Awake()
    {
        if (gameManager == null) gameManager = FindFirstObjectByType<GameManager>();
        if (cameraController == null) cameraController = FindFirstObjectByType<CameraPartyController>();
        if (shooterCamera == null) shooterCamera = GetComponentInChildren<Camera>();
        if (owner == null) owner = GetComponentInChildren<PlayerScore>();
    }

    private void Update()
    {
        if (Mouse.current == null || gameManager == null || !gameManager.CanShoot || shooterCamera == null || !shooterCamera.isActiveAndEnabled) return;
        if (Mouse.current.leftButton.wasPressedThisFrame) Shoot();
    }

    private void Shoot()
    {
        if (bulletPrefab == null) return;
        Ray ray = shooterCamera.ScreenPointToRay(Mouse.current.position.ReadValue());
        Vector3 direction = ray.direction.normalized;
        Bullet bullet = Instantiate(bulletPrefab, shooterCamera.transform.position + Vector3.down, Quaternion.LookRotation(direction));
        bullet.Initialize(owner);
        Rigidbody body = bullet.GetComponent<Rigidbody>();
        if (body != null) body.linearVelocity = direction * bulletSpeed + (cameraController != null ? cameraController.PlayerVelocity : Vector3.zero);
    }
}
