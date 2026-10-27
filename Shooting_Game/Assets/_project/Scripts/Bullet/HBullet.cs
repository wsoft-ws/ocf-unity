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
        remainingHomingStartDelayFrames = Mathf.Max(0, homingStartDelayFrames);
        ResetDirectionCorrectionRatio();
    }

    public override void SetTravelVelocity(Vector3 velocity)
    {
        if (cachedRigidbody == null) cachedRigidbody = GetComponent<Rigidbody>();
        travelSpeed = velocity.magnitude;
        hasTravelSpeed = travelSpeed > Mathf.Epsilon;
        if (cachedRigidbody != null) cachedRigidbody.linearVelocity = velocity;
        if (velocity.sqrMagnitude > Mathf.Epsilon)
            transform.rotation = Quaternion.LookRotation(velocity.normalized);
    }

    private void FixedUpdate()
    {
        if (!hasTravelSpeed || cachedRigidbody == null) return;
        Vector3 currentDirection = cachedRigidbody.linearVelocity.sqrMagnitude > Mathf.Epsilon
            ? cachedRigidbody.linearVelocity.normalized : transform.forward;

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
            Vector3 toTarget = currentTarget.transform.position - transform.position;
            if (toTarget.sqrMagnitude > Mathf.Epsilon)
            {
                Quaternion newRotation = Quaternion.Slerp(
                    Quaternion.LookRotation(currentDirection),
                    Quaternion.LookRotation(toTarget.normalized),
                    currentDirectionCorrectionRatio);
                newDirection = newRotation * Vector3.forward;
                transform.rotation = newRotation;
                currentDirectionCorrectionRatio = Mathf.Clamp01(
                    currentDirectionCorrectionRatio + directionCorrectionIncreasePerFrame);
            }
        }
        cachedRigidbody.linearVelocity = newDirection.normalized * travelSpeed;
    }

    private void UpdateCurrentTarget(Vector3 currentDirection)
    {
        if (IsCurrentTargetValid(currentDirection)) return;
        Enemy previousTarget = currentTarget;
        currentTarget = FindBestEnemy(currentDirection);
        if (currentTarget != previousTarget) ResetDirectionCorrectionRatio();
    }

    private void ResetDirectionCorrectionRatio()
    {
        currentDirectionCorrectionRatio = Mathf.Clamp01(directionCorrectionRatio);
    }

    private bool IsCurrentTargetValid(Vector3 currentDirection)
    {
        if (currentTarget == null || currentTarget.IsDead) return false;
        return CalculateTargetEvaluation(currentDirection, currentTarget) <= targetEvaluationLimit;
    }

    private Enemy FindBestEnemy(Vector3 currentDirection)
    {
        Collider[] hits = Physics.OverlapSphere(
            transform.position, targetEvaluationLimit, targetLayers,
            QueryTriggerInteraction.Collide);
        Enemy bestEnemy = null;
        float bestValue = float.PositiveInfinity;
        Quaternion currentRotation = Quaternion.LookRotation(currentDirection);

        foreach (Collider hit in hits)
        {
            if (hit == null) continue;
            Enemy enemy = hit.GetComponentInParent<Enemy>();
            if (enemy == null || enemy.IsDead) continue;
            Vector3 toEnemy = enemy.transform.position - transform.position;
            if (toEnemy.sqrMagnitude <= Mathf.Epsilon) continue;
            float angle = Quaternion.Angle(
                currentRotation, Quaternion.LookRotation(toEnemy.normalized));
            if (angle > maximumAcquisitionAngle) continue;
            float value = CalculateTargetEvaluation(currentDirection, enemy);
            if (value > targetEvaluationLimit || value >= bestValue) continue;
            bestValue = value;
            bestEnemy = enemy;
        }
        return bestEnemy;
    }

    private float CalculateTargetEvaluation(Vector3 currentDirection, Enemy enemy)
    {
        if (enemy == null) return float.PositiveInfinity;
        Vector3 toEnemy = enemy.transform.position - transform.position;
        float distance = toEnemy.magnitude;
        if (distance <= Mathf.Epsilon) return 0f;
        Vector3 currentEuler = Quaternion.LookRotation(currentDirection).eulerAngles;
        Vector3 targetEuler = Quaternion.LookRotation(toEnemy / distance).eulerAngles;
        float x = Mathf.DeltaAngle(currentEuler.x, targetEuler.x);
        float y = Mathf.DeltaAngle(currentEuler.y, targetEuler.y);
        float z = Mathf.DeltaAngle(currentEuler.z, targetEuler.z);
        float rotationMagnitude = Mathf.Sqrt(
            Mathf.Pow(x / RotationScale, 2f) +
            Mathf.Pow(y / RotationScale, 2f) +
            Mathf.Pow(z / RotationScale, 2f));
        return (1f + rotationMagnitude) * distance;
    }

    protected override void OnValidate()
    {
        base.OnValidate();
        targetEvaluationLimit = Mathf.Max(0f, targetEvaluationLimit);
        directionCorrectionRatio = Mathf.Clamp01(directionCorrectionRatio);
        directionCorrectionIncreasePerFrame = Mathf.Max(0f, directionCorrectionIncreasePerFrame);
        maximumAcquisitionAngle = Mathf.Clamp(maximumAcquisitionAngle, 0f, 180f);
        homingStartDelayFrames = Mathf.Max(0, homingStartDelayFrames);
        remainingHomingStartDelayFrames = Mathf.Max(0, remainingHomingStartDelayFrames);
    }
}
