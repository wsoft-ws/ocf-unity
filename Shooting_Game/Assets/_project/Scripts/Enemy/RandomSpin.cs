using UnityEngine;

// 出現時にランダムな軸と速さを決め、ゆっくり回転し続ける。
public class RandomSpin : MonoBehaviour
{
    [Tooltip("1秒あたりの回転量(度)の最小値と最大値。この間でランダムに決めます。")]
    [SerializeField] private float minDegreesPerSecond = 15f;
    [SerializeField] private float maxDegreesPerSecond = 35f;

    private Vector3 axis;
    private float degreesPerSecond;

    private void Awake()
    {
        axis = Random.onUnitSphere;
        if (axis.sqrMagnitude <= Mathf.Epsilon)
            axis = Vector3.up;

        degreesPerSecond = Random.Range(minDegreesPerSecond, maxDegreesPerSecond);
    }

    private void Update()
    {
        transform.Rotate(axis, degreesPerSecond * Time.deltaTime, Space.World);
    }

    private void OnValidate()
    {
        minDegreesPerSecond = Mathf.Max(0f, minDegreesPerSecond);
        maxDegreesPerSecond = Mathf.Max(minDegreesPerSecond, maxDegreesPerSecond);
    }
}
