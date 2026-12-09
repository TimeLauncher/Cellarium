using UnityEngine;

public class MonsterBase : MonoBehaviour, IConsumable
{
    [Header("스탯")]
    public float maxHp = 100f;
    public float moveSpeed = 3f;
    [Range(0f, 1f)]
    public float consumeThreshold = 0.25f; // HP 몇 % 이하면 섭취 가능

    // 기획서 A12~A13 '전체 몬스터 공통': 순찰 속도와 추적 속도를 따로 조정 (비행균에 있던 기능을 전체로)
    [Header("추적 속도 (순찰 속도와 분리)")]
    [Tooltip("켜면 추적할 때 아래 Chase Speed로 움직인다. 끄면 순찰·추적 모두 Move Speed. " +
             "비행균은 원래부터 Chase Speed로 추적하므로 이 체크와 상관없다")]
    public bool separateChaseSpeed = false;
    [Tooltip("추적 이동 속도 (Separate Chase Speed가 켜져 있을 때)")]
    public float chaseSpeed = 3f;

    [Header("감지")]
    public float detectionRange = 6f;
    public float detectionExpandMultiplier = 3f; // 탐지 이후 탐지범위 배율
    public LayerMask playerMask;
    public bool blockSightByTerrain = true; // 지형에 가로막히면 감지 취소
    public LayerMask obstructionMask;       // 미사용 — 맵이 레이어로 안 나뉘어 있어 CastSurface로 판정

    // 기획서 A12~A13: 순찰 중 PC를 발견하면 바로 달려들지 않고 'PC를 인지하는 시간' 동안 멈춘다
    [Tooltip("순찰 중 PC를 처음 발견했을 때 이동·공격 없이 멈춰 있는 시간(초). 0이면 바로 행동")]
    [Min(0f)] public float noticeDuration = 0f;
    [Tooltip("인지하는 순간 걸 애니메이터 트리거 이름. 컨트롤러에 이 이름의 트리거가 있을 때만 건다")]
    public string noticeTrigger = "Notice";
    [Tooltip("인지하는 순간 재생할 소리 (선택)")]
    public AudioClip noticeSound;
    [Tooltip("PC가 감지 범위 밖으로 나가거나 지형에 가려져도 이 시간(초) 동안은 계속 쫓다가 순찰로 돌아간다. 0이면 즉시 복귀")]
    [Min(0f)] public float chaseMemoryTime = 0f;

    [Header("낭떠러지 감지")]
    public bool avoidLedges = true;      // 지상형만 true. 비행/벽타기형은 Awake에서 끔
    public float ledgeCheckAhead = 0.3f; // 진행 방향 앞쪽 이만큼 지점의 발밑을 검사
    public float ledgeCheckDepth = 1.2f; // 이 깊이까지 바닥이 없으면 낭떠러지로 판단

    [Header("순찰")]
    public float patrolDistance = 3f;
    public float patrolPauseDuration = 1f;
    public float patrolDistanceVariance = 0f; // 0이면 기존과 동일(고정 거리), >0이면 구간마다 랜덤화
    public float patrolPauseVariance = 0f;

    [Header("추격 제한")]
    public float maxLeashDistance = 8f; // 순찰 원점에서 이 거리(타일) 이상 벗어나면 추격을 포기하고 원점으로 복귀 (0 = 무제한)

    [Header("행동 간 딜레이")]
    [Tooltip("공격 후딜레이(초). 공격이 하나뿐인 몬스터는 이 값이 그 공격의 후딜레이다. " +
             "공격이 여러 개인 몬스터(거미균·침식 거미균)는 공격마다 따로 있는 Recovery 값을 쓰고 이 값은 쓰지 않는다")]
    public float postAttackPause = 0.5f;
    [Tooltip("추적 중 PC가 반대편으로 넘어가 이동 방향이 바뀔 때 멈추는 시간(초). 모든 몬스터 공통, 0이면 멈추지 않는다")]
    public float turnPauseDuration = 0.5f;

    [Header("피격 넉백 (대시 등)")]
    public float knockbackResistance = 1f;    // 밀려나는 정도 배율 (0이면 아예 안 밀림)
    public float knockbackRecoverTime = 0.2f; // 이 시간 동안은 AI 이동이 넉백 속도를 덮어쓰지 않음
    public bool knockbackDuringAttack = false; // 공격 모션 중에도 넉백/정지에 영향받을지 (기본 false = 공격 중엔 안 밀리고 안 멈춤). 몬스터별로 조정

    [Header("공격")]
    public float attackRange = 1.5f;
    public float attackDamage = 10f;
    public float attackCooldown = 1.5f;
    public float knockbackForce = 5f;
    [Tooltip("넉백에 섞는 위쪽 성분 비율. 0이면 지금처럼 옆으로만 밀리고, 클수록 위로 띄우는 포물선이 된다 (0.6 정도가 대시 넉백과 같은 느낌)")]
    public float knockbackUpRatio = 0.5f;
    [Tooltip("켜면 몬스터보다 아래에 있는 플레이어도 위로 띄운다. 끄면 실제 상하 위치 관계를 그대로 따른다")]
    public bool knockbackAlwaysUp = true;
    public float stunDuration = 0.3f;

    [Header("히트박스")]
    public Collider2D attackHitbox; // Inspector에서 자식 오브젝트의 Collider2D 연결
    public bool showHitbox = false; // 공격 범위를 화면에 표시 (개발용 — 기획 요청으로 기본값 끔)
    public bool attackFrontOnly = true; // 바라보는 앞쪽만 공격 판정(뒤통수 안 때림). 히트박스도 방향 따라 뒤집힘

    [Header("공격 임시 타이머 (애니메이션 붙기 전까지만 사용)")]
    public float attackWindup = 0.2f;     // 판정 켜지는 시점
    public float attackActiveTime = 0.3f; // 판정 유지 시간

    [Header("섭취 대기 시간")]
    public float consumableLifetime = 5f; // 섭취 가능 상태로 이 시간 동안 방치되면 자동 소멸

    [Tooltip("섭취 가능 상태가 되면 사정거리 원을 표시하고, " +
             "마우스로 집기 쉬운 섭취 전용 원형 콜라이더를 자동으로 붙인다")]
    public bool showConsumeIndicator = true;

    [Header("피격 이펙트")]
    [Tooltip("맞은 자리에 터지는 이펙트. Prefab을 비워두면 임시 스파크가 런타임에 만들어진다")]
    public HitEffect.Settings hitEffect = new HitEffect.Settings
    {
        scale = 0.9f,
        lifetime = 0.3f,
        fallbackColor = new Color(1f, 0.85f, 0.35f, 1f),
    };

    [Tooltip("맞은 순간 스프라이트를 이 색으로 물들인다. 곱하기 틴트라 흰색이면 아무 변화가 없다")]
    public Color hitFlashColor = new Color(1f, 0.45f, 0.45f, 1f);

    [Tooltip("피격 시 스프라이트가 물드는 시간. 0이면 색 변화 없음")]
    public float hitFlashDuration = 0.12f;

    [Tooltip("켜면 피격 시 스프라이트가 흰 빛으로 점멸한다 (기획서 A14 — 대시·함정 등 모든 피해). 끄면 예전처럼 Hit Flash Color로 물든다")]
    public bool hitFlashWhite = true;
    [Tooltip("흰색 점멸 색. 알파 = 점멸 세기 (맞은 순간 최대, Hit Flash Duration 동안 사라짐)")]
    public Color hitFlashWhiteColor = new Color(1f, 1f, 1f, 0.85f);

    [Header("셀 드랍")]
    // 기본값은 전 몬스터 공통(총량 10 ÷ 5개 = 개당 2)이라 씬에 넣지 않고 여기 둔다.
    // 씬마다 박아두면 몬스터를 새로 놓을 때마다 빠뜨리고, 씬 저장 사고로 날아가기도 한다.
    // 몬스터별로 다르게 하고 싶으면 그 몬스터 인스펙터에서만 값을 바꾸면 된다.
    [Tooltip("처치 시 떨어뜨리는 셀 총량. 0이면 드랍하지 않는다 (10 = 개당 2 × 5개)")]
    [Range(0, 100)] public int cellDropTotal = 10;

    [Tooltip("총량을 몇 덩어리로 나눠 뿌릴지. 덩어리 하나당 셀 = 총량 ÷ 개수 (나머지는 앞쪽 덩어리에 1씩 붙는다)")]
    [Range(1, 10)] public int cellDropCount = 5;

