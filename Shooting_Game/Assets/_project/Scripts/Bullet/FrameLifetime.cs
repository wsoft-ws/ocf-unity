using UnityEngine;

public class FrameLifetime : MonoBehaviour
{
    [Header("フレーム寿命")]
    [Tooltip("生成後の寿命。毎フレーム1減少し、0未満になると自身を削除します。")]
    [SerializeField, Min(0)] private int lifetimeFrames = 10;
    [SerializeField] private int remainingLifetimeFrames;
    private bool isDestroying;

    private void Awake()
    {
        remainingLifetimeFrames = Mathf.Max(0, lifetimeFrames);
    }

    private void Update()
    {
        if (isDestroying) return;
        remainingLifetimeFrames--;
        if (remainingLifetimeFrames < 0)
        {
            isDestroying = true;
            Destroy(gameObject);
        }
    }

    private void OnValidate()
    {
        lifetimeFrames = Mathf.Max(0, lifetimeFrames);
    }
}
