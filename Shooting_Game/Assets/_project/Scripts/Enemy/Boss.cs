using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Rigidbody), typeof(Collider))]
public class Boss : Enemy
{
    public enum BossRouteType { Camera1, Camera2 }
    [System.Serializable] public class DefeatedSpawnEntry { public GameObject prefab; [Min(0)] public int count = 1; }

    [Header("参照")]
    [SerializeField] private GameManager gameManager;
    [SerializeField] private Camera camera1, camera2;
    [Header("軌道選択")]
    [SerializeField] private BossRouteType selectedRouteType;
    [SerializeField] private bool hasSelectedRoute;
    [Tooltip("オンなら常にCamera 2(中央画面)の軌道を使い、出発点と到着点をその画面内に収める。Camera 1(左画面)に出て撃てなくなるのを防ぐ。")]
    [SerializeField] private bool keepInCamera2Screen = true;
    [Tooltip("中央画面に収めるとき、画面の端からどれだけ内側に置くか(1で画面の端まで、0.6で中央寄りの6割の範囲)。")]
    [SerializeField, Range(.1f,1)] private float screenMargin = .6f;
    [Header("Camera 1基準の相対座標範囲")]
    [SerializeField] private Vector2 relativeXRange = new Vector2(-80,80), relativeYRange = new Vector2(-30,30), relativeZRange = new Vector2(100,200);
    [SerializeField, Min(0)] private float minimumRelativeRouteLength = 40;
    [Header("生成時に決定された相対座標")]
    [SerializeField] private Vector3 startRelativePosition, endRelativePosition;
    [Header("WAVE4設定")]
    [Tooltip("GameManagerのWAVE4時間と同じ値にしてください。")]
    [SerializeField, Min(.01f)] private float wave4Duration = 30;
    [SerializeField] private bool useManualProgress;
    [SerializeField, Range(-20,1)] private float manualProgress;
    [Header("確定済みワールド直線")]
    [SerializeField] private Vector3 startWorldPosition, endWorldPosition, worldVelocity;
    [SerializeField] private float calculatedProgress;
    [SerializeField] private bool hasCalculatedWorldRoute;
    [Header("ランダム回転（度/秒）")]
    [SerializeField] private Vector3 minimumAngularVelocity = new Vector3(-20,-20,-20), maximumAngularVelocity = new Vector3(20,20,20), selectedAngularVelocity;
    [Header("ダメージスコア")]
    [SerializeField, Min(0)] private int damageScoreMultiplier = 100, defeatBonusScore = 1000;
    [Header("撃破時の生成設定")]
    [SerializeField] private List<DefeatedSpawnEntry> defeatedSpawnEntries = new List<DefeatedSpawnEntry>();
    [SerializeField, Min(0)] private float defeatedSpawnRadius, defeatedSpawnMaximumSpeed = 10;
    [SerializeField] private Transform defeatedSpawnParent;

    private Rigidbody body; private Quaternion routeInitialRotation;
    private Vector3 initialPosition;
    private Quaternion initialRotation;
    public BossRouteType SelectedRouteType=>selectedRouteType; public Vector3 StartRelativePosition=>startRelativePosition; public Vector3 EndRelativePosition=>endRelativePosition; public Vector3 StartWorldPosition=>startWorldPosition; public Vector3 EndWorldPosition=>endWorldPosition; public Vector3 WorldVelocity=>worldVelocity; public float CalculatedProgress=>calculatedProgress;

