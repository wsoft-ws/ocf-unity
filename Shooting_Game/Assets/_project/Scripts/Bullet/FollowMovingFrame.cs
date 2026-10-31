using System.Collections;
using UnityEngine;

// 弾をMovingFrame(カメラの移動ルート)と一緒に動かす。
// 物理演算の直前にフレームの動きの分の速度を足し、直後に引き戻すので、弾のスクリプト(ホーミングなど)からは
// フレームが止まっているときと同じ速度に見える。フレームが回転した分は、弾の進む向きも一緒に回す。
// 弾のスクリプトのFixedUpdateで速度が決まった後に足すため、実行順を後ろにしている。
[DefaultExecutionOrder(100)]
[RequireComponent(typeof(Rigidbody))]
public class FollowMovingFrame : MonoBehaviour
{
    private MovingFrame frame;
    private Rigidbody body;
    private Vector3 addedVelocity;
    private Quaternion lastFrameRotation;

    public MovingFrame Frame => frame;

    public void Initialize(MovingFrame movingFrame)
    {
        frame = movingFrame;
        body = GetComponent<Rigidbody>();
        if (frame == null || body == null)
            return;

        lastFrameRotation = frame.Rotation;
        StartCoroutine(RemoveAfterPhysics());
    }

    private void FixedUpdate()
    {
        if (frame == null || body == null)
            return;

        // 並進に加えて、フレームの回転で弾の位置が振られる分(角速度×フレームの中心からの距離)も足す
        Vector3 offset = body.position - frame.Position;
        addedVelocity = frame.Velocity + Vector3.Cross(frame.AngularVelocity, offset);
        body.linearVelocity += addedVelocity;
    }

    private IEnumerator RemoveAfterPhysics()
    {
        WaitForFixedUpdate wait = new WaitForFixedUpdate();
        while (frame != null && body != null)
        {
            yield return wait;
            if (frame == null || body == null)
                yield break;

            body.linearVelocity -= addedVelocity;
            addedVelocity = Vector3.zero;

            // フレームが回った分だけ、フレームから見た進む向きも回す
            Quaternion rotation = frame.Rotation;
            Quaternion delta = rotation * Quaternion.Inverse(lastFrameRotation);
            body.linearVelocity = delta * body.linearVelocity;
            transform.rotation = delta * transform.rotation;
            lastFrameRotation = rotation;
        }
    }
}