    [Tooltip("떨어뜨릴 셀 프리팹. 비우면 임시 셀(노란 동그라미)을 런타임에 만든다")]
    public GameObject cellChunkPrefab;

    [Tooltip("떨어진 셀이 이 시간 동안은 획득되지 않는다. 0이면 섭취한 자리에서 즉시 흡수돼 셀이 보이지 않는다")]
    public float cellPickupDelay = 0.45f;

    [Tooltip("셀이 튀어오르는 속도")]
    public float cellPopUpSpeed = 4f;

    [Tooltip("셀이 좌우로 흩어지는 속도")]
    public float cellPopSideSpeed = 2.5f;

    [Tooltip("섭취하면 셀이 바닥에 흩어지지 않고 잠깐 튀어나왔다가 PC에게 빨려 들어가 자동으로 획득된다. " +
             "끄면 예전처럼 바닥에 떨어져 직접 주워야 한다 (안 먹고 방치해 시체가 사라질 때는 항상 바닥에 떨어진다)")]
    public bool absorbCellsOnConsume = true;
    [Tooltip("튀어나온 셀이 PC 쪽으로 날아가기 시작할 때까지의 시간")]
    [Min(0f)] public float cellAbsorbDelay = 0.2f;

    // 기획서 A12~A13 Fix '몬스터 웨이브': 소환 직후엔 공격만 막던 것을 → 이동·추적·공격·피격 판정까지 전부 끄고 '생성 연출'만 하게
    [Header("소환 직후 = 생성 연출 (둥지·웨이브에서 소환된 개체)")]
    [Tooltip("생성 연출 시간(초). 이 시간 동안은 이동·추적·공격을 하지 않고 맞지도 않는다(대시도 통과). " +
             "둥지(MonsterNest)·몬스터 웨이브가 소환할 때 자기 값으로 덮어쓴다")]
    [Min(0f)] public float actionStartDelay = 0f;
    [Tooltip("생성 연출을 시작할 때 걸 애니메이터 트리거. 컨트롤러에 이 이름의 트리거가 있을 때만 건다")]
    public string spawnTrigger = "Spawn";
    [Tooltip("생성 연출을 시작할 때 재생할 소리 (선택)")]
    public AudioClip spawnSound;

    // 기획서 A12~A13 Fix '몬스터 공통 AI 수정' 1. — 일반 비행균에만 있던 거리 유지를 전 몬스터 공통으로.
    //   지상형은 좌우로만, 비행형은 2D로 자유롭게 움직인다. 기본값은 끔(비행균만 켜져 있음).
    [Header("PC와 거리 유지 (공통)")]
    [Tooltip("켜면 PC에게 끝까지 붙지 않고 아래 거리를 유지하려 한다. " +
             "★ 공격 사거리(Attack Range 등)보다 멀게 두면 공격을 못 하니 같거나 작게 둘 것")]
    public bool keepDistance = false;
    [Tooltip("n: PC와 이 거리(타일)까지만 다가온다. 이보다 가까워지면 바깥으로 물러난다 (지상형은 가로 거리)")]
    [Min(0.5f)] public float keepDistanceRange = 3f;
    [Tooltip("(실험) 켜면 n~a 사이에 있을 때 PC 쪽으로 오지 않고 그 띠 안을 돌아다닌다. 끄면 n 거리에서 멈춰 있는다")]
    public bool wanderInBand = true;
    [Tooltip("a: 배회하는 띠의 바깥 경계(타일). 이보다 멀면 다가온다")]
    [Min(0.5f)] public float wanderOuterRange = 6f;
    [Tooltip("배회 중 새 목적지를 고르는 간격(초)")]
    [Min(0.1f)] public float wanderRetargetInterval = 1.2f;
    [Tooltip("배회할 때 속도. 0이면 Move Speed")]
    [Min(0f)] public float wanderSpeed = 0f;

    // 2. 지형 회피 — 가려는 방향이 막혀 있으면 계속 밀착하지 않고 다른 방향을 찾는다
    [Header("지형 회피")]
    [Tooltip("켜면 이동 방향의 벽·바닥·천장을 미리 보고 피한다. " +
             "비행형: 위쪽 → 아래쪽 → 벽을 따라 미끄러지기 순으로 비어 있는 방향을 찾고, 다 막혀 있으면 예전처럼 벽에 붙는다. " +
             "지상형: 앞이 벽이면 순찰은 되돌아가고 추적·후퇴는 그 자리에 선다 (바닥·완만한 경사는 벽으로 치지 않는다)")]
    public bool avoidTerrain = true;
    [Tooltip("몸 바깥에서 이 거리(타일) 안에 장애물이 있으면 막힌 것으로 본다")]
    [Min(0.05f)] public float wallDetectDistance = 0.6f;

    // 3. 몬스터 간 거리 — 추적 중 서로 완전히 겹치지 않게 동선을 살짝 벌린다 (공격·패턴·넉백 중엔 적용 안 함)
    [Header("몬스터 간 거리 유지")]
    public bool separateFromMonsters = true;
    [Tooltip("다른 몬스터와 이 거리(타일)보다 가까우면 서로 벌어지려 한다 (몸 중심 기준)")]
    [Min(0.1f)] public float separationDistance = 1.2f;
    [Tooltip("벌어지는 힘 (이동 속도 대비 배율). 0.5면 완전히 겹쳤을 때 이동 속도의 절반만큼 옆으로 비킨다")]
    [Range(0f, 2f)] public float separationStrength = 0.5f;

    // 4. PC 벽 압박 시 후퇴 — PC를 벽까지 몰아붙였으면 새 근접 공격을 잠시 멈추고 거리를 벌린다
    [Header("PC 벽 압박 시 후퇴")]
    [Tooltip("켜면 PC가 등 뒤에 벽을 두고 가까이 몰려 있을 때 공격을 잠시 멈추고 뒤로 물러난다. " +
             "지상형은 PC를 바라본 채 뒷걸음, 비행형은 반대 방향으로 날아가고, 거미균은 뒤로 점프한다")]
    public bool retreatWhenPinned = false;
    [Tooltip("PC가 이 거리(타일) 안에 있을 때만 판단한다")]
    [Min(0.1f)] public float pinCheckRange = 2.5f;
    [Tooltip("PC 몸 바깥에서 등 뒤로 이 거리(타일) 안에 벽이 있으면 '몰렸다'고 본다")]
    [Min(0.05f)] public float pinWallDistance = 1f;
    [Tooltip("PC와 이 거리(타일)가 되면 후퇴를 끝낸다")]
    [Min(0.5f)] public float retreatDistance = 4f;
    [Tooltip("후퇴 속도. 0이면 Move Speed")]
    [Min(0f)] public float retreatSpeed = 0f;
    [Tooltip("후퇴를 최대 이 시간(초)까지만 한다 (뒤가 막혀 거리를 못 벌려도 여기서 끝)")]
    [Min(0.1f)] public float retreatMaxTime = 1.5f;
    [Tooltip("후퇴를 끝낸 뒤 이 시간(초) 동안은 다시 후퇴하지 않는다 (다가가기·물러나기 반복 방지)")]
    [Min(0f)] public float retreatCooldown = 3f;

    [Header("사망 기록 (씬 이동 시 리젠 방지)")]
    [Tooltip("한 번 죽으면 씬을 나갔다 다시 들어와도 되살아나지 않는다. " +
             "죽어서 부활할 때 되살릴지는 WorldStateSettings의 Monsters 정책이 정한다(기본: 되살림)")]
    public bool persistDeath = true;
    [Tooltip("사망 기록용 식별자. 비우면 계층 경로로 자동 생성된다 (오브젝트를 옮기면 바뀌므로 확정되면 적어둘 것)")]
    public string persistentId = "";
    [HideInInspector] public bool spawnedAtRuntime; // 둥지에서 소환된 개체 — 배치된 몬스터가 아니라 기록하지 않는다

    protected float currentHp;
    protected float actionStartTimer;
    string deathId;
    protected float attackCooldownTimer;
    protected bool isAttacking;
    protected Rigidbody2D rb;
    protected SpriteRenderer spr;
    protected Animator animator;
    protected Collider2D bodyCollider;
    protected Transform target;
    protected bool hasDetectedPlayer;

