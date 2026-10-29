using UnityEngine;

// Debris lives in world space. Only the actively flying UFO follows the ship's
// trajectory; camera rotation never repositions ordinary targets.
public sealed class MissionTarget : MonoBehaviour
{
    public MissionDirector Director { get; private set; }
    public bool IsBoss { get; private set; }
    public bool IsThreat { get; private set; }
    public Enemy Enemy { get; private set; }
    public Camera View { get; private set; } // Spawn provenance, not a visibility restriction.
    public bool IsElemental { get; private set; }
    public bool IsArmored { get; private set; }
    public Vector3 Center => worldCenter;
    public Vector3 PreviousCenter { get; private set; }
    public Vector3 MotionVelocity => (worldCenter - PreviousCenter) / Mathf.Max(0.0001f, Time.deltaTime);
    public float CollisionRadius { get; private set; }
    public bool ContactConsumed { get; set; }
    public float BossBearing { get; private set; }
    public string BossPhase { get; private set; }
    private float bornAt;
    private float flashUntil;
    private Renderer[] renderers;
    private MaterialPropertyBlock[] originals;
    private MaterialPropertyBlock flash;
    private bool flashing;
    private Vector3 spin;
    private Vector3 visualOffset;
    private Vector3 worldCenter;
    private Vector3 velocity;

    public void Initialize(MissionDirector director, Enemy enemy, Camera camera,
        bool boss, bool elemental, bool armored, Vector3 drift, bool threat = false)
    {
        Director = director;
        Enemy = enemy;
        View = camera;
        IsBoss = boss;
        IsThreat = threat;
        IsElemental = elemental;
        IsArmored = armored;
        bornAt = Time.time;
        worldCenter = transform.position;
        PreviousCenter = worldCenter;
        velocity = drift;
        spin = boss ? new Vector3(8, 35, 10) : Random.onUnitSphere * Random.Range(8f, 35f);
        transform.rotation = boss ? director.Manager.CameraParent.rotation * Quaternion.Euler(25, 0, 12) : Random.rotation;
        foreach (Rigidbody body in GetComponentsInChildren<Rigidbody>())
        {
            body.useGravity = false;
            body.isKinematic = true;
        }
        foreach (Collider collider in GetComponentsInChildren<Collider>()) collider.isTrigger = true;
        renderers = GetComponentsInChildren<Renderer>();
        Bounds bounds = new Bounds(transform.position, Vector3.zero);
        bool found = false;
        foreach (Renderer renderer in renderers)
        {
            if (!found) { bounds = renderer.bounds; found = true; }
            else bounds.Encapsulate(renderer.bounds);
        }
        float diameter = boss ? 46f : threat ? 6f : elemental ? 6f : armored ? Random.Range(10f, 15f) : Random.Range(5f, 11f);
        visualOffset = transform.InverseTransformPoint(bounds.center);
        transform.localScale *= diameter / Mathf.Max(0.01f, bounds.size.magnitude);
        CollisionRadius = diameter * 0.25f;
        originals = new MaterialPropertyBlock[renderers.Length];
        for (int i = 0; i < renderers.Length; i++)
        {
            originals[i] = new MaterialPropertyBlock();
            renderers[i].GetPropertyBlock(originals[i]);
        }
        flash = new MaterialPropertyBlock();
        SphereCollider assist = gameObject.AddComponent<SphereCollider>();
        assist.center = visualOffset;
        assist.radius = diameter * 0.4f / Mathf.Max(0.001f, Mathf.Abs(transform.lossyScale.x));
        assist.isTrigger = true;
        transform.position = worldCenter - transform.TransformVector(visualOffset);
        if (threat) SetTint(new Color(3f, 0.25f, 0.04f));
    }

    private void LateUpdate()
    {
        if (Director == null || !Director.Running) { Destroy(gameObject); return; }
        float age = Time.time - bornAt;
        PreviousCenter = worldCenter;
        Transform ship = Director.Manager.CameraParent;
        if (!IsBoss)
        {
            worldCenter += velocity * Time.deltaTime;
            Vector3 relative = worldCenter - ship.position;
            if (age > (IsThreat ? 7f : 26f) || relative.sqrMagnitude > 650f * 650f ||
                (Vector3.Dot(relative, ship.forward) < -140f && relative.magnitude > 160f))
            { Destroy(gameObject); return; }
        }
        else
        {
            // One world-space UFO sweeps across port, forward and starboard,
            // changing both range and elevation during its attack runs.
            BossBearing = Mathf.Sin(age * 0.56f) * 112f;
            float distance = 125f + Mathf.Sin(age * 0.9f + 1f) * 45f;
            Vector3 radial = ship.rotation * Quaternion.Euler(0, BossBearing, 0) * Vector3.forward;
            worldCenter = ship.position + radial * distance + Vector3.up * (Mathf.Sin(age * 0.8f) * 27f + 7f);
            float phase = age % 9f;
            BossPhase = phase < 3f ? "SWEEP / 横断飛行" : phase < 6f ? "DIVE / 接近飛行" : "FLANK / 側面旋回";
        }
        transform.Rotate(spin * Time.deltaTime, Space.Self);
        transform.position = worldCenter - transform.TransformVector(visualOffset);
        if (flashing && Time.time > flashUntil)
        {
            for (int i = 0; i < renderers.Length; i++)
                if (renderers[i] != null) renderers[i].SetPropertyBlock(originals[i]);
            flashing = false;
            if (IsThreat) SetTint(new Color(3f, 0.25f, 0.04f));
        }
    }

    public bool VisibleOn(Camera camera)
    {
        if (camera == null || !gameObject.activeInHierarchy) return false;
        Vector3 point = camera.WorldToViewportPoint(worldCenter);
        return point.z > camera.nearClipPlane && point.x > 0.02f && point.x < 0.98f && point.y > 0.08f && point.y < 0.9f;
    }

    private void SetTint(Color color)
    {
        MaterialPropertyBlock block = new MaterialPropertyBlock();
        block.SetColor("_BaseColor", color);
        block.SetColor("_Color", color);
        block.SetColor("_EmissionColor", color);
        foreach (Renderer renderer in renderers) if (renderer != null) renderer.SetPropertyBlock(block);
    }

    public void Hit(Bullet bullet)
    {
        if (bullet != null) Director.RecordHit(bullet.OwnerPlayerIndex);
        flash.SetColor("_BaseColor", Color.white * 2f);
        flash.SetColor("_Color", Color.white * 2f);
        flash.SetColor("_EmissionColor", MissionDirector.Cyan * 3f);
        foreach (Renderer renderer in renderers) if (renderer != null) renderer.SetPropertyBlock(flash);
        flashUntil = Time.time + 0.08f;
        flashing = true;
    }

    public void Defeated(Bullet bullet)
    {
        if (bullet != null) Director.RecordKill(bullet.OwnerPlayerIndex, worldCenter, IsElemental);
    }
}
