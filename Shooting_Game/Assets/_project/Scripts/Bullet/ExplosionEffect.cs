using UnityEngine;

// 着弾時の爆発エフェクト。閃光・火球・火花・煙のパーティクルと、一瞬光るライトをコードで組み立てて再生し、終わったら自身を削除する。
// 大きさはこのオブジェクトのスケール(×size)に合わせる。
public class ExplosionEffect : MonoBehaviour
{
    [Header("マテリアル")]
    [Tooltip("閃光・火球・火花に使う加算合成のマテリアル")]
    [SerializeField] private Material fireMaterial;
    [Tooltip("煙に使う半透明のマテリアル")]
    [SerializeField] private Material smokeMaterial;

    [Header("大きさ・時間")]
    [Tooltip("爆発全体の大きさの倍率。オブジェクトのスケールにさらに掛けます。")]
    [SerializeField, Min(0f)] private float size = 1f;
    [Tooltip("生成からこの秒数で自身を削除します。")]
    [SerializeField, Min(0.1f)] private float destroyAfterSeconds = 2f;

    [Header("ライト")]
    [SerializeField] private Color lightColor = new Color(1f, 0.6f, 0.25f);
    [SerializeField, Min(0f)] private float lightIntensity = 8f;
    [SerializeField, Min(0f)] private float lightRange = 10f;
    [SerializeField, Min(0.01f)] private float lightDuration = 0.25f;

    private Light flashLight;
    private float elapsed;

    private void Awake()
    {
        float scale = size * Mathf.Max(transform.lossyScale.x, Mathf.Max(transform.lossyScale.y, transform.lossyScale.z));

        CreateFlash();
        CreateFireball();
        CreateSparks();
        CreateSmoke();
        CreateLight(scale);

        Destroy(gameObject, destroyAfterSeconds);
    }

    private void Update()
    {
        if (flashLight == null)
            return;

        elapsed += Time.deltaTime;
        float t = Mathf.Clamp01(elapsed / lightDuration);
        flashLight.intensity = lightIntensity * (1f - t) * (1f - t);
        if (t >= 1f)
        {
            Destroy(flashLight.gameObject);
            flashLight = null;
        }
    }

    // 最初の一瞬だけ大きく光る
    private void CreateFlash()
    {
        ParticleSystem ps = CreateSystem("Flash", fireMaterial, 1);
        ParticleSystem.MainModule main = ps.main;
        main.startLifetime = 0.12f;
        main.startSpeed = 0f;
        main.startSize = 3f * size;
        main.startColor = new Color(1f, 0.95f, 0.8f);
        AddBurst(ps, 1);
        SetColorOverLifetime(ps, new Color(1f, 0.95f, 0.8f), new Color(1f, 0.6f, 0.2f), 1f, 0f);
        ps.Play();
    }

