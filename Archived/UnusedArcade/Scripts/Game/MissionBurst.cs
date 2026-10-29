using UnityEngine;

// Lightweight impact ring: one renderer per burst, bounded lifetime and count.
public sealed class MissionBurst : MonoBehaviour
{
    private static int activeCount;
    private LineRenderer line;
    private Material material;
    private float age;
    private float size;
    private Color color;
    private const int Segments = 32;
    private readonly Vector3[] points = new Vector3[Segments + 1];

    public static void Create(Vector3 position, Color tint, float radius)
    {
        if (activeCount >= 32) return;
        GameObject root = new GameObject("Impact pulse");
        root.transform.position = position;
        MissionBurst burst = root.AddComponent<MissionBurst>();
        activeCount++;
        burst.size = radius;
        burst.color = tint;
        burst.line = root.AddComponent<LineRenderer>();
        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        burst.material = new Material(shader);
        burst.line.sharedMaterial = burst.material;
        burst.line.positionCount = Segments + 1;
        burst.line.useWorldSpace = false;
        burst.line.widthMultiplier = 0.25f;
        burst.line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        burst.line.receiveShadows = false;
        Destroy(root, 0.48f);
    }

    private void Update()
    {
        age += Time.deltaTime;
        float p = Mathf.Clamp01(age / 0.48f);
        float radius = size * (0.2f + p);
        for (int i = 0; i <= Segments; i++)
        {
            float angle = i * Mathf.PI * 2f / Segments;
            points[i] = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0) * radius;
        }
        line.SetPositions(points);
        Color tint = Color.Lerp(color, Color.black, p);
        line.startColor = line.endColor = tint;
        line.widthMultiplier = 0.3f * (1f - p);
        // Face the currently rendering camera on all three outputs.
    }

    private void OnWillRenderObject()
    {
        if (Camera.current != null) transform.rotation = Camera.current.transform.rotation;
    }

    private void OnDestroy()
    {
        activeCount = Mathf.Max(0, activeCount - 1);
        if (material != null) Destroy(material);
    }
}