    protected Vector2 patrolOrigin;
    protected int patrolDir = 1;
    protected float patrolPauseTimer;
    protected float currentPatrolLegDistance;
    protected float actionPauseTimer; // 공격 후 잠깐 멈추는 타이머
    protected float knockbackTimer;   // 넉백으로 밀려나는 동안 AI 이동을 멈추는 타이머
    protected bool returningHome;      // 추격 제한을 넘어 원점으로 복귀 중
    protected int lastChaseDir;        // 추적 중 마지막 이동 방향 (급전환 감지용)
    protected float turnPauseTimer;    // 이동 방향 급전환 시 잠깐 멈추는 타이머
    protected float noticeTimer;       // PC를 처음 발견하고 멈춰 있는 시간
    private bool wasAware;             // 직전 프레임에 PC를 보고 있었는가 (발견 순간 잡기용)
    private float lostSightTimer;      // PC를 놓친 뒤 흐른 시간 (chaseMemoryTime 동안은 계속 쫓는다)
    private AudioSource noticeAudio;
    protected int facingDir = 1;      // 바라보는 방향(+1 오른쪽 / -1 왼쪽). 히트박스 방향/앞쪽 판정에 사용
    private float hitboxBaseOffsetX;   // 히트박스 자식의 원래 로컬 x 오프셋 크기 (방향 따라 부호만 바꿔줌)
    private Color baseColor;
    private float hitFlashTimer;
    private float consumableTimer;
    private bool hitPlayerThisAttack;
    protected HitboxVisualizer hitboxView;

    // 몬스터 간 거리 유지용 — 물리 쿼리 대신 살아 있는 몬스터 목록을 직접 돈다
    static readonly System.Collections.Generic.List<MonsterBase> activeMonsters = new System.Collections.Generic.List<MonsterBase>();

    // 사후에 몬스터를 생성했을 때(부유산포균 자폭 등) 알린다 — 몬스터 웨이브가 자식까지 다 잡아야 끝나게
    public event System.Action<MonsterBase> ChildSpawned;

    // 후퇴 상태
    protected bool isRetreating;
    protected float retreatTimer;
    protected float retreatCooldownTimer;

    // 비행형 지형 회피: 한 번 고른 우회 방향을 잠깐 유지 (매 프레임 바꾸면 떨림)
    Vector2 detourDir;
    float detourTimer;

    // 지상형 배회 목적지 (PC 기준 x 오프셋)
    bool hasGroundWander;
    float groundWanderOffsetX;
    float groundWanderTimer;

    // 비행형 배회 목적지 (PC 기준 오프셋)
    protected bool hasWanderPoint;
    Vector2 wanderOffset;
    float wanderTimer;

    // 생성 연출 중 — 이동·추적·공격·피격 전부 꺼짐
    public bool IsSpawning => actionStartTimer > 0f;

    // 공격 준비 동작 중 '여기를 공격한다'는 예고 표시 on/off
    protected void ShowTelegraph(bool on)
    {
        if (hitboxView != null) hitboxView.SetTelegraph(on);
    }

    // 내부 "죽었는가" 판정 (AI 정지, 공격 중단 등에 사용)
    protected bool IsDead => currentHp <= 0f;

    // 바깥(대시 판정 등)에서 쓰는 사망 여부 — 섭취할 수 없는 시체(사망 연출 중인 준보스 등)도 포함
    public bool HasDied => IsDead;

    // 죽으면 노랗게 칠해 '먹을 수 있음'을 보여준다. 섭취하지 않는 타입(사망 연출 후 사라지는 준보스)은 false
    protected virtual bool TintYellowWhenDead => true;

    // 플레이어가 섭취 가능한지 묻는 공개 게이트 — 자폭형 등은 override로 항상 false 가능
    public virtual bool IsConsumable => IsDead;

    // Animator에 실제 컨트롤러가 연결돼 있는지 — false면 애니메이션 이벤트 대신 타이머로 임시 대체
    protected bool HasAnimatorController => animator != null && animator.runtimeAnimatorController != null;

    // 탐지 이후 이탈 전까지는 확장된 범위를 계속 사용 (기획서 몬스터 공통 사항)
    protected float EffectiveDetectionRange => hasDetectedPlayer ? detectionRange * detectionExpandMultiplier : detectionRange;

    // 추적할 때 쓸 속도 (Separate Chase Speed가 꺼져 있으면 Move Speed)
    protected float ChaseMoveSpeed => separateChaseSpeed ? chaseSpeed : moveSpeed;

    // PC를 발견하고 인지하는 중 — 이동·공격을 하지 않는다
    protected bool IsNoticing => noticeTimer > 0f;

    // 추적 방향이 바뀌었으면 Turn Pause를 건다. 지금 멈춰 있어야 하면 true.
    // dir: 이번 프레임 추적 방향 (+1/-1, 0이면 판단 안 함)
    protected bool UpdateTurnPause(int dir)
    {
        if (dir != 0 && lastChaseDir != 0 && dir != lastChaseDir)
            turnPauseTimer = turnPauseDuration;
        if (dir != 0) lastChaseDir = dir;
        return turnPauseTimer > 0f;
    }

    protected virtual void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        spr = GetComponent<SpriteRenderer>();
        animator = GetComponent<Animator>();
        bodyCollider = GetComponent<Collider2D>();
        currentHp = maxHp;
        actionStartTimer = actionStartDelay;
        patrolOrigin = transform.position;
        currentPatrolLegDistance = patrolDistance;

        if (attackHitbox != null)
        {
            attackHitbox.enabled = false;
            hitboxBaseOffsetX = Mathf.Abs(attackHitbox.transform.localPosition.x); // 방향 뒤집기용 기준 오프셋 저장

            // 이펙트 에셋이 없으므로 히트박스를 눈에 보이게 해준다 (인스펙터 작업 불필요)
            hitboxView = attackHitbox.GetComponent<HitboxVisualizer>();
            if (showHitbox && hitboxView == null)
                hitboxView = attackHitbox.gameObject.AddComponent<HitboxVisualizer>();
        }

        // 기획서 (8): 섭취 사정거리 원 + 섭취 전용 콜라이더 + 커서 링 (인스펙터 작업 불필요).
        // ★ 반드시 bodyCollider를 잡은 뒤에 붙일 것 — ConsumeIndicator가 콜라이더를 하나 더 만든다.
        //   (자식에 만들긴 하지만, 순서를 지켜야 나중에 방식이 바뀌어도 안전하다)
        if (showConsumeIndicator && GetComponent<ConsumeIndicator>() == null)
            gameObject.AddComponent<ConsumeIndicator>();

