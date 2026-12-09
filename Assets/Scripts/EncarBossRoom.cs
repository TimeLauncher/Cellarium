using UnityEngine;

// 심장 지역 보스방 (엔카) 관리자 — 기획서 Cellarium_A14_Boss '보스방 구조 / 보스방 필요 개발 사항'.
//
// 흐름
//   ① 전투가 시작되면(보스가 PC를 발견) flowInterval(20초)마다 좌/우 중 하나의 혈류 + 상단 구역이 생긴다.
//      혈류는 flowDuration(8초) 뒤 사라진다. 상단 구역은 zoneLifetime(15~20초) 뒤 사라진다(수축 조직 바닥이 꺼지는 시점).
//   ② 상단 구역의 신경 다발을 부수면 낙하 혈전이 떨어지고, 부순 뒤 removeAfterNerveBroken(2~3초) 뒤 상단 구역이 사라진다.
//      - 혈전이 엔카에게 맞으면 → 그쪽은 '완료'. 이후 그쪽 혈류·상단 구역은 다시 생기지 않는다.
//      - 안 맞았으면 → 다음 혈류 주기에 상단 구역이 다시 생긴다 (신경 다발·혈전 원상복구).
//   ③ 좌우 모두 완료되면 혈류가 더 생기지 않는다. (엔카는 함정 2회 적중 후 돌진을 안 쓴다 — EncarBoss가 처리)
//   ④ 보스가 죽으면 조건과 상관없이 상단 구역·혈류가 전부 사라지고, enableOnDefeat 오브젝트를 켠다
//      (처치 후 연출 — 심장 코어·림프 게이트 등. 기획서상 아직 제외 파트라 켜기만 한다).
//
// 배치법 (좌/우 각각)
//   Blood Flow   : 혈류 오브젝트들의 부모 (BloodFlow 구간들). 처음엔 꺼 둬도 되고, 시작 시 자동으로 꺼진다.
//   Upper Zone   : 상단 구역 부모 — 수축 조직 바닥(PulseFloor), 신경 다발, 낙하 혈전, 분열 회복 영역을 전부 이 아래에.
//   Nerve        : 상단 구역의 신경 다발 (DestructibleActivator, Persistent 끔).
//   Clot         : 낙하 혈전 (FallingClot, Activators에 신경 다발 연결, Persistent 끔). 엔카 위로 떨어지는 자리에.
//   ★ 신경 다발·혈전의 Persistent를 끄지 않으면 한 번 쓰고 영영 사라진다 — 시작할 때 자동으로 꺼 준다.
//   엔카의 Upper Areas에는 상단 구역 전체를 덮는 트리거 박스를 넣는다(PC가 거기 있으면 추적 해제).
public class EncarBossRoom : MonoBehaviour
{
    [System.Serializable]
    public class Side
    {
        public string label = "Left";
        [Tooltip("혈류 오브젝트들의 부모 (켜져 있는 동안 흐름)")]
        public GameObject bloodFlow;
        [Tooltip("상단 구역 부모 (수축 조직 바닥·신경 다발·낙하 혈전·분열 회복 영역)")]
        public GameObject upperZone;
        [Tooltip("상단 구역의 신경 다발")]
        public DestructibleActivator nerve;
        [Tooltip("신경 다발에 연결된 낙하 혈전")]
        public FallingClot clot;

        [System.NonSerialized] public bool completed;
        [System.NonSerialized] public bool zoneOn;
        [System.NonSerialized] public float zoneTimer;
        [System.NonSerialized] public float flowTimer;
        [System.NonSerialized] public float breakTimer = -1f;
    }

    public EncarBoss boss;
    public Side left = new Side { label = "Left" };
    public Side right = new Side { label = "Right" };

    [Header("주기")]
    [Tooltip("전투 시작 후 첫 혈류가 생기기까지(초)")]
    [Min(0f)] public float firstFlowDelay = 20f;
    [Tooltip("혈류 + 상단 구역 생성 주기(초)")]
    [Min(1f)] public float flowInterval = 20f;
    [Tooltip("혈류가 생긴 뒤 사라지기까지(초)")]
    [Min(0.1f)] public float flowDuration = 8f;
    [Tooltip("상단 구역이 생긴 뒤 사라지기까지 (최소~최대 초) — 수축 조직 바닥이 꺼지는 시점")]
    public Vector2 zoneLifetime = new Vector2(15f, 20f);
    [Tooltip("신경 다발이 부서진 뒤 상단 구역이 사라지기까지 (최소~최대 초)")]
    public Vector2 removeAfterNerveBroken = new Vector2(2f, 3f);
    [Tooltip("켜면 좌우를 번갈아 생성, 끄면 무작위")]
    public bool alternateSides = false;