    private void CreateFireball()
    {
        ParticleSystem ps = CreateSystem("Fireball", fireMaterial, 60);
        ParticleSystem.MainModule main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.6f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f * size, 6f * size);
        main.startSize = new ParticleSystem.MinMaxCurve(0.6f * size, 1.4f * size);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.85f, 0.4f), new Color(1f, 0.45f, 0.1f));

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.2f * size;

        ParticleSystem.LimitVelocityOverLifetimeModule limit = ps.limitVelocityOverLifetime;
        limit.enabled = true;
        limit.drag = 4f;

        AddBurst(ps, 30);
        SetColorOverLifetime(ps, new Color(1f, 0.9f, 0.6f), new Color(0.8f, 0.15f, 0.05f), 1f, 0f);
        SetSizeOverLifetime(ps, 0.6f, 1.3f);
        ps.Play();
    }

    // 細長く伸びて飛び散る火花
    private void CreateSparks()
    {
        ParticleSystem ps = CreateSystem("Sparks", fireMaterial, 60);
        ParticleSystem.MainModule main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.7f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(8f * size, 16f * size);
        main.startSize = new ParticleSystem.MinMaxCurve(0.05f * size, 0.12f * size);
        main.startColor = new Color(1f, 0.85f, 0.5f);

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.1f * size;

        ParticleSystem.LimitVelocityOverLifetimeModule limit = ps.limitVelocityOverLifetime;
        limit.enabled = true;
        limit.drag = 3f;

        ParticleSystemRenderer renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Stretch;
        renderer.velocityScale = 0.04f;
        renderer.lengthScale = 2f;

        AddBurst(ps, 25);
        SetColorOverLifetime(ps, new Color(1f, 0.95f, 0.7f), new Color(1f, 0.4f, 0.1f), 1f, 0f);
        ps.Play();
    }

    // 火球のあとに残ってゆっくり広がる煙
    private void CreateSmoke()
    {
        ParticleSystem ps = CreateSystem("Smoke", smokeMaterial, 30);
        ParticleSystem.MainModule main = ps.main;
        main.startDelay = 0.05f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.4f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f * size, 2f * size);
        main.startSize = new ParticleSystem.MinMaxCurve(1f * size, 2f * size);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new Color(0.35f, 0.3f, 0.3f);

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.3f * size;

        ParticleSystem.LimitVelocityOverLifetimeModule limit = ps.limitVelocityOverLifetime;
        limit.enabled = true;
        limit.drag = 1.5f;

        AddBurst(ps, 12);
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(new Color(0.5f, 0.35f, 0.25f), 0f), new GradientColorKey(new Color(0.25f, 0.25f, 0.28f), 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.6f, 0.15f), new GradientAlphaKey(0f, 1f) });
        ParticleSystem.ColorOverLifetimeModule color = ps.colorOverLifetime;
        color.enabled = true;
        color.color = gradient;
        SetSizeOverLifetime(ps, 0.6f, 1.6f);
        ps.Play();
    }

    private void CreateLight(float scale)
    {
        GameObject lightObject = new GameObject("Light");
        lightObject.transform.SetParent(transform, false);
        flashLight = lightObject.AddComponent<Light>();
        flashLight.type = LightType.Point;
        flashLight.color = lightColor;
        flashLight.intensity = lightIntensity;
        flashLight.range = lightRange * scale;
    }

    private ParticleSystem CreateSystem(string name, Material material, int maxParticles)
    {
        GameObject child = new GameObject(name);
        child.transform.SetParent(transform, false);
        ParticleSystem ps = child.AddComponent<ParticleSystem>();
        // 追加した直後は既定の設定で再生が始まっているので、止めてから設定する
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = ps.main;
        main.duration = 0.5f;
        main.loop = false;
        main.playOnAwake = false;
        main.maxParticles = maxParticles;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.rateOverTime = 0f;

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = false;

        ParticleSystemRenderer renderer = child.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return ps;
    }

    private static void AddBurst(ParticleSystem ps, int count)
    {
        ParticleSystem.EmissionModule emission = ps.emission;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
    }

    private static void SetColorOverLifetime(ParticleSystem ps, Color start, Color end, float startAlpha, float endAlpha)
    {
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(start, 0f), new GradientColorKey(end, 1f) },
            new[] { new GradientAlphaKey(startAlpha, 0f), new GradientAlphaKey(endAlpha, 1f) });
        ParticleSystem.ColorOverLifetimeModule color = ps.colorOverLifetime;
        color.enabled = true;
        color.color = gradient;
    }

    private static void SetSizeOverLifetime(ParticleSystem ps, float start, float end)
    {
        ParticleSystem.SizeOverLifetimeModule sizeModule = ps.sizeOverLifetime;
        sizeModule.enabled = true;
        sizeModule.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, start, 1f, end));
    }

    private void OnValidate()
    {
        size = Mathf.Max(0f, size);
        destroyAfterSeconds = Mathf.Max(0.1f, destroyAfterSeconds);
        lightIntensity = Mathf.Max(0f, lightIntensity);
        lightRange = Mathf.Max(0f, lightRange);
        lightDuration = Mathf.Max(0.01f, lightDuration);
    }
}
