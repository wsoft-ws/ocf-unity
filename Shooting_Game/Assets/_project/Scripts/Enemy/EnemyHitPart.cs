using UnityEngine;

public enum EnemyPartType
{
    a,
    b,
    c
}

public class EnemyHitPart : MonoBehaviour
{
    [Header("このオブジェクトの部位")]
    [SerializeField]
    private EnemyPartType partType =
        EnemyPartType.a;

    public EnemyPartType PartType => partType;
}