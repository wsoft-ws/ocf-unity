using UnityEngine;

public class Bullet0 : MonoBehaviour
{
    [Header("爆発演出の表示時間")]
    [SerializeField, Min(0f)]
    private float lifeTime = 1.0f;

    [Header("継承した管理番号・確認用")]
    [SerializeField]
    private int bulletNumber;

    public int BulletNumber => bulletNumber;

    public void Initialize(
        int inheritedBulletNumber)
    {
        bulletNumber =
            inheritedBulletNumber;
    }

    private void Start()
    {
        Destroy(gameObject, lifeTime);
    }
}