using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(Collider))]
public class Enemy : MonoBehaviour
{
    [Header("移動速度の範囲")]
    [SerializeField, Min(0f)] private float minMoveSpeed = 1f;
    [SerializeField, Min(0f)] private float maxMoveSpeed = 5f;

    [Header("自転速度の範囲")]
    [SerializeField, Min(0f)] private float minRotationSpeed = 30f;
    [SerializeField, Min(0f)] private float maxRotationSpeed = 180f;

    [Header("現在の値（確認用）")]
    [SerializeField] private float moveSpeed;
    [SerializeField] private float rotationSpeed;
    [SerializeField] private Vector3 moveDirection;
    [SerializeField] private Vector3 rotationAxis;
    [SerializeField] private bool isInitialized;

    private Rigidbody enemyRigidbody;

    private void Awake()
    {
        enemyRigidbody = GetComponent<Rigidbody>();

        enemyRigidbody.useGravity = false;
        enemyRigidbody.isKinematic = false;
    }

    public void Initialize(Vector3 initialPosition)
    {
        transform.position = initialPosition;

        moveSpeed = Random.Range(
            minMoveSpeed,
            maxMoveSpeed
        );

        rotationSpeed = Random.Range(
            minRotationSpeed,
            maxRotationSpeed
        );

        moveDirection = Random.onUnitSphere.normalized;
        rotationAxis = Random.onUnitSphere.normalized;

        // 移動方向と速度を物理エンジンへ渡す
        enemyRigidbody.linearVelocity =
            moveDirection * moveSpeed;

        // 自転軸と速度を設定する
        // angularVelocityの単位はラジアン毎秒
        enemyRigidbody.angularVelocity =
            rotationAxis * rotationSpeed * Mathf.Deg2Rad;

        isInitialized = true;
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (!collision.gameObject.CompareTag("Enemy"))
        {
            return;
        }

        Debug.Log(
            $"{name}が{collision.gameObject.name}と衝突しました。",
            this
        );
    }
}