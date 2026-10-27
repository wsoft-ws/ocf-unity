using System.Collections.Generic;
using UnityEngine;

public class BackGroundMaker : MonoBehaviour
{
    [Header("参照")]
    [SerializeField] private GameManager gameManager;

    [Header("通常生成するプレハブ")]
    [SerializeField] private List<GameObject> backgroundPrefabs =
        new List<GameObject>();

    [Header("通常生成数")]
    [SerializeField, Min(0)] private int generateCount = 100;

    [Header("通常生成の経路からの距離")]
    [SerializeField, Min(0f)] private float minimumDistance = 500f;
    [SerializeField, Min(0f)] private float maximumDistance = 1000f;

    [Header("追加生成するプレハブ")]
    [Tooltip("通常生成とは別の距離帯に生成するプレハブです。WAVEごとの設定ではありません。")]
    [SerializeField] private List<GameObject> additionalBackgroundPrefabs =
        new List<GameObject>();

    [Header("追加生成数")]
    [SerializeField, Min(0)] private int additionalGenerateCount = 100;

    [Header("追加生成の経路からの距離")]
    [Tooltip("追加プレハブを生成できる、経路からの最小距離です。")]
    [SerializeField, Min(0f)] private float additionalMinimumDistance = 1500f;
    [Tooltip("追加プレハブを生成できる、経路からの最大距離です。")]
    [SerializeField, Min(0f)] private float additionalMaximumDistance = 2500f;

    [Header("経路設定")]
    [Tooltip("GameManagerのTurn Radiusと同じ値にしてください")]
    [SerializeField, Min(0.01f)] private float turnRadius = 1600f;

    [Tooltip("プレハブの大きさに加えて確保する余白")]
    [SerializeField, Min(0f)] private float additionalClearance = 0f;

    [Header("開始上昇・終了降下軌道の除外")]
    [Tooltip("GameManagerのResult Yと同じワールドY座標にしてください。")]
    [SerializeField] private float resultY = -10f;

    [Tooltip("開始時の垂直上昇軌道と、終了時の旋回降下領域も距離判定に含めます。")]
    [SerializeField] private bool excludeAscentAndDescentRoutes = true;

    [Header("生成設定")]
    [SerializeField] private bool useRandomRotation = true;

    [Tooltip("条件を満たす座標が見つからない場合の再抽選上限")]
    [SerializeField, Min(1)] private int maximumAttemptsPerObject = 1000;

    private struct RoutePart
    {
        public bool isArc;
        public Vector2 start;
        public Vector2 end;
        public Vector2 center;
        public float startAngle;
        public float endAngle;

        public static RoutePart Line(Vector2 start, Vector2 end)
        {
            return new RoutePart
            {
                isArc = false,
                start = start,
                end = end
            };
        }

        public static RoutePart Arc(
            Vector2 center,
            float startAngle,
            float endAngle)
        {
            return new RoutePart
            {
                isArc = true,
                center = center,
                startAngle = startAngle,
                endAngle = endAngle
            };
        }
    }

    private readonly List<RoutePart> routeParts = new List<RoutePart>();
    private readonly List<float> accumulatedRouteLengths = new List<float>();
    private float totalRouteLength;
    private Vector3 routeOrigin;

    private void Awake()
    {
        if (gameManager == null)
            gameManager = FindFirstObjectByType<GameManager>();
    }

    private void Start()
    {
        GenerateBackgroundObjects();
    }

