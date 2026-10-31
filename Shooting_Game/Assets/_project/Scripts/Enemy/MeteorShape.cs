using System.Collections.Generic;
using UnityEngine;

// 隕石の形を出現時に作る。球を細分化した後、少し細長く伸ばし(ジャガイモのような形)、
// 全体をでこぼこさせてクレーターのくぼみを付ける。形・大きさ・色合いは毎回ランダムに変わる。
// 面ごとに法線を分けて、角ばった岩の見た目にする。
[RequireComponent(typeof(MeshFilter))]
public class MeteorShape : MonoBehaviour
{
    [Header("大きさ")]
    [Tooltip("平均半径の最小値と最大値。この間でランダムに決めます。")]
    [SerializeField, Min(0.01f)] private float minRadius = 1.5f;
    [SerializeField, Min(0.01f)] private float maxRadius = 3f;
    [Tooltip("長い方向の伸ばし具合の最小値と最大値。1で丸、大きいほど細長くなります。")]
    [SerializeField, Min(1f)] private float minElongation = 1.2f;
    [SerializeField, Min(1f)] private float maxElongation = 1.7f;

    [Header("でこぼこ")]
    [Tooltip("球の細分化の回数。大きいほど滑らかになります(3で約1300面)。")]
    [SerializeField, Range(1, 4)] private int subdivisions = 3;
    [Tooltip("大きなうねりの強さ(半径に対する割合)")]
    [SerializeField, Range(0f, 0.5f)] private float lumpiness = 0.2f;
    [Tooltip("細かいでこぼこの強さ(半径に対する割合)")]
    [SerializeField, Range(0f, 0.2f)] private float roughness = 0.05f;
    [Header("クレーター")]
    [SerializeField, Min(0)] private int minCraters = 3;
    [SerializeField, Min(0)] private int maxCraters = 7;
    [Tooltip("クレーターの大きさ(中心から見た角度、度)の最小値と最大値")]
    [SerializeField, Range(1f, 90f)] private float minCraterAngle = 12f;
    [SerializeField, Range(1f, 90f)] private float maxCraterAngle = 30f;
    [Tooltip("クレーターの深さ(半径に対する割合)")]
    [SerializeField, Range(0f, 0.5f)] private float craterDepth = 0.12f;

    [Header("色")]
    [Tooltip("マテリアルの基本色に掛ける明るさの最小値と最大値。隕石ごとに少し色を変えます。")]
    [SerializeField, Min(0f)] private float minBrightness = 0.8f;
    [SerializeField, Min(0f)] private float maxBrightness = 1.2f;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    private void Awake()
    {
        float radius = Random.Range(minRadius, maxRadius);
        Mesh mesh = BuildMesh(radius);
        GetComponent<MeshFilter>().sharedMesh = mesh;

        // 当たり判定は平均的な大きさの球にする
        if (TryGetComponent(out SphereCollider sphere))
        {
            Vector3 size = mesh.bounds.size;
            sphere.center = mesh.bounds.center;
            sphere.radius = (size.x + size.y + size.z) / 6f;
        }

        if (TryGetComponent(out MeshRenderer meshRenderer) && meshRenderer.sharedMaterial != null &&
            meshRenderer.sharedMaterial.HasProperty(BaseColorId))
        {
            MaterialPropertyBlock block = new MaterialPropertyBlock();
            Color baseColor = meshRenderer.sharedMaterial.GetColor(BaseColorId);
            float brightness = Random.Range(minBrightness, maxBrightness);
            block.SetColor(BaseColorId, new Color(baseColor.r * brightness, baseColor.g * brightness, baseColor.b * brightness, baseColor.a));
            meshRenderer.SetPropertyBlock(block);
        }
    }

