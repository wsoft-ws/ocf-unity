using UnityEngine;

[RequireComponent(typeof(Rigidbody), typeof(Collider))]
public class HBullet : Bullet
{
    [Header("ホーミング設定")]
    [SerializeField, Min(0f)] private float targetEvaluationLimit = 30f;
    [SerializeField, Range(0f, 1f)] private float directionCorrectionRatio = 0.1f;
    [SerializeField, Min(0f)] private float directionCorrectionIncreasePerFrame = 0.01f;
    [SerializeField, Range(0f, 180f)] private float maximumAcquisitionAngle = 3f;
    [SerializeField, Min(0)] private int homingStartDelayFrames = 10;

    [Header("現在の追尾開始待ち")]
    [SerializeField, Min(0)] private int remainingHomingStartDelayFrames;
    [SerializeField] private LayerMask targetLayers = ~0;

    private const float MaximumScoreForValueRatio = 10000f;

    private Rigidbody cachedRigidbody;
    private float travelSpeed;
    private bool hasTravelSpeed;
    private Enemy currentTarget;
    private float currentDirectionCorrectionRatio;

    protected override void Awake()
    {
        base.Awake();
        cachedRigidbody = GetComponent<Rigidbody>();
        remainingHomingStartDelayFrames = Mathf.Max(0, homingStartDelayFrames);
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
            cachedRigidbody.linearVelocity = currentDirection * travelSpeed;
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
                Quaternion newRotation = Quaternion.Slerp(
                    Quaternion.LookRotation(currentDirection),
                    Quaternion.LookRotation(toTarget.normalized),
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

        return IsEnemyWithinAcquisitionConditions(
            currentTarget,
            currentDirection,
            out _);
    }

    private Enemy FindBestEnemy(Vector3 currentDirection)
    {
        Collider[] hits = Physics.OverlapSphere(
            transform.position,
            targetEvaluationLimit,
            targetLayers,
            QueryTriggerInteraction.Collide);

        Enemy bestEnemy = null;
        int bestScoreValue = -1;
        float bestDistance = float.PositiveInfinity;

        foreach (Collider hit in hits)
        {
            if (hit == null)
                continue;

            Enemy enemy = hit.GetComponentInParent<Enemy>();

            if (enemy == null || enemy.IsDead)
                continue;

            if (!IsEnemyWithinAcquisitionConditions(
                    enemy,
                    currentDirection,
                    out float distance))
            {
                continue;
            }

            int scoreValue = enemy.ScoreValue;

            if (scoreValue < bestScoreValue)
                continue;

            // 同じ価値なら、より近い敵を選ぶ。
            if (scoreValue == bestScoreValue &&
                distance >= bestDistance)
            {
                continue;
            }

            bestEnemy = enemy;
            bestScoreValue = scoreValue;
            bestDistance = distance;
        }

        return bestEnemy;
    }

    private bool IsEnemyWithinAcquisitionConditions(
        Enemy enemy,
        Vector3 currentDirection,
        out float distance)
    {
        distance = float.PositiveInfinity;

        if (enemy == null || enemy.IsDead)
            return false;

        Vector3 toEnemy =
            enemy.transform.position - transform.position;

        distance = toEnemy.magnitude;

        if (distance <= Mathf.Epsilon)
            return true;

        float angle = Vector3.Angle(currentDirection, toEnemy);

        if (angle > maximumAcquisitionAngle)
            return false;

        float valueRatio =
            Mathf.Min(MaximumScoreForValueRatio, enemy.ScoreValue) /
            MaximumScoreForValueRatio;

        float maximumTargetDistance =
            targetEvaluationLimit * valueRatio;

        return distance <= maximumTargetDistance;
    }

    protected override void OnValidate()
    {
        base.OnValidate();
        targetEvaluationLimit = Mathf.Max(0f, targetEvaluationLimit);
        directionCorrectionRatio = Mathf.Clamp01(directionCorrectionRatio);
        directionCorrectionIncreasePerFrame =
            Mathf.Max(0f, directionCorrectionIncreasePerFrame);
        maximumAcquisitionAngle =
            Mathf.Clamp(maximumAcquisitionAngle, 0f, 180f);
        homingStartDelayFrames = Mathf.Max(0, homingStartDelayFrames);
        remainingHomingStartDelayFrames =
            Mathf.Max(0, remainingHomingStartDelayFrames);
    }
}