    public void GenerateBackgroundObjects()
    {
        if (gameManager == null)
        {
            Debug.LogError("BackGroundMakerにGameManagerを設定してください。", this);
            return;
        }

        bool hasNormalPrefab = HasValidPrefab(backgroundPrefabs);
        bool hasAdditionalPrefab = HasValidPrefab(additionalBackgroundPrefabs);

        if (!hasNormalPrefab && !hasAdditionalPrefab)
        {
            Debug.LogError(
                "BackGroundMakerの通常生成リストと追加生成リストに有効なプレハブがありません。",
                this);
            return;
        }

        routeOrigin = gameManager.RouteOrigin;
        BuildRouteParts();

        int normalGeneratedCount = 0;
        int additionalGeneratedCount = 0;

        if (generateCount > 0)
        {
            if (hasNormalPrefab)
            {
                normalGeneratedCount = GenerateObjectsInDistanceBand(
                    backgroundPrefabs,
                    generateCount,
                    minimumDistance,
                    maximumDistance,
                    "通常背景");
            }
            else
            {
                Debug.LogWarning(
                    "通常生成数は1以上ですが、通常生成リストに有効なプレハブがありません。",
                    this);
            }
        }

        if (additionalGenerateCount > 0)
        {
            if (hasAdditionalPrefab)
            {
                additionalGeneratedCount = GenerateObjectsInDistanceBand(
                    additionalBackgroundPrefabs,
                    additionalGenerateCount,
                    additionalMinimumDistance,
                    additionalMaximumDistance,
                    "追加背景");
            }
            else
            {
                Debug.LogWarning(
                    "追加生成数は1以上ですが、追加生成リストに有効なプレハブがありません。",
                    this);
            }
        }

        Debug.Log(
            $"背景オブジェクトを通常{normalGeneratedCount}個、追加{additionalGeneratedCount}個生成しました。",
            this);
    }

    private int GenerateObjectsInDistanceBand(
        List<GameObject> prefabs,
        int count,
        float configuredMinimumDistance,
        float configuredMaximumDistance,
        string groupName)
    {
        float minimum = Mathf.Min(
            configuredMinimumDistance,
            configuredMaximumDistance);
        float maximum = Mathf.Max(
            configuredMinimumDistance,
            configuredMaximumDistance);
        int generatedCount = 0;

        for (int i = 0; i < count; i++)
        {
            GameObject selectedPrefab = GetRandomPrefab(prefabs);
            if (selectedPrefab == null)
                continue;

            // プレハブ全体が指定距離帯の内側に収まるよう、
            // プレハブのおおよその外接半径と余白を反映する。
            float prefabRadius = GetPrefabBoundingRadius(selectedPrefab);
            float effectiveMinimum =
                minimum + prefabRadius + additionalClearance;
            float effectiveMaximum = maximum - prefabRadius;

            if (effectiveMaximum < effectiveMinimum ||
                !TryFindSpawnPosition(
                    effectiveMinimum,
                    effectiveMaximum,
                    out Vector3 position))
            {
                Debug.LogWarning(
                    $"{groupName}{i + 1}個目の生成位置を決定できませんでした。" +
                    "プレハブが指定距離帯に対して大きすぎるか、" +
                    "再抽選回数が不足している可能性があります。",
                    this);
                continue;
            }

            Quaternion rotation = useRandomRotation
                ? Random.rotation
                : selectedPrefab.transform.rotation;

            GameObject instance = Instantiate(
                selectedPrefab,
                position,
                rotation,
                transform);
            instance.name = $"{groupName}_{generatedCount + 1}_{instance.name}";
            generatedCount++;
        }

        Debug.Log(
            $"{groupName}を{generatedCount}/{count}個生成しました。" +
            $" 経路からの設定距離: {minimum}～{maximum}",
            this);

        return generatedCount;
    }

    private void BuildRouteParts()
    {
        routeParts.Clear();
        float r = turnRadius;

        routeParts.Add(RoutePart.Line(
            new Vector2(0f, 0f),
            new Vector2(0f, 50f)));
        routeParts.Add(RoutePart.Arc(
            new Vector2(r, 50f), 180f, 90f));

        routeParts.Add(RoutePart.Line(
            new Vector2(r, 50f + r),
            new Vector2(r + 30f, 50f + r)));
        routeParts.Add(RoutePart.Arc(
            new Vector2(r + 30f, 50f), 90f, 0f));

        routeParts.Add(RoutePart.Line(
            new Vector2(2f * r + 30f, 50f),
            new Vector2(2f * r + 30f, 0f)));
        routeParts.Add(RoutePart.Arc(
            new Vector2(r + 30f, 0f), 0f, -90f));

        routeParts.Add(RoutePart.Line(
            new Vector2(r + 30f, -r),
            new Vector2(r, -r)));
        routeParts.Add(RoutePart.Arc(
            new Vector2(r, 0f), -90f, -180f));

        BuildRouteLengthTable();
    }