    [Header("처치 후")]
    [Tooltip("보스가 죽으면(또는 이미 잡은 상태로 들어오면) 켤 오브젝트 — 심장 코어, 림프 게이트 등")]
    public GameObject[] enableOnDefeat = new GameObject[0];

    bool fightStarted;
    bool finished;
    float cycleTimer;
    Side lastSide;

    void Awake()
    {
        foreach (var s in Sides())
        {
            if (s.nerve != null) s.nerve.persistent = false;
            if (s.clot != null) s.clot.persistent = false;
            if (s.bloodFlow != null) s.bloodFlow.SetActive(false);
            if (s.upperZone != null) s.upperZone.SetActive(false);
        }
        foreach (var go in enableOnDefeat) if (go != null) go.SetActive(false);
    }

    void OnEnable()
    {
        if (boss != null) boss.TrapHit += OnTrapHit;
    }

    void OnDisable()
    {
        if (boss != null) boss.TrapHit -= OnTrapHit;
    }

    Side[] Sides() => new[] { left, right };

    void Update()
    {
        if (finished) return;

        // 보스가 없으면(이미 잡아서 Start에서 사라짐) 또는 죽었으면 끝
        if (boss == null || boss.HasDied) { Finish(); return; }

        if (!fightStarted)
        {
            if (!boss.IsEngaged) return;
            fightStarted = true;
            cycleTimer = firstFlowDelay;
        }

        float dt = Time.deltaTime;
        cycleTimer -= dt;
        if (cycleTimer <= 0f)
        {
            cycleTimer = flowInterval;
            Side s = PickSide();
            if (s != null) OpenSide(s);
        }

        foreach (var s in Sides()) Tick(s, dt);
    }

    Side PickSide()
    {
        bool l = !left.completed, r = !right.completed;
        if (!l && !r) return null;
        if (l && !r) return left;
        if (r && !l) return right;
        if (alternateSides && lastSide != null) return lastSide == left ? right : left;
        return Random.value < 0.5f ? left : right;
    }

    // 혈류를 켜고, 상단 구역이 없으면 원상복구해서 연다
    void OpenSide(Side s)
    {
        lastSide = s;
        if (s.bloodFlow != null) s.bloodFlow.SetActive(true);
        s.flowTimer = flowDuration;

        if (s.zoneOn) return;
        if (s.nerve != null && s.nerve.IsDestroyed) s.nerve.Restore(); // 장치를 먼저 되돌려야 혈전이 바로 안 떨어진다
        if (s.clot != null) s.clot.Rearm();
        if (s.upperZone != null) s.upperZone.SetActive(true);
        s.zoneOn = true;
        s.zoneTimer = Random.Range(zoneLifetime.x, Mathf.Max(zoneLifetime.x, zoneLifetime.y));
        s.breakTimer = -1f;
    }

    void Tick(Side s, float dt)
    {
        if (s.flowTimer > 0f)
        {
            s.flowTimer -= dt;
            if (s.flowTimer <= 0f && s.bloodFlow != null) s.bloodFlow.SetActive(false);
        }

        if (!s.zoneOn) return;

        // 혈전이 떨어지는 중이면 상단 구역을 끄지 않는다 (혈전이 그 아래에 있어서 같이 사라진다)
        bool clotFalling = s.clot != null && s.clot.HasStartedFalling && !s.clot.IsDone;

        if (s.breakTimer < 0f && s.nerve != null && s.nerve.IsDestroyed)
            s.breakTimer = Random.Range(removeAfterNerveBroken.x, Mathf.Max(removeAfterNerveBroken.x, removeAfterNerveBroken.y));

        if (s.breakTimer >= 0f) s.breakTimer -= dt;
        s.zoneTimer -= dt;

        bool expired = s.zoneTimer <= 0f || (s.breakTimer >= 0f && s.breakTimer <= 0f);
        if (expired && !clotFalling) CloseZone(s);
    }

    void CloseZone(Side s)
    {
        s.zoneOn = false;
        s.breakTimer = -1f;
        if (s.upperZone != null) s.upperZone.SetActive(false);
    }

    void OnTrapHit(EncarBoss b, Object trap)
    {
        foreach (var s in Sides())
            if (s.clot != null && trap == s.clot)
            {
                s.completed = true;
                Debug.Log($"[EncarBossRoom] {s.label} 기믹 완료 (함정 적중 {b.TrapHits}회)");
            }
    }

    void Finish()
    {
        finished = true;
        foreach (var s in Sides())
        {
            s.flowTimer = 0f;
            if (s.bloodFlow != null) s.bloodFlow.SetActive(false);
            CloseZone(s);
        }
        foreach (var go in enableOnDefeat) if (go != null) go.SetActive(true);
    }
}
