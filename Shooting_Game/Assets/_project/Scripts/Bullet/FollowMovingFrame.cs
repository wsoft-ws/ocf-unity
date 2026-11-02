using UnityEngine;

// 互換性維持のためクラスとファイルは残す。
// 現在は何も処理せず、弾をカメラへ追従させない。
[RequireComponent(typeof(Rigidbody))]
public class FollowMovingFrame : MonoBehaviour
{
    private MovingFrame frame;

    public MovingFrame Frame => frame;

    public void Initialize(MovingFrame movingFrame)
    {
        // 呼び出し側との互換性のため参照だけ保存する。
        // 速度加算、速度除去、回転追従は行わない。
        frame = movingFrame;
    }
}
