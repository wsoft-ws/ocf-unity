using UnityEngine;

// カメラの移動ルートのように、Transformを直接動かしているオブジェクトの速度と角速度を毎フレーム測る。
// FollowMovingFrameを付けた弾は、この動きに合わせて一緒に動く。
public class MovingFrame : MonoBehaviour
{
    // 準備画面への切り替えなどで瞬間移動したときは、速度として扱わない
    private const float MaximumSpeed = 5000f;

    private Vector3 lastPosition;
    private Quaternion lastRotation;
    private bool hasLast;

    public Vector3 Velocity { get; private set; }
    public Vector3 AngularVelocity { get; private set; }
    public Vector3 Position => transform.position;
    public Quaternion Rotation => transform.rotation;

    // カメラはコルーチン(Updateの後)で動くので、動いた後のLateUpdateで測る
    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        Vector3 position = transform.position;
        Quaternion rotation = transform.rotation;

        if (hasLast && dt > 0f)
        {
            Vector3 velocity = (position - lastPosition) / dt;
            Velocity = velocity.magnitude <= MaximumSpeed ? velocity : Vector3.zero;

            (rotation * Quaternion.Inverse(lastRotation)).ToAngleAxis(out float angle, out Vector3 axis);
            if (angle > 180f) angle -= 360f;
            AngularVelocity = float.IsFinite(axis.x) ? axis * (angle * Mathf.Deg2Rad / dt) : Vector3.zero;
        }

        lastPosition = position;
        lastRotation = rotation;
        hasLast = true;
    }
}