    protected override void Awake(){base.Awake();body=GetComponent<Rigidbody>();initialPosition=transform.position;initialRotation=transform.rotation;if(gameManager==null)gameManager=FindFirstObjectByType<GameManager>();SelectRandomRoute();GenerateRandomRelativeRoute();SelectRandomAngularVelocity();CalculateFixedWorldRoute();}
    private void FixedUpdate(){if(isDead||gameManager==null||gameManager.CurrentState!=GameManager.GameState.Wave4)return;if(!hasCalculatedWorldRoute)CalculateFixedWorldRoute();UpdateLinearWorldMovement();Quaternion q=Quaternion.Euler(selectedAngularVelocity*Time.fixedDeltaTime);if(body)body.MoveRotation(body.rotation*q);else transform.rotation*=q;}
    private void SelectRandomRoute(){selectedRouteType=keepInCamera2Screen?BossRouteType.Camera2:Random.value<.5f?BossRouteType.Camera1:BossRouteType.Camera2;hasSelectedRoute=true;}
    private Vector3 RandomRelative(){float z=Random.Range(relativeZRange.x,relativeZRange.y);if(keepInCamera2Screen&&camera2!=null){float h=Mathf.Tan(camera2.fieldOfView*.5f*Mathf.Deg2Rad)*z*screenMargin,w=h*camera2.aspect;return new Vector3(Random.Range(-w,w),Random.Range(-h,h),z);}return new Vector3(Random.Range(relativeXRange.x,relativeXRange.y),Random.Range(relativeYRange.x,relativeYRange.y),z);}
    private void GenerateRandomRelativeRoute(){startRelativePosition=RandomRelative();endRelativePosition=startRelativePosition;for(int i=0;i<64;i++){endRelativePosition=RandomRelative();if(Vector3.Distance(startRelativePosition,endRelativePosition)>=minimumRelativeRouteLength)break;}}
    private Camera SelectedCamera()=>selectedRouteType==BossRouteType.Camera1?camera1:camera2;
    private void CalculateFixedWorldRoute(){if(!hasSelectedRoute)SelectRandomRoute();if(gameManager==null||gameManager.CameraParent==null){hasCalculatedWorldRoute=false;return;}Camera cam=SelectedCamera();if(cam==null){Debug.LogError($"選択軌道のカメラが設定されていません: {selectedRouteType}",this);hasCalculatedWorldRoute=false;return;}routeInitialRotation=EstimateInitialRouteRotation();float r=gameManager.TurnRadius,b=gameManager.Wave2And4Distance;Vector3 o=gameManager.RouteOrigin;Vector3 sp=new Vector3(o.x+r+b,o.y,o.z-r),ep=new Vector3(o.x+r,o.y,o.z-r);Quaternion rot=routeInitialRotation*Quaternion.Euler(0,270,0);Matrix4x4 rel=gameManager.CameraParent.worldToLocalMatrix*cam.transform.localToWorldMatrix;startWorldPosition=(Matrix4x4.TRS(sp,rot,Vector3.one)*rel).MultiplyPoint3x4(startRelativePosition);endWorldPosition=(Matrix4x4.TRS(ep,rot,Vector3.one)*rel).MultiplyPoint3x4(endRelativePosition);worldVelocity=(endWorldPosition-startWorldPosition)/Mathf.Max(.01f,wave4Duration);hasCalculatedWorldRoute=true;}
    private Quaternion EstimateInitialRouteRotation(){float yaw=0;switch(gameManager.CurrentState){case GameManager.GameState.Wave2:yaw=90;break;case GameManager.GameState.Wave3:yaw=180;break;case GameManager.GameState.Wave4:case GameManager.GameState.ReturningToResult:yaw=270;break;}return gameManager.CameraParent.rotation*Quaternion.Inverse(Quaternion.Euler(0,yaw,0));}
    private void UpdateLinearWorldMovement(){if(!hasCalculatedWorldRoute)return;calculatedProgress=useManualProgress?manualProgress:1-gameManager.TotalRemainingTime/Mathf.Max(.01f,wave4Duration);Vector3 p=Vector3.LerpUnclamped(startWorldPosition,endWorldPosition,calculatedProgress);if(body)body.MovePosition(p);else transform.position=p;}
    private void SelectRandomAngularVelocity(){selectedAngularVelocity=new Vector3(Random.Range(minimumAngularVelocity.x,maximumAngularVelocity.x),Random.Range(minimumAngularVelocity.y,maximumAngularVelocity.y),Random.Range(minimumAngularVelocity.z,maximumAngularVelocity.z));}
    public override void ReceiveDamage(int damage,Bullet attacker){if(isDead||damage<=0)return;int before=currentHealth;currentHealth=Mathf.Max(0,currentHealth-damage);int units=before/10-currentHealth/10;if(attacker&&units>0)attacker.AddScoreToOwner(units*damageScoreMultiplier);if(currentHealth<=0)Die(attacker);}
    protected override void Die(Bullet attacker){if(isDead)return;isDead=true;currentHealth=0;if(body){body.linearVelocity=Vector3.zero;body.angularVelocity=Vector3.zero;}if(attacker){attacker.AddScoreToOwner(defeatBonusScore);attacker.ApplyDefeatedEnemyEffect(effectId,hitKind);}SpawnDefeatedPrefabs();Destroy(gameObject);}
    public void ResetForSession(){isDead=false;currentHealth=maxHealth;transform.SetPositionAndRotation(initialPosition,initialRotation);if(body){body.position=initialPosition;body.rotation=initialRotation;body.linearVelocity=Vector3.zero;body.angularVelocity=Vector3.zero;}hasCalculatedWorldRoute=false;calculatedProgress=0;SelectRandomRoute();GenerateRandomRelativeRoute();SelectRandomAngularVelocity();}
    private void SpawnDefeatedPrefabs(){if(defeatedSpawnEntries==null)return;Vector3 c=GetSpawnCenter();foreach(var e in defeatedSpawnEntries){if(e==null||e.prefab==null||e.count<=0)continue;for(int i=0;i<e.count;i++){Vector3 d=Random.onUnitSphere;GameObject o=Instantiate(e.prefab,c+d*Random.Range(0,defeatedSpawnRadius),Random.rotation,defeatedSpawnParent);Rigidbody rb=o.GetComponent<Rigidbody>()??o.GetComponentInChildren<Rigidbody>();if(rb){if(rb.isKinematic)rb.isKinematic=false;rb.linearVelocity=d*Random.Range(0,defeatedSpawnMaximumSpeed);}}}}
    private Vector3 GetSpawnCenter(){Collider[] cs=GetComponentsInChildren<Collider>(false);bool found=false;Bounds b=default;foreach(Collider c in cs){if(!c||!c.enabled||!c.gameObject.activeInHierarchy)continue;if(!found){b=c.bounds;found=true;}else b.Encapsulate(c.bounds);}return found?b.center:transform.position;}
    protected override void OnValidate(){base.OnValidate();Normalize(ref relativeXRange);Normalize(ref relativeYRange);Normalize(ref relativeZRange);minimumRelativeRouteLength=Mathf.Max(0,minimumRelativeRouteLength);wave4Duration=Mathf.Max(.01f,wave4Duration);damageScoreMultiplier=Mathf.Max(0,damageScoreMultiplier);defeatBonusScore=Mathf.Max(0,defeatBonusScore);defeatedSpawnRadius=Mathf.Max(0,defeatedSpawnRadius);defeatedSpawnMaximumSpeed=Mathf.Max(0,defeatedSpawnMaximumSpeed);Vector3 mn=Vector3.Min(minimumAngularVelocity,maximumAngularVelocity),mx=Vector3.Max(minimumAngularVelocity,maximumAngularVelocity);minimumAngularVelocity=mn;maximumAngularVelocity=mx;if(defeatedSpawnEntries!=null)foreach(var e in defeatedSpawnEntries)if(e!=null)e.count=Mathf.Max(0,e.count);}
    private static void Normalize(ref Vector2 r){if(r.x>r.y)r=new Vector2(r.y,r.x);}
}