    private Mesh BuildMesh(float radius)
    {
        BuildIcosphere(subdivisions, out List<Vector3> directions, out List<int> triangles);

        // 細長くする向き(ジャガイモの長い軸)と、少し潰す向き
        Quaternion orientation = Random.rotationUniform;
        float elongation = Random.Range(minElongation, maxElongation);
        Vector3 stretch = new Vector3(elongation, 1f, Random.Range(0.75f, 0.95f));

        Vector3 noiseOffset = new Vector3(Random.value, Random.value, Random.value) * 100f;
        int craterCount = Random.Range(minCraters, maxCraters + 1);
        Vector3[] craterCenters = new Vector3[craterCount];
        float[] craterCos = new float[craterCount];
        for (int i = 0; i < craterCount; i++)
        {
            craterCenters[i] = Random.onUnitSphere;
            craterCos[i] = Mathf.Cos(Random.Range(minCraterAngle, maxCraterAngle) * Mathf.Deg2Rad);
        }

        Vector3[] positions = new Vector3[directions.Count];
        for (int i = 0; i < directions.Count; i++)
        {
            Vector3 d = directions[i];
            float r = 1f;
            r += lumpiness * (Noise(d * 1.2f + noiseOffset) - 0.5f) * 2f;
            r += roughness * (Noise(d * 4f + noiseOffset * 1.7f) - 0.5f) * 2f;
            r -= CraterDent(d, craterCenters, craterCos);

            Vector3 local = Quaternion.Inverse(orientation) * (d * r);
            local = Vector3.Scale(local, stretch);
            positions[i] = orientation * local * radius;
        }

        // 面ごとに頂点を分けて、角ばった見た目にする。面の表が外を向くよう、裏返っている面は頂点の順を入れ替える
        Vector3[] vertices = new Vector3[triangles.Count];
        int[] indices = new int[triangles.Count];
        for (int i = 0; i < triangles.Count; i += 3)
        {
            Vector3 a = positions[triangles[i]], b = positions[triangles[i + 1]], c = positions[triangles[i + 2]];
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), a + b + c) < 0f)
                (b, c) = (c, b);
            vertices[i] = a;
            vertices[i + 1] = b;
            vertices[i + 2] = c;
            indices[i] = i;
            indices[i + 1] = i + 1;
            indices[i + 2] = i + 2;
        }

        Mesh mesh = new Mesh { name = "Meteor" };
        mesh.vertices = vertices;
        mesh.triangles = indices;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    // 中心が深く、縁が少し盛り上がったお椀形のくぼみ
    private float CraterDent(Vector3 direction, Vector3[] centers, float[] cosLimits)
    {
        float dent = 0f;
        for (int i = 0; i < centers.Length; i++)
        {
            float cos = Vector3.Dot(direction, centers[i]);
            float limit = cosLimits[i];
            if (cos <= limit - (1f - limit) * 0.4f) continue;

            // t: 中心0、縁1
            float t = Mathf.Clamp01((1f - cos) / Mathf.Max(0.0001f, 1f - limit));
            if (t < 1f)
                dent += craterDepth * (1f - t * t);
            else
                dent -= craterDepth * 0.25f * Mathf.Clamp01(1f - (t - 1f) / 0.4f);
        }
        return dent;
    }

    // 3方向の平面のPerlinノイズを混ぜた、簡易的な3Dノイズ(0〜1)
    private static float Noise(Vector3 p)
    {
        return (Mathf.PerlinNoise(p.x, p.y) + Mathf.PerlinNoise(p.y, p.z) + Mathf.PerlinNoise(p.z, p.x)) / 3f;
    }

    private static void BuildIcosphere(int subdivisionCount, out List<Vector3> vertices, out List<int> triangles)
    {
        float t = (1f + Mathf.Sqrt(5f)) / 2f;
        vertices = new List<Vector3>
        {
            new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
            new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
            new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1),
        };
        for (int i = 0; i < vertices.Count; i++) vertices[i] = vertices[i].normalized;

        triangles = new List<int>
        {
            0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11,
            1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
            3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9,
            4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
        };

        for (int s = 0; s < subdivisionCount; s++)
        {
            Dictionary<long, int> midpoints = new Dictionary<long, int>();
            List<int> next = new List<int>(triangles.Count * 4);
            for (int i = 0; i < triangles.Count; i += 3)
            {
                int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
                int ab = Midpoint(a, b, vertices, midpoints);
                int bc = Midpoint(b, c, vertices, midpoints);
                int ca = Midpoint(c, a, vertices, midpoints);
                next.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
            }
            triangles = next;
        }
    }

    private static int Midpoint(int a, int b, List<Vector3> vertices, Dictionary<long, int> cache)
    {
        long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
        if (cache.TryGetValue(key, out int index)) return index;
        index = vertices.Count;
        vertices.Add(((vertices[a] + vertices[b]) * 0.5f).normalized);
        cache[key] = index;
        return index;
    }

    private void OnValidate()
    {
        maxRadius = Mathf.Max(minRadius, maxRadius);
        maxElongation = Mathf.Max(minElongation, maxElongation);
        maxCraters = Mathf.Max(minCraters, maxCraters);
        maxCraterAngle = Mathf.Max(minCraterAngle, maxCraterAngle);
        maxBrightness = Mathf.Max(minBrightness, maxBrightness);
    }
}
