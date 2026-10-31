using UnityEngine;

// 特別なエレメンタリオ(紫)の演出。ゆっくり回転させ、発光の明るさを脈打たせて目立たせる。
public class SpecialElementarioEffect : MonoBehaviour
{
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    [Header("回転")]
    [Tooltip("1秒あたりの回転量(度)。ローカルのY軸まわりに回します。")]
    [SerializeField] private float spinDegreesPerSecond = 60f;

    [Header("発光の脈動")]
    [Tooltip("脈動させるRenderer。未設定なら自分のRendererを使います。")]
    [SerializeField] private Renderer targetRenderer;
    [Tooltip("1秒あたりの脈動の回数。")]
    [SerializeField, Min(0f)] private float pulsesPerSecond = 1.2f;
    [Tooltip("マテリアルの発光色に掛ける倍率の最小値と最大値。")]
    [SerializeField, Min(0f)] private float minEmissionScale = 0.6f;
    [SerializeField, Min(0f)] private float maxEmissionScale = 1.8f;

    private MaterialPropertyBlock propertyBlock;
    private Color baseEmission;
    private float phase;

    private void Awake()
    {
        if (targetRenderer == null)
            targetRenderer = GetComponent<Renderer>();

        if (targetRenderer != null && targetRenderer.sharedMaterial != null &&
            targetRenderer.sharedMaterial.HasProperty(EmissionColorId))
        {
            baseEmission = targetRenderer.sharedMaterial.GetColor(EmissionColorId);
            propertyBlock = new MaterialPropertyBlock();
        }

        // 同時に出たものが揃って脈打たないよう、位相をずらす
        phase = Random.value * Mathf.PI * 2f;
    }

    private void Update()
    {
        transform.Rotate(0f, spinDegreesPerSecond * Time.deltaTime, 0f, Space.Self);

        if (propertyBlock == null)
            return;

        float wave = 0.5f + 0.5f * Mathf.Sin(Time.time * pulsesPerSecond * Mathf.PI * 2f + phase);
        float scale = Mathf.Lerp(minEmissionScale, maxEmissionScale, wave);
        targetRenderer.GetPropertyBlock(propertyBlock);
        propertyBlock.SetColor(EmissionColorId, baseEmission * scale);
        targetRenderer.SetPropertyBlock(propertyBlock);
    }

    private void OnValidate()
    {
        pulsesPerSecond = Mathf.Max(0f, pulsesPerSecond);
        minEmissionScale = Mathf.Max(0f, minEmissionScale);
        maxEmissionScale = Mathf.Max(minEmissionScale, maxEmissionScale);
    }
}
