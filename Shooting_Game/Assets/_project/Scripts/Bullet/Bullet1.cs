using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(Collider))]
public class Bullet1 : MonoBehaviour
{
    [Header("弾の設定")]
    [SerializeField, Min(0f)]
    private float speed = 20f;

    [SerializeField, Min(0.1f)]
    private float lifeTime = 5f;

    [Header("確認用")]
    [SerializeField]
    private Vector3 currentVelocity;

    private Rigidbody bulletRigidbody;

    private void Awake()
    {
        bulletRigidbody = GetComponent<Rigidbody>();

        bulletRigidbody.useGravity = false;
        bulletRigidbody.isKinematic = false;
    }

    public void Initialize(
        Vector3 direction,
        Vector3 inheritedVelocity)
    {
        direction.Normalize();

        transform.forward = direction;

        currentVelocity =
            direction * speed + inheritedVelocity;

        bulletRigidbody.linearVelocity =
            currentVelocity;

        Debug.Log(
            $"弾を初期化しました。" +
            $" 射撃速度: {direction * speed}," +
            $" 引き継いだ速度: {inheritedVelocity}," +
            $" 最終速度: {currentVelocity}",
            this
        );

        Destroy(gameObject, lifeTime);
    }

    private void OnCollisionEnter(Collision collision)
    {
        Debug.Log(
            $"弾が{collision.gameObject.name}に命中しました。",
            collision.gameObject
        );

        Destroy(gameObject);
    }
}