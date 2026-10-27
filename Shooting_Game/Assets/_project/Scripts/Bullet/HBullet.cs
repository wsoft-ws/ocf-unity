using UnityEngine;

[RequireComponent(typeof(Rigidbody), typeof(Collider))]
public class HBullet : Bullet
{
    [Header("ホーミング設定")]
    [Tooltip("追尾対象の取得・維持に使う上限値a。評価値がこの値以下の敵だけを追尾します。")]
    [SerializeField, Min(0f)] private float targetEvaluationLimit = 30f;

    [Tooltip("追尾開始時の方向修正割合。0なら直進、1なら即座に対象方向を向きます。")]
    [SerializeField, Range(0f, 1f)] private float directionCorrectionRatio = 0.1f;

    [Tooltip("同じ対象を追尾する物理フレームごとに、方向修正割合へ加算する値")]
    [SerializeField, Min(0f)] private float directionCorrectionIncreasePerFrame = 0.01f;

    [Tooltip("新しく追尾対象を選ぶときに許可する最大の最短回転角度。3なら3度以下を候補にします。")]
    [SerializeField, Range(0f, 180f)] private float maximumAcquisitionAngle = 3f;

    [Tooltip("発射されてから追尾対象の探索を始めるまでの物理フレーム数c")]
    [SerializeField, Min(0)] private int homingStartDelayFrames = 10;

    [Header("現在の追尾開始待ち")]
    [SerializeField, Min(0)] private int remainingHomingStartDelayFrames;

    [Tooltip("敵だけが含まれるLayerを指定すると探索負荷を抑えられます。")]
    [SerializeField] private LayerMask targetLayers = ~0;

    private const float RotationScale = 50f;

    private Rigidbody cachedRigidbody;
    private float travelSpeed;
    private bool hasTravelSpeed;
    private Enemy currentTarget;
    private float currentDirectionCorrectionRatio;

    protected override void Awake()
    {
        base.Awake();
        cachedRigidbody = GetComponent<Rigidbody>();
        remainingHomingStartDelayFrames =
            Mathf.Max(0, homingStartDelayFrames);
        ResetDirectionCorrectionRatio();
    }

    public override void SetTravelVelocity(Vector3 velocity)
    {
        if (cachedRigidbody == null)
            cachedRigidbody = GetComponent<Rigidbody>();

        travelSpeed = velocity.magnitude;
        hasTravelSpeed = travelSpeed > Mathf.Epsilon;

        if (cachedRigidbody != null)
            cachedRigidbody.linearVelocity = velocity;

        if (velocity.sqrMagnitude > Mathf.Epsilon)
            transform.rotation = Quaternion.LookRotation(velocity.normalized);
    }

    private void FixedUpdate()
    {
        if (!hasTravelSpeed || cachedRigidbody == null)
            return;

        Vector3 currentDirection =
            cachedRigidbody.linearVelocity.sqrMagnitude > Mathf.Epsilon
                ? cachedRigidbody.linearVelocity.normalized
                : transform.forward;

        if (remainingHomingStartDelayFrames > 0)
        {
            remainingHomingStartDelayFrames--;
            cachedRigidbody.linearVelocity =
                currentDirection.normalized * travelSpeed;
            return;
        }

        UpdateCurrentTarget(currentDirection);
        Vector3 newDirection = currentDirection;

        if (currentTarget != null)
        {
            Vector3 toTarget =
                currentTarget.transform.position - transform.position;

            if (toTarget.sqrMagnitude > Mathf.Epsilon)
            {
                Quaternion currentRotation =
                    Quaternion.LookRotation(currentDirection);
                Quaternion targetRotation =
                    Quaternion.LookRotation(toTarget.normalized);
                Quaternion newRotation = Quaternion.Slerp(
                    currentRotation,
                    targetRotation,
                    currentDirectionCorrectionRatio);

                newDirection = newRotation * Vector3.forward;
                transform.rotation = newRotation;

                currentDirectionCorrectionRatio = Mathf.Clamp01(
                    currentDirectionCorrectionRatio +
                    directionCorrectionIncreasePerFrame);
            }
        }

        cachedRigidbody.linearVelocity =
            newDirection.normalized * travelSpeed;
    }