    private void BuildRouteLengthTable()
    {
        accumulatedRouteLengths.Clear();
        totalRouteLength = 0f;

        foreach (RoutePart part in routeParts)
        {
            float length = part.isArc
                ? turnRadius * Mathf.Abs(part.startAngle - part.endAngle) * Mathf.Deg2Rad
                : Vector2.Distance(part.start, part.end);

            totalRouteLength += length;
            accumulatedRouteLengths.Add(totalRouteLength);
        }
    }

    private bool TryFindSpawnPosition(
        float minimum,
        float maximum,
        out Vector3 spawnPosition)
    {
        for (int attempt = 0; attempt < maximumAttemptsPerObject; attempt++)
        {
            RoutePart part = GetRandomPartByLength();
            Vector3 routePoint = GetRandomPointOnPart(part);

            // 球殻内で体積が均等になる半径を選ぶ。
            float radius = Mathf.Pow(
                Random.Range(
                    minimum * minimum * minimum,
                    maximum * maximum * maximum),
                1f / 3f);

            Vector3 candidate = routePoint + Random.onUnitSphere * radius;
            float actualDistance = GetDistanceFromEntireRoute(candidate);

            if (actualDistance >= minimum && actualDistance <= maximum)
            {
                spawnPosition = candidate;
                return true;
            }
        }

        spawnPosition = Vector3.zero;
        return false;
    }

    private RoutePart GetRandomPartByLength()
    {
        float value = Random.Range(0f, totalRouteLength);

        for (int i = 0; i < accumulatedRouteLengths.Count; i++)
        {
            if (value <= accumulatedRouteLengths[i])
                return routeParts[i];
        }

        return routeParts[routeParts.Count - 1];
    }

    private Vector3 GetRandomPointOnPart(RoutePart part)
    {
        Vector2 point;

        if (!part.isArc)
        {
            point = Vector2.Lerp(part.start, part.end, Random.value);
        }
        else
        {
            float angle = Mathf.Lerp(
                part.startAngle,
                part.endAngle,
                Random.value);
            float radians = angle * Mathf.Deg2Rad;
            point = part.center + new Vector2(
                Mathf.Cos(radians),
                Mathf.Sin(radians)) * turnRadius;
        }

        return routeOrigin + new Vector3(point.x, 0f, point.y);
    }

    private float GetDistanceFromEntireRoute(Vector3 worldPosition)
    {
        Vector3 local = worldPosition - routeOrigin;
        Vector2 point = new Vector2(local.x, local.z);
        float verticalDistance = Mathf.Abs(local.y);
        float minimumSqrDistance = float.PositiveInfinity;

        // 通常経路はrouteOrigin.yの高さにあるものとして距離を計算する。
        foreach (RoutePart part in routeParts)
        {
            float horizontalDistance = part.isArc
                ? DistanceToArc(point, part)
                : DistanceToLineSegment(point, part.start, part.end);

            float sqrDistance =
                horizontalDistance * horizontalDistance +
                verticalDistance * verticalDistance;

            minimumSqrDistance = Mathf.Min(minimumSqrDistance, sqrDistance);
        }

        if (excludeAscentAndDescentRoutes)
        {
            // 開始時は経路原点の真下からrouteOriginまで垂直に上昇する。
            Vector3 ascentStart = new Vector3(
                routeOrigin.x,
                resultY,
                routeOrigin.z);
            Vector3 ascentEnd = routeOrigin;
            float ascentDistance = DistanceToLineSegment3D(
                worldPosition,
                ascentStart,
                ascentEnd);
            minimumSqrDistance = Mathf.Min(
                minimumSqrDistance,
                ascentDistance * ascentDistance);

            // 終了時は最後の90度円弧上を旋回しながら降下する。
            // 降下率や旋回速度が変わっても軌道付近を確実に空けるため、
            // 最後の円弧をgameplayYからresultYまで縦に広げた領域全体を除外する。
            RoutePart returnArc = routeParts[routeParts.Count - 1];
            float returnHorizontalDistance = DistanceToArc(point, returnArc);
            float minimumY = Mathf.Min(resultY, routeOrigin.y);
            float maximumY = Mathf.Max(resultY, routeOrigin.y);
            float returnVerticalDistance = DistanceToRange(
                worldPosition.y,
                minimumY,
                maximumY);
            float returnSqrDistance =
                returnHorizontalDistance * returnHorizontalDistance +
                returnVerticalDistance * returnVerticalDistance;
            minimumSqrDistance = Mathf.Min(
                minimumSqrDistance,
                returnSqrDistance);
        }

        return Mathf.Sqrt(minimumSqrDistance);
    }