        if (spr != null) baseColor = spr.color; // 인스펙터에서 구분용으로 지정한 색 보존
        if (actionStartTimer > 0f) PlaySpawnPresentation();
    }

    protected virtual void OnEnable() { if (!activeMonsters.Contains(this)) activeMonsters.Add(this); }
    protected virtual void OnDisable() { activeMonsters.Remove(this); }

    // 애니메이터에 그 이름의 트리거가 있을 때만 건다 (없는 파라미터에 걸면 경고가 쏟아진다)
    protected void SetTriggerIfExists(string trigger)
    {
        if (!HasAnimatorController || string.IsNullOrEmpty(trigger)) return;
        foreach (var p in animator.parameters)
            if (p.name == trigger && p.type == AnimatorControllerParameterType.Trigger)
            {
                animator.SetTrigger(trigger);
                return;
            }
    }

    // 생성 연출 시작 — 모션 트리거 + 소리
    void PlaySpawnPresentation()
    {
        SetTriggerIfExists(spawnTrigger);
        if (spawnSound != null)
        {
            var src = GetComponent<AudioSource>();
            if (src == null) { src = gameObject.AddComponent<AudioSource>(); src.playOnAwake = false; }
            src.PlayOneShot(spawnSound);
        }
    }

    // 씬을 다시 들어왔을 때, 이미 죽인 몬스터는 되살아나지 않는다 (Fix 문서 '씬 이동시 몬스터 리젠이 안 되도록 수정')
    protected virtual void Start()
    {
        if (!persistDeath || spawnedAtRuntime) return;

        deathId = WorldState.MakeId(this, persistentId);
        if (WorldState.Has(WorldCategory.Monster, deathId))
            Destroy(gameObject);
    }

    protected virtual void Update()
    {
        // ★ 색은 여기서 매 프레임 덮어쓰므로 피격 반짝임도 반드시 이 안에서 처리해야 한다.
        //   밖에서 spr.color를 직접 바꾸면 다음 프레임에 그대로 지워진다.
        if (hitFlashTimer > 0f) hitFlashTimer -= Time.deltaTime;

        if (spr != null)
            spr.color = IsDead && TintYellowWhenDead ? Color.yellow : (hitFlashTimer > 0f && !hitFlashWhite ? hitFlashColor : baseColor);

        if (IsDead)
        {
            // 섭취 불가능한 타입(자폭형 등)은 자체 사망 처리(타이머/이펙트)를 쓰므로 여기선 건드리지 않음
            if (IsConsumable)
            {
                consumableTimer += Time.deltaTime;
                if (consumableTimer >= consumableLifetime)
                    OnConsumableTimeout();
            }
            return;
        }

        // 생성 연출 중: 감지·접촉 피해·공격 전부 하지 않는다 (순수 연출)
        if (actionStartTimer > 0f)
        {
            actionStartTimer -= Time.deltaTime;
            return;
        }

        CheckContactDamage();
        PollAttackHitbox();
        UpdateDetection();
        UpdateNotice();

        if (attackCooldownTimer > 0f)
            attackCooldownTimer -= Time.deltaTime;
        if (actionPauseTimer > 0f)
            actionPauseTimer -= Time.deltaTime;
        if (knockbackTimer > 0f)
            knockbackTimer -= Time.deltaTime;
        if (turnPauseTimer > 0f)
            turnPauseTimer -= Time.deltaTime;
        if (detourTimer > 0f)
            detourTimer -= Time.deltaTime;

        UpdateRetreat();

        // 넉백/공격후 딜레이/인지/후퇴 중이거나 원점 복귀 중엔 새 공격을 걸지 않는다
        if (knockbackTimer <= 0f && actionPauseTimer <= 0f && !IsNoticing && !returningHome && !isRetreating)
            UpdateBehavior();
    }

    // ── PC 벽 압박 시 후퇴 ───────────────────────────────────────

    // 이 몬스터가 후퇴를 쓸 수 있는가 (벽에 붙어 기어 다니는 소형 거미균 등은 false)
    protected virtual bool CanRetreat => true;

    void UpdateRetreat()
    {
        if (retreatCooldownTimer > 0f) retreatCooldownTimer -= Time.deltaTime;

        if (isRetreating)
        {
            retreatTimer -= Time.deltaTime;
            if (retreatTimer <= 0f || target == null ||
                Vector2.Distance(transform.position, target.position) >= retreatDistance)
                EndRetreat();
            return;
        }

        if (!retreatWhenPinned || !CanRetreat || isAttacking || retreatCooldownTimer > 0f) return;
        if (knockbackTimer > 0f || IsNoticing || returningHome) return;
        if (IsPlayerPinned()) StartRetreat();
    }

    // 후퇴 시작. 기본은 이동으로 물러난다(UpdateMovement가 처리). 거미균은 override해서 뒤로 점프한다
    protected virtual void StartRetreat()
    {
        isRetreating = true;
        retreatTimer = retreatMaxTime;
    }

    protected void EndRetreat()
    {
        if (!isRetreating) return;
        isRetreating = false;
        retreatCooldownTimer = retreatCooldown;
    }

    // PC가 가까이 있고, PC 등 뒤(몬스터 반대쪽)에 벽이 붙어 있는가
    protected bool IsPlayerPinned()
    {
        if (target == null) return false;
        Vector2 me = transform.position;
        Vector2 pc = target.position;
        float dx = pc.x - me.x;
        if (Mathf.Abs(dx) < 0.05f || Mathf.Abs(dx) > pinCheckRange) return false;
        if (Mathf.Abs(pc.y - me.y) > Mathf.Max(1.5f, pinCheckRange * 0.6f)) return false; // 위아래로 크게 떨어져 있으면 '몰린' 게 아니다

        Collider2D pcCol = target.GetComponent<Collider2D>();
        Vector2 pcCenter = pcCol != null ? (Vector2)pcCol.bounds.center : pc;
        float pcHalf = pcCol != null ? pcCol.bounds.extents.x : 0.4f;
        Vector2 back = new Vector2(Mathf.Sign(dx), 0f);
        return CastSurface(pcCenter, back, pcHalf + pinWallDistance, out RaycastHit2D hit) && Mathf.Abs(hit.normal.x) > 0.7f;
    }

    // 지상형 후퇴: PC를 바라본 채 뒷걸음. 뒤가 벽·낭떠러지면 무리하지 않고 끝낸다
    protected void RetreatGround()
    {
        if (target == null) { EndRetreat(); return; }
        float dx = target.position.x - transform.position.x;
        float dir = dx >= 0f ? -1f : 1f;
        FaceDirection(dx); // 뒤로 걷는다 — PC를 계속 본다

        if (!HasGroundAhead(dir) || IsWallAhead(dir))
        {
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            EndRetreat();
            return;
        }
        float speed = retreatSpeed > 0f ? retreatSpeed : moveSpeed;
        rb.linearVelocity = new Vector2(dir * speed, rb.linearVelocity.y);
    }

    // 비행형 후퇴: PC 반대 방향으로 날아간다 (지형 회피 적용)
    protected void RetreatFlying()
    {
        if (target == null) { EndRetreat(); return; }
        Vector2 away = (Vector2)transform.position - (Vector2)target.position;
        if (away.sqrMagnitude < 0.0001f) away = Vector2.up;
        float speed = retreatSpeed > 0f ? retreatSpeed : moveSpeed;
        rb.linearVelocity = Steer(away.normalized * speed, false);
        FaceDirection(target.position.x - transform.position.x);
    }

    // ── 지형 회피 ────────────────────────────────────────────────

    // 몸 중심에서 dir로 몸 크기만 한 원을 쏴서 지형(트리거·몬스터 제외)이 dist 안에 있는가.
    // blockByPlayer: PC도 장애물로 칠지 (우회 방향을 고를 때만 켠다 — 다가가는 방향 판정에 쓰면 PC에게 못 붙는다)
    protected bool CastBody(Vector2 dir, float dist, bool blockByPlayer, out RaycastHit2D result)
    {
        result = default;
        if (dir.sqrMagnitude < 0.0001f) return false;
        Vector2 origin = bodyCollider != null ? (Vector2)bodyCollider.bounds.center : (Vector2)transform.position;
        float radius = bodyCollider != null ? Mathf.Min(bodyCollider.bounds.extents.x, bodyCollider.bounds.extents.y) * 0.9f : 0.3f;

        float best = float.MaxValue;
        bool found = false;
        foreach (var h in Physics2D.CircleCastAll(origin, radius, dir.normalized, dist))
        {
            Collider2D c = h.collider;
            if (c == null || c.isTrigger) continue;
            if (c.transform == transform || c.transform.IsChildOf(transform)) continue;
            if (c.GetComponentInParent<MonsterBase>() != null) continue;
            if (!blockByPlayer && c.GetComponentInParent<PlayerController>() != null) continue;
            if (h.fraction <= 0f) continue; // 시작부터 겹친 것(이미 닿아 있는 면)은 앞을 막는 게 아니다
            if (h.distance < best) { best = h.distance; result = h; found = true; }
        }
        return found;
    }

    // 지상형: 진행 방향 바로 앞이 벽인가. 발밑보다 조금 위에서 가로로 쏴서 바닥·완만한 경사는 벽으로 치지 않는다
    protected bool IsWallAhead(float dirX)
    {
        if (!avoidTerrain || bodyCollider == null || Mathf.Abs(dirX) < 0.01f) return false;
        Bounds b = bodyCollider.bounds;
        float lift = Mathf.Min(b.extents.y, 0.25f); // 발목 높이 — 턱이 아주 낮으면 넘어가게 둔다
        Vector2 origin = new Vector2(b.center.x, b.min.y + lift + 0.05f);
        float dist = b.extents.x + wallDetectDistance;
        return CastSurface(origin, new Vector2(Mathf.Sign(dirX), 0f), dist, out RaycastHit2D hit) && Mathf.Abs(hit.normal.x) > 0.7f;
    }

    // 비행형: 가려는 속도가 지형에 막히면 위 → 아래 → 벽 따라 미끄러지기 순으로 비어 있는 방향을 고른다.
    // 다 막혔으면 원래 속도 그대로(= 예전처럼 벽에 밀착). 지상형(중력 있음)엔 쓰지 않는다
    protected Vector2 Steer(Vector2 desired, bool approachingPlayer)
    {
        if (!avoidTerrain || desired.sqrMagnitude < 0.0001f) return desired;
        float speed = desired.magnitude;
        Vector2 dir = desired / speed;
        float look = wallDetectDistance + speed * Time.fixedDeltaTime;

        if (!CastBody(dir, look, false, out RaycastHit2D block))
        {
            detourTimer = 0f;
            return desired;
        }

        // 직전에 고른 우회 방향이 아직 비어 있으면 그대로 간다
        if (detourTimer > 0f && !CastBody(detourDir, look, true, out _))
            return detourDir * speed;

        Vector2 n = block.normal;
        Vector2 slide = dir - Vector2.Dot(dir, n) * n; // 벽면을 따라가는 성분
        Vector2[] candidates =
        {
            Vector2.up,
            (dir + Vector2.up).normalized,
            Vector2.down,
            (dir + Vector2.down).normalized,
            slide.sqrMagnitude > 0.01f ? slide.normalized : Vector2.zero,
        };
        foreach (var c in candidates)
        {
            if (c.sqrMagnitude < 0.01f) continue;
            if (Vector2.Dot(c, n) < -0.1f) continue; // 벽 속으로 파고드는 방향은 제외
            if (CastBody(c, look, true, out _)) continue;
            detourDir = c;
            detourTimer = 0.3f;
            return c * speed;
        }
        return desired; // 갈 곳이 없다 — 기존처럼 벽면으로 몰림
    }

    // ── 몬스터 간 거리 ───────────────────────────────────────────

    // 근처 몬스터에게서 멀어지는 방향 × 세기 (이동 속도에 곱해 더한다)
    protected Vector2 SeparationPush()
    {
        if (!separateFromMonsters || separationStrength <= 0f) return Vector2.zero;
        Vector2 me = bodyCollider != null ? (Vector2)bodyCollider.bounds.center : (Vector2)transform.position;
        Vector2 push = Vector2.zero;
        foreach (var m in activeMonsters)
        {
            if (m == null || m == this || m.IsDead) continue;
            Vector2 other = m.bodyCollider != null ? (Vector2)m.bodyCollider.bounds.center : (Vector2)m.transform.position;
            Vector2 d = me - other;
            float dist = d.magnitude;
            if (dist >= separationDistance) continue;
            // 완전히 같은 자리면 인스턴스 id로 좌우를 갈라 둘이 같은 쪽으로 밀리지 않게
            Vector2 away = dist > 0.01f ? d / dist : new Vector2(GetInstanceID() > m.GetInstanceID() ? 1f : -1f, 0f);
            push += away * (1f - dist / separationDistance);
        }
        return push * separationStrength;
    }

    // ── PC와 거리 유지 ───────────────────────────────────────────

    // 거리 유지 범위 안이면 true + 그 속도. 범위 밖이면 false (= 평소처럼 다가간다)
    // 비행형(2D)
    protected bool KeepDistance2D(float approachSpeed, out Vector2 velocity)
    {
        velocity = Vector2.zero;
        if (!keepDistance || target == null) { hasWanderPoint = false; return false; }

        Vector2 toTarget = target.position - transform.position;
        float dist = toTarget.magnitude;
        float outer = Mathf.Max(keepDistanceRange, wanderInBand ? wanderOuterRange : keepDistanceRange);
        if (dist >= outer) { hasWanderPoint = false; return false; }

        if (dist < keepDistanceRange)
        {
            hasWanderPoint = false;
            Vector2 away = dist > 0.01f ? -toTarget / dist : Vector2.up;
            velocity = away * approachSpeed;
            return true;
        }

        if (!wanderInBand) return true; // n 거리에서 멈춰 있는다

        wanderTimer -= Time.fixedDeltaTime;
        Vector2 targetPos = target.position;
        Vector2 dest = targetPos + wanderOffset;
        if (!hasWanderPoint || wanderTimer <= 0f || Vector2.Distance(transform.position, dest) < 0.3f)
        {
            // 띠 안의 무작위 지점. 지금 있는 쪽 반원에서 고른다 — PC를 가로질러 반대편으로 넘어가면 부딪힌다
            Vector2 side = -toTarget.normalized;
            Vector2 d = (Vector2)(Quaternion.Euler(0f, 0f, Random.Range(-75f, 75f)) * side);
            wanderOffset = d * Random.Range(keepDistanceRange, outer);
            wanderTimer = wanderRetargetInterval;
            hasWanderPoint = true;
            dest = targetPos + wanderOffset;
        }

        Vector2 move = dest - (Vector2)transform.position;
        float speed = wanderSpeed > 0f ? wanderSpeed : moveSpeed;
        velocity = move.magnitude > 0.05f ? move.normalized * speed : Vector2.zero;
        return true;
    }

    // 지상형(좌우). 반환값 = 이번 프레임 x 속도
    protected bool KeepDistanceGround(float approachSpeed, out float velocityX)
    {
        velocityX = 0f;
        if (!keepDistance || target == null) { hasGroundWander = false; return false; }

        float dx = target.position.x - transform.position.x;
        float adx = Mathf.Abs(dx);
        float outer = Mathf.Max(keepDistanceRange, wanderInBand ? wanderOuterRange : keepDistanceRange);
        if (adx >= outer) { hasGroundWander = false; return false; }

        FaceDirection(dx); // 거리를 두는 동안에도 PC를 본다

        float dir;
        float speed;
        if (adx < keepDistanceRange)
        {
            hasGroundWander = false;
            dir = dx >= 0f ? -1f : 1f;
            speed = approachSpeed;
        }
        else if (!wanderInBand)
        {
            return true;
        }
        else
        {
            groundWanderTimer -= Time.fixedDeltaTime;
            float destX = target.position.x + groundWanderOffsetX;
            if (!hasGroundWander || groundWanderTimer <= 0f || Mathf.Abs(destX - transform.position.x) < 0.2f)
            {
                float side = dx >= 0f ? -1f : 1f; // 지금 있는 쪽
                groundWanderOffsetX = side * Random.Range(keepDistanceRange, outer);
                groundWanderTimer = wanderRetargetInterval;
                hasGroundWander = true;
                destX = target.position.x + groundWanderOffsetX;
            }
            float mx = destX - transform.position.x;
            if (Mathf.Abs(mx) < 0.05f) return true;
            dir = Mathf.Sign(mx);
            speed = wanderSpeed > 0f ? wanderSpeed : moveSpeed;
        }

        if (!HasGroundAhead(dir) || IsWallAhead(dir)) return true; // 막혀 있으면 그 자리에 선다
        velocityX = dir * speed;
        return true;
    }

    // 순찰 중이던 몬스터가 PC를 처음 본 순간 noticeDuration만큼 멈춘다 (모션·소리 자리)
    void UpdateNotice()
    {
        if (noticeTimer > 0f) noticeTimer -= Time.deltaTime;

        bool aware = target != null;
        if (aware && !wasAware && noticeDuration > 0f && !isAttacking && !returningHome)
        {
            noticeTimer = noticeDuration;
            FaceDirection(target.position.x - transform.position.x);
            if (HasAnimatorController && !string.IsNullOrEmpty(noticeTrigger))
                foreach (var p in animator.parameters)
                    if (p.name == noticeTrigger && p.type == AnimatorControllerParameterType.Trigger)
                    {
                        animator.SetTrigger(noticeTrigger);
                        break;
                    }
            if (noticeSound != null)
            {
                if (noticeAudio == null)
                {
                    noticeAudio = gameObject.AddComponent<AudioSource>();
                    noticeAudio.playOnAwake = false;
                }
                noticeAudio.PlayOneShot(noticeSound);
            }
        }
        if (!aware) noticeTimer = 0f;
        wasAware = aware;
    }

    protected virtual void FixedUpdate()
    {
        if (IsDead) return;
        if (IsSpawning)
        {
            // 생성 연출 중엔 제자리 (중력이 있는 지상형은 떨어지는 것만 둔다)
            if (rb != null) rb.linearVelocity = rb.gravityScale == 0f ? Vector2.zero : new Vector2(0f, rb.linearVelocity.y);
            return;
        }
        UpdateMovement();
    }

    // 몸통 접촉 데미지 — 물리 충돌은 꺼져있으므로(PlayerManager에서 레이어 무시) 수동 겹침 체크로 대체.
    // QA (5): 겹쳐 있는 동안 매 프레임 판정한다. TakeDamage가 무적 중엔 무시하므로 무적시간이
    // 재피격 간격을 알아서 rate-limit 해준다 → "겹쳐진 상태에서도 피격 및 넉백 유지(무적시간 제외)".
    protected virtual void CheckContactDamage()
    {
        if (bodyCollider == null) return;
        Collider2D hit = Physics2D.OverlapBox(bodyCollider.bounds.center, bodyCollider.bounds.size, 0f, playerMask);
        if (hit == null) return;

        PlayerController pc = hit.GetComponent<PlayerController>();
        if (pc == null) return;

        // 몸통에 겹쳐서 주는 피해 — 대시로 들이받는 동안은 이것만 면역된다
        pc.TakeDamage(attackDamage, KnockbackVector(pc.transform.position), stunDuration, DamageSource.Contact);
    }

    // 플레이어에게 줄 넉백 속도. 좌우 방향은 몬스터→플레이어 기준으로 잡고,
    // 거기에 knockbackUpRatio만큼 위쪽 성분을 섞어 포물선으로 띄운다.
    // (전엔 두 위치를 그대로 normalize해서 서로 비슷한 높이일 때 사실상 x축으로만 밀렸다)
    protected Vector2 KnockbackVector(Vector3 playerPos)
    {
        float dx = playerPos.x - transform.position.x;
        float dy = playerPos.y - transform.position.y;

        Vector2 dir = new Vector2(Mathf.Abs(dx) < 0.001f ? 0f : Mathf.Sign(dx), 0f);

        // 위로 띄우는 성분. AlwaysUp이면 아래에 있는 플레이어도 위로, 아니면 실제 상하 관계를 따른다
        float up = knockbackAlwaysUp ? 1f : (Mathf.Abs(dy) < 0.001f ? 1f : Mathf.Sign(dy));
        dir += Vector2.up * (up * knockbackUpRatio);

        if (dir.sqrMagnitude < 0.001f) dir = Vector2.up;
        return dir.normalized * knockbackForce;
    }

    // 지형 표면 감지 — 맵이 wall/ground 레이어로 나뉘어 있지 않아 레이어 대신 필터링으로 판정한다.
    // (몬스터/플레이어/트리거는 지형이 아니므로 제외, 가장 가까운 것을 반환)
    protected bool CastSurface(Vector2 origin, Vector2 dir, float dist, out RaycastHit2D result)
    {
        result = default;
        if (dir.sqrMagnitude < 0.0001f) return false;

        RaycastHit2D[] hits = Physics2D.RaycastAll(origin, dir.normalized, dist);
        float best = float.MaxValue;
        bool found = false;

        foreach (var h in hits)
        {
            Collider2D c = h.collider;
            if (c == null || c.isTrigger) continue;
            if (c.transform == transform || c.transform.IsChildOf(transform)) continue;
            if (c.GetComponent<MonsterBase>() != null) continue;
            if (c.GetComponent<PlayerController>() != null) continue;

            if (h.distance < best)
            {
                best = h.distance;
                result = h;
                found = true;
            }
        }
        return found;
    }

    // 진행 방향 앞쪽에 디딜 바닥이 있는지 (없으면 낭떠러지 → 떨어지지 않도록 방향 전환/정지)
    protected bool HasGroundAhead(float dirX)
    {
        if (!avoidLedges) return true;
        if (bodyCollider == null || Mathf.Abs(dirX) < 0.01f) return true;

        Bounds b = bodyCollider.bounds;
        Vector2 origin = new Vector2(
            dirX > 0 ? b.max.x + ledgeCheckAhead : b.min.x - ledgeCheckAhead,
            b.min.y + 0.05f);

        return CastSurface(origin, Vector2.down, ledgeCheckDepth, out _);
    }

    // 섭취 가능 상태로 방치되어 시간 초과된 경우 — 시체가 스스로 정리된다.
    // 안 먹었어도 셀은 나온다 (먹어야만 주면 놓친 몬스터의 보상이 통째로 증발한다).
    protected virtual void OnConsumableTimeout()
    {
        DropCells();
        Destroy(gameObject);
    }

    // IConsumable — 몬스터를 섭취했을 때(기존 섭취 회복 수치 그대로 재현)
    public virtual void OnConsumed(PlayerController consumer)
    {
        consumer.RestoreFromConsume(100f, 100f);

        // ★ 셀은 죽자마자가 아니라 '섭취하고 나서' 나온다.
        // 기타 메모 '몬스터 먹으면 셀 안 떨구고 자동으로 먹어지는 효과로': 바닥에 흩어지는 대신 섭취한 PC에게 빨려 들어간다.
        DropCells(absorbCellsOnConsume && consumer != null ? consumer.transform : null);
    }

    protected virtual void UpdateDetection()
    {
        Collider2D hit = Physics2D.OverlapCircle(transform.position, EffectiveDetectionRange, playerMask);

        // 시야 차단도 레이어로 판정하지 않는다 — 맵 지형이 Default에 있어서 wall 레이어로는 거의 아무것도 못 막음.
        // CastSurface가 트리거/몬스터/플레이어를 걸러주므로 '사이를 막고 있는 지형'만 남는다.
        if (hit != null && blockSightByTerrain)
        {
            Vector2 dir = (Vector2)hit.transform.position - (Vector2)transform.position;
            if (CastSurface(transform.position, dir, dir.magnitude, out _))
                hit = null;
        }

        if (hit != null)
        {
            target = hit.transform;
            hasDetectedPlayer = true;
            lostSightTimer = 0f;
        }
        else if (target != null && lostSightTimer < chaseMemoryTime)
        {
            // 놓쳤어도 chaseMemoryTime 동안은 계속 쫓는다
            lostSightTimer += Time.deltaTime;
        }
        else
        {
            target = null;
            hasDetectedPlayer = false;
            lostSightTimer = 0f;
        }
    }

    // 순찰→추적→공격 판단. 공격 트리거 조건만 다른 타입은 이 메서드만 override
    protected virtual void UpdateBehavior()
    {
        if (isAttacking) return;

        if (target != null && attackCooldownTimer <= 0f &&
            Vector2.Distance(transform.position, target.position) <= attackRange)
        {
            TryStartAttack();
        }
    }

    protected virtual void UpdateMovement()
    {
        if (MovementSuppressed()) return;

        if (isAttacking)
        {
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            return;
        }

        if (isRetreating)
        {
            RetreatGround();
            return;
        }

        // 추격 제한: 원점에서 너무 멀어지면 복귀. 원점에 다 돌아올 때까지는 다시 쫓지 않는다(경계선 진동 방지)
        if (returningHome)
        {
            ReturnToOrigin();
        }
        else if (target != null && !IsBeyondLeash())
        {
            MoveTowardsTarget();
        }
        else if (IsBeyondLeash())
        {
            returningHome = true;
            ReturnToOrigin();
        }
        else
        {
            Patrol();
        }
    }

    // 넉백/공격후 딜레이 중이면 AI 이동을 멈춘다. 넉백 중엔 속도를 건드리지 않아 그대로 밀려남.
    protected bool MovementSuppressed()
    {
        if (knockbackTimer > 0f) return true;
        if (IsNoticing && !isAttacking)
        {
            // 중력 없는 비행형은 세로 속도도 지워야 제자리에 선다
            if (rb != null) rb.linearVelocity = rb.gravityScale == 0f ? Vector2.zero : new Vector2(0f, rb.linearVelocity.y);
            return true;
        }
        if (actionPauseTimer > 0f)
        {
            if (rb != null) rb.linearVelocity = rb.gravityScale == 0f ? Vector2.zero : new Vector2(0f, rb.linearVelocity.y);
            return true;
        }
        return false;
    }

    // 대시 등에 맞았을 때 밀려남 (knockbackResistance가 0이면 안 밀림)
    // 죽어서 섭취 가능 상태가 되면 AI가 멈춰 속도를 못 지워 마찰 없이 미끄러지므로 넉백을 걸지 않는다
    public virtual void ApplyKnockback(Vector2 force)
    {
        if (rb == null || knockbackResistance <= 0f || IsDead) return;
        // 공격 모션 중엔 넉백으로 밀려나지도, (knockbackTimer로) 멈추지도 않는다 — 공격이 끊기지 않게.
        // 몬스터마다 다르게 하려면 인스펙터에서 knockbackDuringAttack 체크
        if (isAttacking && !knockbackDuringAttack) return;
        rb.linearVelocity = force * knockbackResistance;
        knockbackTimer = knockbackRecoverTime;
    }

    protected bool IsBeyondLeash()
    {
        if (maxLeashDistance <= 0f) return false;
        return Mathf.Abs(transform.position.x - patrolOrigin.x) >= maxLeashDistance;
    }

    // 순찰 원점으로 걸어서 복귀. 다 돌아오면 복귀 상태 해제
    protected virtual void ReturnToOrigin()
    {
        float dx = patrolOrigin.x - transform.position.x;
        if (Mathf.Abs(dx) <= 0.2f)
        {
            returningHome = false;
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            return;
        }

        float dir = Mathf.Sign(dx);
        FaceDirection(dir);
        if (!HasGroundAhead(dir) || IsWallAhead(dir))
        {
            // 발밑이 끊겨 있으면 더 못 감 — 그 자리에서 복귀 종료
            returningHome = false;
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            return;
        }
        rb.linearVelocity = new Vector2(dir * moveSpeed, rb.linearVelocity.y);
    }

    protected virtual void MoveTowardsTarget()
    {
        float dx = target.position.x - transform.position.x;

        // PC와 거리 유지 범위 안이면 다가가지 않는다 (물러나거나 띠 안을 배회)
        if (KeepDistanceGround(ChaseMoveSpeed, out float keepVx))
        {
            lastChaseDir = 0;
            float vx = keepVx + SeparationPush().x * ChaseMoveSpeed;
            if (Mathf.Abs(vx) > 0.01f && (!HasGroundAhead(Mathf.Sign(vx)) || IsWallAhead(Mathf.Sign(vx)))) vx = 0f;
            rb.linearVelocity = new Vector2(vx, rb.linearVelocity.y);
            return;
        }

        int dir = dx > 0.02f ? 1 : (dx < -0.02f ? -1 : 0);

        // 추적 중 PC가 반대편으로 넘어가 이동 방향이 급전환되면 잠깐 멈췄다가 따라간다 (QA: 0.5초 내외)
        bool turning = UpdateTurnPause(dir);

        FaceDirection(dx);

        if (turning)
        {
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            return;
        }

        // 쫓아가더라도 낭떠러지·벽 앞에서는 멈춘다 (벽에 계속 밀착하지 않게)
        if (!HasGroundAhead(Mathf.Sign(dx)) || IsWallAhead(Mathf.Sign(dx)))
        {
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            return;
        }

        // 다른 몬스터와 겹치지 않게 살짝 벌린다. 벌리는 쪽이 막혀 있으면 벌리지 않는다
        float chaseVx = Mathf.Sign(dx) * ChaseMoveSpeed + SeparationPush().x * ChaseMoveSpeed;
        if (Mathf.Abs(chaseVx) > 0.01f && Mathf.Sign(chaseVx) != Mathf.Sign(dx) &&
            (!HasGroundAhead(Mathf.Sign(chaseVx)) || IsWallAhead(Mathf.Sign(chaseVx))))
            chaseVx = 0f;
        rb.linearVelocity = new Vector2(chaseVx, rb.linearVelocity.y);
    }

    // 정해진 구간을 반복 이동 + 주기적으로 정지 (기획서 "기본 행동" 공통 패턴)
    // patrolDistanceVariance/patrolPauseVariance가 0보다 크면 구간마다 랜덤한 거리/정지시간을 다시 뽑음
    protected virtual void Patrol()
    {
        lastChaseDir = 0; // 추적을 멈췄으니 방향 기록 초기화 (재추적 시 잘못된 급전환 판정 방지)

        if (patrolPauseTimer > 0f)
        {
            patrolPauseTimer -= Time.fixedDeltaTime;
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            return;
        }

        float offset = transform.position.x - patrolOrigin.x;
        if (patrolDir > 0 && offset >= currentPatrolLegDistance)
        {
            patrolDir = -1;
            RerollPatrolLeg();
        }
        else if (patrolDir < 0 && offset <= -currentPatrolLegDistance)
        {
            patrolDir = 1;
            RerollPatrolLeg();
        }
        else if (!HasGroundAhead(patrolDir) || IsWallAhead(patrolDir))
        {
            // 순찰 구간이 남았어도 발밑이 끊기거나 앞이 벽이면 되돌아간다
            patrolDir = -patrolDir;
            RerollPatrolLeg();
        }

        rb.linearVelocity = new Vector2(patrolDir * moveSpeed, rb.linearVelocity.y);
        FaceDirection(patrolDir);
    }

    protected void RerollPatrolLeg()
    {
        currentPatrolLegDistance = Mathf.Max(0.1f, patrolDistance + Random.Range(-patrolDistanceVariance, patrolDistanceVariance));
        patrolPauseTimer = Mathf.Max(0f, patrolPauseDuration + Random.Range(-patrolPauseVariance, patrolPauseVariance));
    }

    protected virtual void FaceDirection(float dirX)
    {
        if (Mathf.Abs(dirX) <= 0.01f) return;

        facingDir = dirX < 0 ? -1 : 1;
        if (spr != null) spr.flipX = dirX < 0;

        // 공격 히트박스(자식)를 바라보는 방향으로 옮겨준다 — 스프라이트만 뒤집으면 히트박스는
        // 고정된 쪽에 남아 뒤통수를 때리게 되므로 로컬 x 부호를 방향에 맞춘다.
        if (attackHitbox != null && hitboxBaseOffsetX > 0.0001f)
        {
            Vector3 lp = attackHitbox.transform.localPosition;
            lp.x = facingDir * hitboxBaseOffsetX;
            attackHitbox.transform.localPosition = lp;
        }
    }

    // 근접 접촉형 공격 시작 (몸통박치기 등). 다른 패턴(돌진/원거리/점프)은 서브클래스에서 override
    protected virtual void TryStartAttack()
    {
        isAttacking = true;
        attackCooldownTimer = attackCooldown;
        ShowTelegraph(true);
        if (animator != null) animator.SetTrigger("Attack");

        if (!HasAnimatorController)
        {
            Invoke(nameof(EnableHitbox), attackWindup);
            Invoke(nameof(StopAttack), attackWindup + attackActiveTime);
        }
    }

    // 애니메이션 이벤트로 호출 — 판정 시작 프레임
    public void EnableHitbox()
    {
        if (IsDead) return; // 타이머 대기 중 사망한 경우 뒤늦게 켜지는 것 방지
        ShowTelegraph(false); // 예고 끝, 이제 실제 판정
        hitPlayerThisAttack = false;
        if (hitboxView != null) hitboxView.FlashActive();
        if (attackHitbox != null) attackHitbox.enabled = true;
    }

    // 애니메이션 이벤트로 호출 — 판정 끝 프레임
    public void DisableHitbox()
    {
        if (attackHitbox != null) attackHitbox.enabled = false;
    }

    // 애니메이션 이벤트로 호출 — 공격 모션 마지막 프레임
    public virtual void StopAttack()
    {
        CancelInvoke(nameof(EnableHitbox));
        CancelInvoke(nameof(StopAttack));
        isAttacking = false;
        ShowTelegraph(false);
        DisableHitbox();
        actionPauseTimer = postAttackPause; // 공격 직후 잠깐 멈췄다가 움직이도록
    }

    // 이 공격에서 적용할 피해량 — 패턴별로 다른 타입(거미균 베기 등)은 override
    protected virtual float HitboxDamage => attackDamage;

    // 히트박스 판정도 겹침 검사로 한다.
    // 히트박스가 monster 레이어에 있고 player↔monster 충돌이 꺼져 있어서
    // OnTriggerEnter2D는 아예 호출되지 않기 때문 (겹침 쿼리는 레이어 매트릭스를 무시함).
    protected virtual void PollAttackHitbox()
    {
        if (hitPlayerThisAttack) return;
        if (attackHitbox == null || !attackHitbox.enabled) return;

        Bounds b = attackHitbox.bounds;
        Collider2D[] hits = Physics2D.OverlapBoxAll(b.center, b.size, 0f, playerMask);
        foreach (var h in hits)
        {
            PlayerController pc = h.GetComponent<PlayerController>();
            if (pc == null) continue;

            // 앞쪽만 때리기: 바라보는 방향 반대편(뒤통수)에 있는 플레이어는 무시
            if (attackFrontOnly)
            {
                float relX = pc.transform.position.x - transform.position.x;
                if (Mathf.Abs(relX) > 0.05f && Mathf.Sign(relX) != facingDir) continue;
            }

            // 공격 히트박스 — 접촉이 아니라 공격이므로 대시 중에도 그대로 맞는다
            pc.TakeDamage(HitboxDamage, KnockbackVector(pc.transform.position), stunDuration, DamageSource.Attack);
            hitPlayerThisAttack = true; // 중복 타격은 이 플래그로 막는다.
            // 여기서 DisableHitbox()를 부르면 켜진 같은 프레임에 꺼져서 판정 표시가 안 보이므로 끄지 않는다.
            break;
        }
    }

    // hitDirection: 공격이 날아온 방향(대시 진행 방향 등). 이펙트를 그쪽으로 뻗게 하는 데만 쓴다
    public virtual void TakeDamage(float amount, Vector2 hitDirection = default)
    {
        if (IsDead || IsSpawning) return; // 생성 연출 중엔 피격 판정 없음
        currentHp = Mathf.Max(0f, currentHp - amount);

        PlayHitEffect(hitDirection);

        if (IsDead)
        {
            if (rb != null) rb.linearVelocity = Vector2.zero;

            // ★ 여기서는 셀을 떨구지 않는다. 드랍 시점은 세 가지다:
            //     ① 섭취했을 때            → OnConsumed()
            //     ② 안 먹고 시체가 사라질 때 → OnConsumableTimeout()
            //     ③ 자폭형이 터졌을 때      → FloaterGerm.Detonate()
            //   즉 '죽는 것'이 아니라 '시체가 정리되는 것'이 조건이다.
            if (persistDeath && !spawnedAtRuntime)
                WorldState.Record(WorldCategory.Monster, deathId ?? WorldState.MakeId(this, persistentId));

            OnDeath();
        }
    }

    // 함정(낙하 혈전 등)에 맞았을 때. 기본은 일반 피해와 같다.
    // 보스 엔카처럼 함정 적중에 별도 반응(큰 피해·그로기·보상 드랍)이 있는 몬스터만 override
    public virtual void TakeTrapDamage(float amount, Object trap)
    {
        TakeDamage(amount, Vector2.down);
    }

    // 맞은 자리에 이펙트를 띄우고 스프라이트를 잠깐 물들인다.
    // 죽은 뒤(노란 시체)엔 색을 건드리지 않으므로 이펙트만 나간다.
    protected void PlayHitEffect(Vector2 hitDirection)
    {
        Vector3 pos = bodyCollider != null ? bodyCollider.bounds.center : transform.position;
        HitEffect.Play(hitEffect, pos, hitDirection, spr);

        if (hitFlashDuration > 0f)
        {
            hitFlashTimer = hitFlashDuration;
            // 죽은 뒤(노란 시체)엔 점멸하지 않는다
            if (hitFlashWhite && spr != null && !(IsDead && TintYellowWhenDead))
                SpriteFlash.For(spr).Flash(hitFlashWhiteColor, hitFlashDuration);
        }
    }

    // 셀 드랍. 몸통(피격) 콜라이더 범위 안에 무작위로 흩뿌린다.
    // absorbTarget을 넣으면 떨어진 셀이 그 대상(섭취한 PC)에게 날아가 자동으로 획득된다
    protected virtual void DropCells(Transform absorbTarget = null)
    {
        if (cellDropTotal <= 0 || cellDropCount <= 0) return;

        Bounds area = bodyCollider != null
            ? bodyCollider.bounds
            : new Bounds(transform.position, Vector3.one);

        int perChunk = cellDropTotal / cellDropCount;
        int remainder = cellDropTotal - perChunk * cellDropCount; // 나머지는 앞쪽 덩어리에 1씩 얹는다

        for (int i = 0; i < cellDropCount; i++)
        {
            int amount = perChunk + (i < remainder ? 1 : 0);
            if (amount <= 0) continue; // 총량이 개수보다 적으면 뒤쪽 덩어리는 안 만든다

            Vector3 pos = new Vector3(
                Random.Range(area.min.x, area.max.x),
                Random.Range(area.min.y, area.max.y),
                transform.position.z);

            SpawnCellChunk(pos, amount, absorbTarget);
        }
    }

    void SpawnCellChunk(Vector3 position, int amount, Transform absorbTarget)
    {
        // 어떤 모습으로 나올지는 CellChunk.Spawn이 정한다
        // (인스펙터 프리팹 → Resources/Effects/CellDrop → 런타임 임시 원 순).
        // 몬스터의 정렬 레이어를 물려줘야 맵/배경 뒤에 숨지 않는다.
        CellChunk chunk = CellChunk.Spawn(position, amount, cellChunkPrefab, spr);
        if (chunk == null) return;

        // 섭취 직후엔 플레이어가 몬스터 자리에 겹쳐 있어서 그냥 두면 생기는 즉시 흡수된다.
        // 잠깐 튀어오르는 동안 못 먹게 막아야 "셀이 나왔다"가 화면에 보인다.
        chunk.pickupDelay = cellPickupDelay;
        chunk.Launch(new Vector2(Random.Range(-cellPopSideSpeed, cellPopSideSpeed),
                                 Random.Range(cellPopUpSpeed * 0.6f, cellPopUpSpeed)));

        if (absorbTarget != null)
            chunk.AttractTo(absorbTarget, cellAbsorbDelay);
    }

    // 사망(체력 0) 시점 훅 — 자폭 등 특수 사망 처리가 필요한 타입에서 override
    protected virtual void OnDeath() { }

    // 둥지(MonsterNest)가 소환 직후 불러주는 설정.
    // Awake는 Instantiate 안에서 이미 끝난 뒤라 타이머를 여기서 다시 건다.
    public virtual void OnSpawnedFromNest(float actionDelay, bool dropCells)
    {
        spawnedAtRuntime = true;
        actionStartDelay = Mathf.Max(0f, actionDelay);
        actionStartTimer = actionStartDelay;
        if (!dropCells) cellDropTotal = 0; // 소환된 몬스터는 셀을 떨구지 않는다 (무한 파밍 방지)
        if (actionStartTimer > 0f) PlaySpawnPresentation();
    }

    // 죽으면서 몬스터를 낳는 타입(부유산포균 등)이 쓰는 생성 함수.
    // 생성한 몬스터를 ChildSpawned로 알려서 몬스터 웨이브가 '자식까지 다 잡아야 끝'으로 판정할 수 있게 한다.
    protected MonsterBase SpawnChildMonster(GameObject prefab, Vector3 position)
    {
        if (prefab == null) return null;
        GameObject go = Instantiate(prefab, position, Quaternion.identity);
        MonsterBase child = go.GetComponent<MonsterBase>();
        if (child == null) return null;

        // 런타임 생성 개체 — 사망 기록을 남기지 않는다 (같은 이름 "(Clone)"끼리 기록이 겹쳐 다음 개체가 바로 사라지던 문제도 막는다)
        child.spawnedAtRuntime = true;
        // 둥지·웨이브에서 나와 셀을 안 주는 부모의 자식도 셀을 안 준다 (무한 파밍 방지)
        if (spawnedAtRuntime && cellDropTotal <= 0) child.cellDropTotal = 0;

        ChildSpawned?.Invoke(child);
        return child;
    }

    protected virtual void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, detectionRange);
        Gizmos.color = Color.magenta;
        Gizmos.DrawWireSphere(transform.position, attackRange);

        // 판정 박스: 켜져있으면 노란 채움, 꺼져있으면 회색 테두리만
        if (attackHitbox is BoxCollider2D box)
        {
            Gizmos.matrix = box.transform.localToWorldMatrix;
            if (box.enabled)
            {
                Gizmos.color = new Color(1f, 1f, 0f, 0.4f);
                Gizmos.DrawCube(box.offset, box.size);
                Gizmos.color = Color.yellow;
                Gizmos.DrawWireCube(box.offset, box.size);
            }
            else
            {
                Gizmos.color = Color.gray;
                Gizmos.DrawWireCube(box.offset, box.size);
            }
            Gizmos.matrix = Matrix4x4.identity;
        }
    }
}