    private void UpdateCurrentTarget(Vector3 currentDirection)
    {
        if (IsCurrentTargetValid(currentDirection))
            return;

        Enemy previousTarget = currentTarget;
        currentTarget = FindBestEnemy(currentDirection);

        if (currentTarget != previousTarget)
            ResetDirectionCorrectionRatio();
    }

    private void ResetDirectionCorrectionRatio()
    {
        currentDirectionCorrectionRatio =
            Mathf.Clamp01(directionCorrectionRatio);
    }

    private bool IsCurrentTargetValid(Vector3 currentDirection)
    {
        if (currentTarget == null || currentTarget.IsDead)
            return false;

        float evaluationValue = CalculateTargetEvaluation(
            currentDirection,
            currentTarget);

        if (evaluationValue > targetEvaluationLimit)
            return false;

        return true;
    }

    private Enemy FindBestEnemy(Vector3 currentDirection)
    {
        // 評価倍率は必ず1以上なので、距離がaを超える敵は必ず条件外になる。
        // そのためaをOverlapSphereの探索半径として使用できる。
        Collider[] hits = Physics.OverlapSphere(
            transform.position,
            targetEvaluationLimit,
            targetLayers,
            QueryTriggerInteraction.Collide);

        Enemy bestEnemy = null;
        float bestEvaluationValue = float.PositiveInfinity;

        foreach (Collider hit in hits)
        {
            if (hit == null)
                continue;

            Enemy enemy = hit.GetComponentInParent<Enemy>();

            if (enemy == null || enemy.IsDead)
                continue;

            Vector3 toEnemy =
                enemy.transform.position - transform.position;

            if (toEnemy.sqrMagnitude <= Mathf.Epsilon)
                continue;

            Quaternion currentRotation =
                Quaternion.LookRotation(currentDirection);
            Quaternion targetRotation =
                Quaternion.LookRotation(toEnemy.normalized);
            float requiredRotationAngle = Quaternion.Angle(
                currentRotation,
                targetRotation);

            // 新規取得時だけ、最短回転角が指定角度以下かを確認する。
            if (requiredRotationAngle > maximumAcquisitionAngle)
                continue;

            float evaluationValue = CalculateTargetEvaluation(
                currentDirection,
                enemy);

            if (evaluationValue > targetEvaluationLimit ||
                evaluationValue >= bestEvaluationValue)
            {
                continue;
            }

            bestEvaluationValue = evaluationValue;
            bestEnemy = enemy;
        }

        return bestEnemy;
    }

    private float CalculateTargetEvaluation(
        Vector3 currentDirection,
        Enemy enemy)
    {
        if (enemy == null)
            return float.PositiveInfinity;

        Vector3 toEnemy = enemy.transform.position - transform.position;
        float distance = toEnemy.magnitude;

        if (distance <= Mathf.Epsilon)
            return 0f;

        Quaternion currentRotation =
            Quaternion.LookRotation(currentDirection);
        Quaternion targetRotation =
            Quaternion.LookRotation(toEnemy / distance);

        Vector3 currentEuler = currentRotation.eulerAngles;
        Vector3 targetEuler = targetRotation.eulerAngles;

        // 各軸について、現在向きから対象向きまでの最短角度差を求める。
        float x = Mathf.DeltaAngle(currentEuler.x, targetEuler.x);
        float y = Mathf.DeltaAngle(currentEuler.y, targetEuler.y);
        float z = Mathf.DeltaAngle(currentEuler.z, targetEuler.z);

        float normalizedRotationMagnitude = Mathf.Sqrt(
            (x / RotationScale) * (x / RotationScale) +
            (y / RotationScale) * (y / RotationScale) +
            (z / RotationScale) * (z / RotationScale));

        return (1f + normalizedRotationMagnitude) * distance;
    }

    private void OnValidate()
    {
        targetEvaluationLimit = Mathf.Max(0f, targetEvaluationLimit);
        directionCorrectionRatio = Mathf.Clamp01(directionCorrectionRatio);
        directionCorrectionIncreasePerFrame = Mathf.Max(
            0f,
            directionCorrectionIncreasePerFrame);
        maximumAcquisitionAngle = Mathf.Clamp(
            maximumAcquisitionAngle,
            0f,
            180f);
        homingStartDelayFrames = Mathf.Max(0, homingStartDelayFrames);
        remainingHomingStartDelayFrames = Mathf.Max(
            0,
            remainingHomingStartDelayFrames);
    }
}