    private static float DistanceToLineSegment3D(
        Vector3 point,
        Vector3 start,
        Vector3 end)
    {
        Vector3 segment = end - start;
        float sqrLength = segment.sqrMagnitude;

        if (sqrLength <= Mathf.Epsilon)
            return Vector3.Distance(point, start);

        float t = Mathf.Clamp01(
            Vector3.Dot(point - start, segment) / sqrLength);
        Vector3 closest = start + segment * t;
        return Vector3.Distance(point, closest);
    }

    private static float DistanceToRange(
        float value,
        float minimum,
        float maximum)
    {
        if (value < minimum)
            return minimum - value;
        if (value > maximum)
            return value - maximum;
        return 0f;
    }

    private float DistanceToArc(Vector2 point, RoutePart arc)
    {
        Vector2 fromCenter = point - arc.center;
        float pointAngle = Mathf.Atan2(
            fromCenter.y,
            fromCenter.x) * Mathf.Rad2Deg;

        if (IsAngleOnClockwiseArc(
            pointAngle,
            arc.startAngle,
            arc.endAngle))
        {
            return Mathf.Abs(fromCenter.magnitude - turnRadius);
        }

        Vector2 startPoint = PointOnCircle(arc.center, arc.startAngle);
        Vector2 endPoint = PointOnCircle(arc.center, arc.endAngle);

        return Mathf.Min(
            Vector2.Distance(point, startPoint),
            Vector2.Distance(point, endPoint));
    }

    private static bool IsAngleOnClockwiseArc(
        float angle,
        float startAngle,
        float endAngle)
    {
        // 時計回りは角度が減少する方向。
        // -180度と180度の境界をまたいでも正しく判定できるよう、
        // 開始角からの時計回り移動量で比較する。
        float totalClockwiseAngle = Mathf.Repeat(
            startAngle - endAngle,
            360f);
        float pointClockwiseAngle = Mathf.Repeat(
            startAngle - angle,
            360f);

        return pointClockwiseAngle <= totalClockwiseAngle + 0.0001f;
    }

    private Vector2 PointOnCircle(Vector2 center, float angle)
    {
        float radians = angle * Mathf.Deg2Rad;
        return center + new Vector2(
            Mathf.Cos(radians),
            Mathf.Sin(radians)) * turnRadius;
    }

    private static float DistanceToLineSegment(
        Vector2 point,
        Vector2 start,
        Vector2 end)
    {
        Vector2 segment = end - start;
        float sqrLength = segment.sqrMagnitude;

        if (sqrLength <= Mathf.Epsilon)
            return Vector2.Distance(point, start);

        float t = Mathf.Clamp01(
            Vector2.Dot(point - start, segment) / sqrLength);
        Vector2 closest = start + segment * t;
        return Vector2.Distance(point, closest);
    }

    private static float GetPrefabBoundingRadius(GameObject prefab)
    {
        Renderer[] renderers = prefab.GetComponentsInChildren<Renderer>(true);
        float radius = 0f;

        foreach (Renderer renderer in renderers)
        {
            if (renderer == null) continue;
            radius = Mathf.Max(radius, renderer.bounds.extents.magnitude);
        }

        Collider[] colliders = prefab.GetComponentsInChildren<Collider>(true);
        foreach (Collider collider in colliders)
        {
            if (collider == null) continue;
            radius = Mathf.Max(radius, collider.bounds.extents.magnitude);
        }

        return radius;
    }

    private static bool HasValidPrefab(List<GameObject> prefabs)
    {
        if (prefabs == null || prefabs.Count == 0)
            return false;

        foreach (GameObject prefab in prefabs)
            if (prefab != null) return true;

        return false;
    }

    private static GameObject GetRandomPrefab(List<GameObject> prefabs)
    {
        if (prefabs == null || prefabs.Count == 0)
            return null;

        int startIndex = Random.Range(0, prefabs.Count);

        for (int i = 0; i < prefabs.Count; i++)
        {
            GameObject prefab = prefabs[(startIndex + i) % prefabs.Count];

            if (prefab != null) return prefab;
        }

        return null;
    }
}
