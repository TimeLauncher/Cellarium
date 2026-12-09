using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 보스 '뿌리내린 감염 엔카' (MS_Boss_Encar) — 기획서 Cellarium_A14_Boss (1).
// 심장 지역 보스. 스스로 걸어 다니지 않고(속도 X) 제자리에서 패턴만으로 움직인다.
//
// 행동 선택 규칙 (침식 거미균과 같음)
//   ① 쿨타임이 끝난 '우선' 패턴(3연속 베기 PC≤6, 돌진)이 있으면 그것부터. 우선 순위가 같으면 가중치 확률
//   ② 없으면 거리 조건을 만족하는 '일반' 패턴(깨물기 PC≤3.5, 덮치기 PC≥2, 산성 뱉기 PC≥2) 중 가중치 확률로 1개
//   쿨타임은 패턴이 끝난 직후부터 돈다.
//
// 전투: PC가 engageRange 안에 처음 들어오면 시작. PC(조종 중인 캐릭터)가 upperAreas(상단 구역) 안에 있으면 추적 해제
//   → 새 패턴을 시작하지 않고 기다린다 (그 사이 PC가 기믹을 수행).
// 함정: 낙하 혈전(FallingClot)에 맞으면 trapDamage(500) + trapGroggy(5초) 그로기 + '보스 잔해'(체력·분열 게이지 회복) 드랍.
//   함정에 disableChargeAfterTrapHits(2)번 맞으면 돌진을 더 이상 쓰지 않는다.
// 처치: 사망 연출 → '엔카의 갑각' 아이템(KeyItemPickup) 드랍 → 사라짐. 처치 기록은 세이브포인트 리젠에도 안 지워진다.
//
// 몸 판정: 크기가 커서 루트 오브젝트에 BoxCollider2D를 여러 개 붙여 복합 사각형으로 만든다 (트리거 아닌 것 전부가 몸).
//   스프라이트가 바라보는 방향(Sprite Faces Right)을 맞춰 두면 돌아설 때 박스 오프셋도 같이 좌우 반전된다.
// 애니메이션이 아직 없어서 공격 범위를 반투명 판으로 보여준다 (준비 = 보라, 판정 = 빨강).
// 애니메이터 트리거 (파라미터가 있을 때만): Engage, Bite, PounceReady, Pounce, AcidJump, AcidSpit,
//   Slash1, Slash2, Slash3, ChargeReady, Charge, WallHit, Groggy, GroggyEnd, Death
public class EncarBoss : MonsterBase
{
    [System.Serializable]
    public class ComboHit
    {
        [Tooltip("준비시간(초)")] public float windup = 1f;
        [Tooltip("공격 범위 (가로, 세로). 몸 앞쪽 끝에 붙는다")] public Vector2 boxSize = new Vector2(3f, 3f);
        public float damage = 50f;
        [Tooltip("판정과 함께 앞으로 이동하는 거리(타일)")] public float stepForward = 2f;
    }

    [Header("엔카 - 전투 돌입 / 추적 해제")]
    [Tooltip("PC가 이 거리 안에 처음 들어오면 전투 시작 (몸 중심 기준)")]
    public float engageRange = 14f;
    [Tooltip("조종 중인 캐릭터가 이 영역들(트리거 박스) 안에 있으면 추적 해제 — 상단 구역 전체를 덮는 박스를 넣는다")]
    public Collider2D[] upperAreas = new Collider2D[0];
    [Tooltip("켜면 처치 기록이 세이브포인트의 몬스터 리젠에도 지워지지 않는다")]
    public bool stayDefeated = true;
    [Tooltip("켜면 전투 시작 시 우선 패턴(3연속 베기·돌진)이 쿨타임을 한 번 다 채운 뒤부터 나온다")]
    public bool priorityStartsOnCooldown = true;

    [Header("엔카 - 몸")]
    [Tooltip("스프라이트 원본이 오른쪽을 보고 있으면 켠다 (기획서 이미지는 왼쪽을 봄)")]
    public bool spriteFacesRight = false;
    [Tooltip("평소 받는 중력 배율 (패턴으로 뛰는 동안엔 꺼진다)")]
    [Min(0f)] public float bodyGravity = 3f;

    [Header("깨물기 (일반)")]
    public float biteWeight = 1f;
    [Tooltip("PC가 이 거리 이내일 때")] public float biteRange = 3.5f;
    public float biteWindup = 0.7f;
    public float biteActiveTime = 0.2f;
    public float biteRecovery = 1f;
    [Tooltip("공격 범위 (가로, 세로). 몸 앞쪽 끝에 붙는다")]
    public Vector2 biteBoxSize = new Vector2(3f, 3f);
    [Tooltip("범위 위치 보정 (앞쪽, 위쪽)")]
    public Vector2 biteBoxOffset = Vector2.zero;
    public float biteDamage = 100f;

    [Header("덮치기 (일반)")]
    public float pounceWeight = 1f;
    [Tooltip("PC가 이 거리 이상일 때")] public float pounceMinRange = 2f;
    public float pounceWindup = 0.8f;
    public float pounceRecovery = 0.5f;
    [Tooltip("점프 높이 (최소~최대 타일)")]
    public Vector2 pounceHeight = new Vector2(8f, 10f);
    [Tooltip("체공 시간(초)")]
    [Min(0.1f)] public float pounceAirTime = 1f;
    [Tooltip("착지 판정 = 착지한 몸 범위 + 이만큼 여유")]
    public float pounceLandPadding = 0.5f;
    public float pounceDamage = 50f;

    [Header("산성 뱉기 (일반) = 준비(뒤로 점프) → 발사(연계)")]
    public float acidWeight = 1f;
    [Tooltip("PC가 이 거리 이상일 때")] public float acidMinRange = 2f;
    public float acidPrepWindup = 0.8f;
    public float acidPrepRecovery = 0.2f;
    [Tooltip("PC 반대 방향으로 뛰는 거리 (최소~최대 타일). 벽이 가까우면 벽 앞까지만")]
    public Vector2 acidJumpDistance = new Vector2(3f, 6f);
    public float acidJumpHeight = 3f;
    [Min(0.1f)] public float acidJumpAirTime = 0.6f;
    public float acidFireWindup = 0.5f;
    public float acidFireRecovery = 1f;
    [Tooltip("세 갈래 발사 각도 (수평 기준 위쪽 +, 도). 기획서 그림: 앞쪽 위로 퍼지는 세 줄기")]
    public float[] acidAngles = { 0f, 15f, 30f };
    [Tooltip("투사체 크기 (기획서 1.5x1.5)")]
    public float acidProjectileSize = 1.5f;
    public float acidSpeed = 12f;
    public float acidDamage = 50f;
    [Tooltip("발사 위치 (몸 앞쪽 끝에서 앞쪽, 발바닥에서 위쪽)")]
    public Vector2 acidMouthOffset = new Vector2(0.5f, 2.5f);
    [Tooltip("비우면 초록 네모로 임시 생성 (AcidProjectile + Rigidbody2D + 트리거 콜라이더)")]
    public GameObject acidProjectilePrefab;

    [Header("3연속 베기 (우선)")]
    public int comboPriority = 1;
    public float comboWeight = 1f;
    [Tooltip("PC가 이 거리 이내일 때")] public float comboRange = 6f;
    public float comboCooldown = 8f;
    [Tooltip("판정 유지 시간 (각 타 공통)")]
    public float comboActiveTime = 0.2f;
    [Tooltip("마지막 타 후딜레이")]
    public float comboRecovery = 1.5f;
    [Tooltip("1타·2타·3타 (기획서 표: 준비 1.5 / 0.2 / 1.2초, 3타 4x4 범위 100 피해)")]
    public ComboHit[] comboHits =
    {
        new ComboHit { windup = 1.5f, boxSize = new Vector2(3f, 3f), damage = 50f, stepForward = 2f },
        new ComboHit { windup = 0.2f, boxSize = new Vector2(3f, 3f), damage = 50f, stepForward = 2f },
        new ComboHit { windup = 1.2f, boxSize = new Vector2(4f, 4f), damage = 100f, stepForward = 0f },
    };

    [Header("돌진 (우선)")]
    public int chargePriority = 1;
    public float chargeWeight = 1f;
    public float chargeCooldown = 15f;
    [Tooltip("준비시간(초). 기획서 표 1.5초 / 본문 3초")]
    public float chargeWindup = 1.5f;
    [Tooltip("초당 이동 타일 (기획서 6)")]
    public float chargeSpeed = 6f;
    [Tooltip("벽을 못 만나도 이 시간이 지나면 멈춘다 (안전장치)")]
    public float chargeMaxTime = 8f;
    public float chargeDamage = 50f;
    public float chargeRecovery = 1f;
    [Tooltip("벽에 부딪혔을 때 그로기 시간(초)")]
    public float wallGroggy = 3.5f;
    [Tooltip("함정에 이 횟수만큼 맞으면(좌우 기믹 모두 완료) 돌진을 더 이상 쓰지 않는다. 0이면 계속 쓴다")]
    public int disableChargeAfterTrapHits = 2;

    [Header("함정 적중 (낙하 혈전)")]
    public float trapDamage = 500f;
    public float trapGroggy = 5f;
    [Tooltip("보스 잔해: 섭취 시 체력 회복량")]
    public float remainsHeal = 100f;
    [Tooltip("보스 잔해: 섭취 시 분열 게이지 회복량")]
    public float remainsFission = 100f;
    [Tooltip("보스 잔해 프리팹 (HealCell 필요). 비우면 초록 동그라미로 임시 생성")]
    public GameObject remainsPrefab;
    [Tooltip("잔해가 튀어나가는 속도 (옆, 위)")]
    public Vector2 remainsLaunch = new Vector2(4f, 7f);
    [Min(0.1f)] public float remainsGravity = 25f;

    [Header("처치")]
    [Min(0f)] public float deathDuration = 2f;
    public string rewardItemId = "EncarCarapace";
    public string rewardItemName = "엔카의 갑각";
    [Tooltip("보상 아이템 프리팹. 비우면 하늘색 동그라미로 임시 생성")]
    public GameObject rewardItemPrefab;

    [Header("화면 진동 (기획서 A14: 거대 몬스터 덮치기·벽 충돌)")]
    [Tooltip("덮치기 착지 순간")]
    public CameraShake.Settings pounceLandShake = new CameraShake.Settings(0.25f, 0.3f, 25f);
    [Tooltip("돌진하다 벽에 부딪힌 순간")]
    public CameraShake.Settings wallHitShake = new CameraShake.Settings(0.35f, 0.4f, 25f);

    [Header("공격 범위 표시")]
    public bool showAttackAreas = true;

    // ── 외부에서 보는 상태 (보스방 관리자 EncarBossRoom) ──
    public bool IsEngaged => engaged;
    public bool IsGroggy => groggyTimer > 0f;
    public int TrapHits => trapHits;
    public event System.Action<EncarBoss, Object> TrapHit;
    public event System.Action<EncarBoss> Defeated;

    bool engaged;
    bool trackingSuspended;
    int trapHits;
    float groggyTimer;
    float comboTimer, chargeTimer;
    bool scripted; // 패턴이 몸을 직접 옮기는 중 (중력·속도 정지)
    Coroutine patternRoutine;
    Vector2 lastTargetPos;

    readonly List<Collider2D> bodyColliders = new List<Collider2D>();
    readonly List<Vector2> bodyBaseOffsets = new List<Vector2>();
    SpriteRenderer telegraph;

    static readonly Color TelegraphColor = new Color(0.75f, 0.3f, 1f, 0.2f);
    static readonly Color ActiveColor = new Color(1f, 0.25f, 0.15f, 0.55f);
    static readonly Color AcidTint = new Color(0.55f, 1f, 0.3f, 1f);
    static readonly Color RemainsTint = new Color(0.35f, 1f, 0.45f, 1f);
    static readonly Color RewardTint = new Color(0.55f, 0.85f, 1f, 1f);

    string BossKey => "boss:" + WorldState.MakeId(this, persistentId);

    // 컴포넌트를 처음 붙였을 때 기획서 수치로 채운다
    protected virtual void Reset()
    {
        maxHp = 2000f;
        moveSpeed = 0f;              // 속도 X — 패턴으로만 움직인다
        attackDamage = 50f;          // 기본(접촉) 피해
        knockbackResistance = 0f;    // 대시에 밀리지 않는다
        maxLeashDistance = 0f;
        detectionRange = engageRange;
        cellDropTotal = 0;
        cellDropCount = 1;
        showConsumeIndicator = false;
        persistDeath = false;        // 처치 기록은 'boss:' 이벤트 키로 따로 남긴다
        avoidLedges = false;
        separateFromMonsters = false;
        retreatWhenPinned = false;

        int player = LayerMask.NameToLayer("Player");
        if (player >= 0) playerMask = 1 << player;
        int monster = LayerMask.NameToLayer("Monster");
        if (monster >= 0) gameObject.layer = monster;
    }

    protected override void Awake()
    {
        showConsumeIndicator = false; // 섭취 대상이 아니다 (섭취 원·섭취 콜라이더를 만들지 않음)
        base.Awake();

        foreach (var c in GetComponents<Collider2D>())
        {
            if (c.isTrigger) continue;
            bodyColliders.Add(c);
            bodyBaseOffsets.Add(c.offset);
        }
        // 배치된 그대로(원본 그림이 보는 방향)에서 시작 — 박스 오프셋이 그 방향 기준으로 그려져 있다
        facingDir = spriteFacesRight ? 1 : -1;
        if (spr != null) spr.flipX = false;
        if (rb != null)
        {
            rb.freezeRotation = true;
            rb.gravityScale = bodyGravity;
        }
    }

    protected override void Start()
    {
        base.Start();
        if (stayDefeated && WorldState.Has(WorldCategory.Event, BossKey))
        {
            // 잡아 놓고 보상을 안 먹은 채 나갔거나, 먹고 세이브 전에 죽었으면 보상만 다시 놓아 준다
            if (!string.IsNullOrEmpty(rewardItemId) && !KeyItemPickup.Has(rewardItemId))
                SpawnReward(FloorBelow(BodyBounds.center.x) + Vector2.up * 0.6f, false);
            Destroy(gameObject);
        }
    }

    public override bool IsConsumable => false;
    protected override bool TintYellowWhenDead => false;
    protected override bool CanRetreat => false;
    protected override void DropCells(Transform absorbTarget = null) { }

    protected override void Update()
    {
        base.Update();
        float dt = Time.deltaTime;
        if (comboTimer > 0f) comboTimer -= dt;
        if (chargeTimer > 0f) chargeTimer -= dt;
        if (groggyTimer > 0f && !IsDead)
        {
            groggyTimer -= dt;
            if (groggyTimer <= 0f) SetTriggerIfExists("GroggyEnd");
        }
        if (target != null) lastTargetPos = target.position;
    }

    // ── 감지: 한 번 조우하면 끝까지. 상단 구역에 있으면 추적 해제 ─────────

    protected override void UpdateDetection()
    {
        Transform pc = CurrentPlayer();
        if (!engaged)
        {
            if (pc == null || Vector2.Distance(BodyBounds.center, pc.position) > engageRange) { target = null; return; }
            engaged = true;
            if (priorityStartsOnCooldown)
            {
                comboTimer = comboCooldown;
                chargeTimer = chargeCooldown;
            }
            SetTriggerIfExists("Engage");
        }

        trackingSuspended = pc != null && InUpperArea(pc.position);
        target = trackingSuspended ? null : pc;
        hasDetectedPlayer = target != null;
    }

    Transform CurrentPlayer()
    {
        PlayerManager m = PlayerManager.Instance;
        if (m != null && m.currentPlayer != null) return m.currentPlayer.transform;
        Collider2D hit = Physics2D.OverlapCircle(BodyBounds.center, engageRange, playerMask);
        return hit != null && hit.GetComponent<PlayerController>() != null ? hit.transform : null;
    }

    bool InUpperArea(Vector2 p)
    {
        if (upperAreas == null) return false;
        foreach (var a in upperAreas)
            if (a != null && a.enabled && a.OverlapPoint(p)) return true;
        return false;
    }

    // ── 행동 선택 ────────────────────────────────────────────────

    struct Choice
    {
        public int priority;
        public float weight;
        public System.Func<IEnumerator> run;
    }

    bool ChargeAvailable => disableChargeAfterTrapHits <= 0 || trapHits < disableChargeAfterTrapHits;

    protected override void UpdateBehavior()
    {
        if (!engaged || isAttacking || patternRoutine != null || groggyTimer > 0f || target == null) return;

        System.Func<IEnumerator> pick = ChoosePattern();
        if (pick != null) StartPattern(pick());
    }

    System.Func<IEnumerator> ChoosePattern()
    {
        float dist = HorizontalGap(target.position);

        var priority = new List<Choice>();
        if (comboTimer <= 0f && dist <= comboRange)
            priority.Add(new Choice { priority = comboPriority, weight = comboWeight, run = ComboPattern });
        if (chargeTimer <= 0f && ChargeAvailable)
            priority.Add(new Choice { priority = chargePriority, weight = chargeWeight, run = ChargePattern });

        if (priority.Count > 0)
        {
            int best = int.MaxValue;
            foreach (var c in priority) best = Mathf.Min(best, c.priority);
            priority.RemoveAll(c => c.priority != best);
            var p = WeightedPick(priority);
            if (p != null) return p;
        }

        var normal = new List<Choice>();
        if (dist <= biteRange) normal.Add(new Choice { weight = biteWeight, run = BitePattern });
        if (dist >= pounceMinRange) normal.Add(new Choice { weight = pounceWeight, run = PouncePattern });
        if (dist >= acidMinRange) normal.Add(new Choice { weight = acidWeight, run = AcidPattern });
        return WeightedPick(normal);
    }

    static System.Func<IEnumerator> WeightedPick(List<Choice> list)
    {
        float total = 0f;
        foreach (var c in list) total += Mathf.Max(0f, c.weight);
        if (total <= 0f) return null;
        float r = Random.value * total;
        foreach (var c in list)
        {
            r -= Mathf.Max(0f, c.weight);
            if (r <= 0f) return c.run;
        }
        return list[list.Count - 1].run;
    }

    // PC와의 거리 = 몸 가장자리에서 PC까지 (몸이 8칸이라 중심 거리로 재면 붙어 있어도 4칸이 된다)
    float HorizontalGap(Vector2 p)
    {
        Bounds b = BodyBounds;
        float dx = p.x < b.min.x ? b.min.x - p.x : (p.x > b.max.x ? p.x - b.max.x : 0f);
        float dy = p.y < b.min.y ? b.min.y - p.y : (p.y > b.max.y ? p.y - b.max.y : 0f);
        return Mathf.Sqrt(dx * dx + dy * dy);
    }

    void StartPattern(IEnumerator body)
    {
        patternRoutine = StartCoroutine(RunPattern(body));
    }

    IEnumerator RunPattern(IEnumerator body)
    {
        isAttacking = true;
        FaceTarget();
        yield return body;
        EndScripted();
        Hide(telegraph);
        isAttacking = false;
        patternRoutine = null;
    }

    void StopPattern()
    {
        if (patternRoutine != null) StopCoroutine(patternRoutine);
        patternRoutine = null;
        isAttacking = false;
        EndScripted();
        Hide(telegraph);
    }

    // ── 깨물기: 전방 3x3 ─────────────────────────────────────────

    IEnumerator BitePattern()
    {
        SetTriggerIfExists("Bite");
        Vector2 center = FrontBox(biteBoxSize, biteBoxOffset);
        ShowBox(center, biteBoxSize, TelegraphColor);
        yield return new WaitForSeconds(biteWindup);

        ShowBox(center, biteBoxSize, ActiveColor);
        yield return HitFor(() => FrontBox(biteBoxSize, biteBoxOffset), biteBoxSize, biteDamage, biteActiveTime);
        Hide(telegraph);
        yield return new WaitForSeconds(biteRecovery);
    }

    // ── 덮치기: 준비 → 8~10칸 높이 점프 → 시전 순간 PC가 있던 자리에 착지 ──────────

    IEnumerator PouncePattern()
    {
        SetTriggerIfExists("PounceReady");
        float landX = ClampBodyX(TargetPos().x);
        Vector2 land = new Vector2(landX, FloorBelow(landX).y + FeetOffset);
        Bounds landBody = BodyBoundsAt(land);
        Vector2 hitSize = (Vector2)landBody.size + Vector2.one * pounceLandPadding * 2f;
        ShowBox(landBody.center, hitSize, TelegraphColor);
        yield return new WaitForSeconds(pounceWindup);

        SetTriggerIfExists("Pounce");
        float h = Random.Range(pounceHeight.x, Mathf.Max(pounceHeight.x, pounceHeight.y));
        yield return JumpTo(land, h, pounceAirTime);

        CameraShake.Shake(pounceLandShake);
        ShowBox(landBody.center, hitSize, ActiveColor);
        HitBox(landBody.center, hitSize, pounceDamage);
        yield return new WaitForSeconds(0.12f);
        Hide(telegraph);
        yield return new WaitForSeconds(pounceRecovery);
    }

    // ── 산성 뱉기: PC 반대로 뒤로 점프 → 0.5초 뒤 세 갈래 투사체 ──────────

    IEnumerator AcidPattern()
    {
        SetTriggerIfExists("AcidJump");
        yield return new WaitForSeconds(acidPrepWindup);

        float back = -facingDir; // PC를 본 채로 뒤로
        float want = Random.Range(acidJumpDistance.x, Mathf.Max(acidJumpDistance.x, acidJumpDistance.y));
        float dist = FreeDistance(back, want);
        if (dist > 0.1f)
        {
            float x = transform.position.x + back * dist;
            Vector2 land = new Vector2(x, FloorBelow(x).y + FeetOffset);
            yield return JumpTo(land, acidJumpHeight, acidJumpAirTime);
        }
        yield return new WaitForSeconds(acidPrepRecovery);

        // 연계: 발사
        FaceTarget();
        SetTriggerIfExists("AcidSpit");
        yield return new WaitForSeconds(acidFireWindup);
        Bounds b = BodyBounds;
        Vector2 mouth = new Vector2((facingDir > 0 ? b.max.x : b.min.x) + acidMouthOffset.x * facingDir, b.min.y + acidMouthOffset.y);
        foreach (float a in acidAngles)
        {
            float rad = a * Mathf.Deg2Rad;
            LaunchAcid(mouth, new Vector2(Mathf.Cos(rad) * facingDir, Mathf.Sin(rad)));
        }
        yield return new WaitForSeconds(acidFireRecovery);
    }

    void LaunchAcid(Vector2 from, Vector2 dir)
    {
        GameObject go;
        if (acidProjectilePrefab != null)
        {
            go = Instantiate(acidProjectilePrefab, from, Quaternion.identity);
        }
        else
        {
            go = new GameObject("EncarAcid");
            go.transform.position = from;
            go.transform.localScale = Vector3.one * acidProjectileSize;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = SquareSprite();
            sr.color = AcidTint;
            if (spr != null) { sr.sortingLayerID = spr.sortingLayerID; sr.sortingOrder = spr.sortingOrder + 2; }
            go.AddComponent<BoxCollider2D>().isTrigger = true; // 1x1 x 스케일 = 1.5x1.5
            go.AddComponent<Rigidbody2D>();
        }
        var proj = go.GetComponent<AcidProjectile>();
        if (proj == null) proj = go.AddComponent<AcidProjectile>();
        proj.Init(dir, acidSpeed, acidDamage);
    }

    // ── 3연속 베기 ───────────────────────────────────────────────

    IEnumerator ComboPattern()
    {
        for (int i = 0; i < comboHits.Length; i++)
        {
            ComboHit hit = comboHits[i];
            if (hit == null) continue;
            SetTriggerIfExists("Slash" + (i + 1));

            ShowBox(FrontBox(hit.boxSize, Vector2.zero), hit.boxSize, TelegraphColor);
            yield return new WaitForSeconds(hit.windup);

            // 판정과 함께 앞으로 이동 (벽 앞에서 멈춤). 범위는 몸을 따라간다
            float duration = Mathf.Max(0.05f, comboActiveTime);
            float step = FreeDistance(facingDir, Mathf.Max(0f, hit.stepForward));
            float moved = 0f, t = 0f;
            bool landed = false;
            BeginScripted();
            while (t < duration)
            {
                t += Time.fixedDeltaTime;
                float goal = step * Mathf.Clamp01(t / duration);
                transform.position += Vector3.right * (facingDir * (goal - moved));
                moved = goal;
                Vector2 c = FrontBox(hit.boxSize, Vector2.zero);
                ShowBox(c, hit.boxSize, ActiveColor);
                if (!landed) landed = HitBox(c, hit.boxSize, hit.damage);
                yield return new WaitForFixedUpdate();
            }
            EndScripted();
            Hide(telegraph);
        }
        comboTimer = comboCooldown;
        yield return new WaitForSeconds(comboRecovery);
    }

    // ── 돌진: 준비 → 벽에 부딪힐 때까지 전방 이동 → 벽 충돌 시 그로기 ──────────

    IEnumerator ChargePattern()
    {
        SetTriggerIfExists("ChargeReady");
        yield return new WaitForSeconds(chargeWindup);

        SetTriggerIfExists("Charge");
        float dir = facingDir;
        bool hitPlayer = false, hitWall = false;
        float t = 0f;
        BeginScripted();
        while (t < chargeMaxTime)
        {
            float want = Mathf.Max(0.1f, chargeSpeed) * Time.fixedDeltaTime;
            float free = FreeDistance(dir, want);
            transform.position += Vector3.right * (dir * free);
            Bounds b = BodyBounds;
            if (!hitPlayer) hitPlayer = HitBox(b.center, b.size, chargeDamage);
            if (free < want - 0.001f) { hitWall = true; break; }
            t += Time.fixedDeltaTime;
            yield return new WaitForFixedUpdate();
        }
        EndScripted();

        chargeTimer = chargeCooldown;
        if (hitWall)
        {
            SetTriggerIfExists("WallHit");
            CameraShake.Shake(wallHitShake);
            groggyTimer = Mathf.Max(groggyTimer, wallGroggy);
            yield break; // 그로기 동안은 UpdateBehavior가 새 패턴을 고르지 않는다
        }
        yield return new WaitForSeconds(chargeRecovery);
    }

    // ── 함정 적중 ────────────────────────────────────────────────

    public override void TakeTrapDamage(float amount, Object trap)
    {
        if (IsDead) return;
        trapHits++;
        TakeDamage(trapDamage, Vector2.down);
        TrapHit?.Invoke(this, trap);
        if (IsDead) return;

        StopPattern();
        groggyTimer = Mathf.Max(groggyTimer, trapGroggy);
        SetTriggerIfExists("Groggy");
        DropRemains();
    }

    // 보스 잔해: 몸 옆(벽에서 먼 쪽)으로 튀어나와 바닥에 내려앉는다. 섭취하면 체력·분열 게이지 회복
    void DropRemains()
    {
        Bounds b = BodyBounds;
        float leftRoom = CastSurface(b.center, Vector2.left, 60f, out RaycastHit2D l) ? l.distance : 60f;
        float rightRoom = CastSurface(b.center, Vector2.right, 60f, out RaycastHit2D r) ? r.distance : 60f;
        float side = rightRoom >= leftRoom ? 1f : -1f;
        Vector2 at = new Vector2(side > 0 ? b.max.x + 0.5f : b.min.x - 0.5f, b.center.y);

        GameObject go;
        if (remainsPrefab != null)
        {
            go = Instantiate(remainsPrefab, at, Quaternion.identity);
        }
        else
        {
            go = new GameObject("EncarRemains");
            go.transform.position = at;
            go.transform.localScale = Vector3.one * 0.8f;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = CircleSprite();
            sr.color = RemainsTint;
            if (spr != null) { sr.sortingLayerID = spr.sortingLayerID; sr.sortingOrder = spr.sortingOrder + 1; }
            go.AddComponent<CircleCollider2D>().radius = 0.5f;
            int monster = LayerMask.NameToLayer("Monster");
            if (monster >= 0) go.layer = monster;
            var cell = go.AddComponent<HealCell>();
            cell.healAmount = remainsHeal;
            cell.fissionAmount = remainsFission;
            go.AddComponent<ConsumeIndicator>();
        }

        var heal = go.GetComponent<HealCell>();
        if (heal != null) heal.Launch(new Vector2(side * remainsLaunch.x, remainsLaunch.y), remainsGravity);
    }

    // ── 사망 ────────────────────────────────────────────────────

    protected override void OnDeath()
    {
        StopPattern();
        groggyTimer = 0f;
        if (stayDefeated) WorldState.Record(WorldCategory.Event, BossKey);
        if (rb != null) rb.gravityScale = bodyGravity;
        SetTriggerIfExists("Death");
        Defeated?.Invoke(this);
        StartCoroutine(DeathRoutine());
    }

    IEnumerator DeathRoutine()
    {
        if (deathDuration > 0f) yield return new WaitForSeconds(deathDuration);
        if (!string.IsNullOrEmpty(rewardItemId)) SpawnReward(BodyBounds.center, true);
        Destroy(gameObject);
    }

    void SpawnReward(Vector2 at, bool fall)
    {
        var item = KeyItemPickup.Create(at, rewardItemId, rewardItemName, rewardItemPrefab, spr, RewardTint, CircleSprite());
        if (fall) item.FallToGround();
    }

    // ── 이동 ────────────────────────────────────────────────────

    // 스스로 걷지 않는다. 패턴이 몸을 옮기는 동안엔 속도를 지우고, 평소엔 중력만 받는다
    protected override void UpdateMovement()
    {
        if (rb == null) return;
        rb.linearVelocity = scripted ? Vector2.zero : new Vector2(0f, rb.linearVelocity.y);
    }

    void BeginScripted()
    {
        scripted = true;
        if (rb != null) { rb.linearVelocity = Vector2.zero; rb.gravityScale = 0f; }
    }

    void EndScripted()
    {
        scripted = false;
        if (rb != null) rb.gravityScale = bodyGravity;
    }

    // 포물선 점프 (transform 위치 기준 목적지)
    IEnumerator JumpTo(Vector2 land, float height, float airTime)
    {
        BeginScripted();
        Vector2 start = transform.position;
        float t = 0f;
        airTime = Mathf.Max(0.05f, airTime);
        while (t < airTime)
        {
            t += Time.fixedDeltaTime;
            float k = Mathf.Clamp01(t / airTime);
            transform.position = Vector2.Lerp(start, land, k) + Vector2.up * (Mathf.Sin(k * Mathf.PI) * height);
            yield return new WaitForFixedUpdate();
        }
        transform.position = land;
        EndScripted();
    }

    // dir(±1) 방향으로 want만큼 갈 때 지형(벽)에 막히기 전까지 갈 수 있는 거리
    float FreeDistance(float dir, float want)
    {
        if (want <= 0f) return 0f;
        Bounds b = BodyBounds;
        // 바닥을 긁지 않게 발밑을 조금 띄운 상자로 쏜다
        Vector2 size = new Vector2(b.size.x * 0.98f, Mathf.Max(0.1f, b.size.y - 0.3f));
        Vector2 origin = new Vector2(b.center.x, b.center.y + 0.15f);
        float best = want;
        foreach (var h in Physics2D.BoxCastAll(origin, size, 0f, new Vector2(Mathf.Sign(dir), 0f), want + 0.05f))
        {
            if (!IsTerrain(h.collider)) continue;
            if (h.distance <= 0f) continue; // 이미 겹친 면은 무시
            best = Mathf.Min(best, Mathf.Max(0f, h.distance - 0.05f));
        }
        return best;
    }

    bool IsTerrain(Collider2D c)
    {
        if (c == null || c.isTrigger) return false;
        if (c.transform == transform || c.transform.IsChildOf(transform)) return false;
        if (c.GetComponentInParent<MonsterBase>() != null) return false;
        if (c.GetComponentInParent<PlayerController>() != null) return false;
        return true;
    }

    // 몸 중심을 x에 둘 때 좌우 벽에 박히지 않도록 밀어낸 x (보스가 서 있는 높이 기준)
    float ClampBodyX(float x)
    {
        Bounds b = BodyBounds;
        float half = b.extents.x;
        float y = b.center.y + 0.15f;
        float centerOffset = b.center.x - transform.position.x;
        float cx = x + centerOffset;
        if (CastSurface(new Vector2(cx, y), Vector2.left, half, out RaycastHit2D l)) cx = l.point.x + half + 0.05f;
        if (CastSurface(new Vector2(cx, y), Vector2.right, half, out RaycastHit2D r)) cx = r.point.x - half - 0.05f;
        return cx - centerOffset;
    }

    // 보스가 서 있는 바닥 높이에서 x 지점의 바닥 (PC가 공중·발판 위에 있어도 보스 바닥 기준)
    Vector2 FloorBelow(float x)
    {
        Bounds b = BodyBounds;
        Vector2 from = new Vector2(x, b.min.y + 1f);
        if (CastSurface(from, Vector2.down, 40f, out RaycastHit2D hit)) return hit.point;
        return new Vector2(x, b.min.y);
    }

    float FeetOffset => transform.position.y - BodyBounds.min.y;

    Bounds BodyBoundsAt(Vector2 transformPos)
    {
        Bounds b = BodyBounds;
        b.center += (Vector3)(transformPos - (Vector2)transform.position);
        return b;
    }

    // 복합 사각형 몸 전체를 감싸는 범위
    public Bounds BodyBounds
    {
        get
        {
            bool any = false;
            Bounds b = new Bounds(transform.position, Vector3.one);
            foreach (var c in bodyColliders)
            {
                if (c == null || !c.enabled) continue;
                if (!any) { b = c.bounds; any = true; }
                else b.Encapsulate(c.bounds);
            }
            if (!any && bodyCollider != null) b = bodyCollider.bounds;
            return b;
        }
    }

    // ── 방향 ────────────────────────────────────────────────────

    protected override void FaceDirection(float dirX)
    {
        if (Mathf.Abs(dirX) <= 0.01f) return;
        int dir = dirX < 0 ? -1 : 1;
        bool changed = dir != facingDir;
        facingDir = dir;
        if (spr != null) spr.flipX = spriteFacesRight ? dir < 0 : dir > 0;
        if (!changed) return;

        // 복합 사각형도 같이 좌우 반전 (원본 그림이 보는 방향일 때가 기준 오프셋)
        bool native = spriteFacesRight ? dir > 0 : dir < 0;
        for (int i = 0; i < bodyColliders.Count; i++)
        {
            if (bodyColliders[i] == null) continue;
            Vector2 o = bodyBaseOffsets[i];
            bodyColliders[i].offset = native ? o : new Vector2(-o.x, o.y);
        }
    }

    void FaceTarget() => FaceDirection(TargetPos().x - BodyBounds.center.x);
    Vector2 TargetPos() => target != null ? (Vector2)target.position : lastTargetPos;

    // ── 판정 ────────────────────────────────────────────────────

    // 몸 앞쪽 끝에 붙는 상자 중심 (발바닥 기준 높이)
    Vector2 FrontBox(Vector2 size, Vector2 offset)
    {
        Bounds b = BodyBounds;
        float front = facingDir > 0 ? b.max.x : b.min.x;
        return new Vector2(front + facingDir * (size.x * 0.5f + offset.x), b.min.y + size.y * 0.5f + offset.y);
    }

    IEnumerator HitFor(System.Func<Vector2> center, Vector2 size, float damage, float duration)
    {
        float t = 0f;
        bool hit = false;
        while (t < Mathf.Max(0.05f, duration))
        {
            if (!hit) hit = HitBox(center(), size, damage);
            t += Time.deltaTime;
            yield return null;
        }
    }

    bool HitBox(Vector2 center, Vector2 size, float damage)
    {
        foreach (var h in Physics2D.OverlapBoxAll(center, size, 0f, playerMask))
        {
            PlayerController pc = h.GetComponent<PlayerController>();
            if (pc == null) continue;
            pc.TakeDamage(damage, KnockbackVector(pc.transform.position), stunDuration, DamageSource.Attack);
            return true;
        }
        return false;
    }

    // 몸통 접촉 피해 — 복합 사각형 전부
    protected override void CheckContactDamage()
    {
        foreach (var c in bodyColliders)
        {
            if (c == null || !c.enabled) continue;
            Collider2D hit = Physics2D.OverlapBox(c.bounds.center, c.bounds.size, 0f, playerMask);
            if (hit == null) continue;
            PlayerController pc = hit.GetComponent<PlayerController>();
            if (pc == null) continue;
            pc.TakeDamage(attackDamage, KnockbackVector(pc.transform.position), stunDuration, DamageSource.Contact);
            return;
        }
    }

    // ── 범위 표시 (임시) ─────────────────────────────────────────

    void ShowBox(Vector2 center, Vector2 size, Color color)
    {
        if (!showAttackAreas) return;
        if (telegraph == null)
        {
            var go = new GameObject(name + "_AttackArea");
            telegraph = go.AddComponent<SpriteRenderer>();
            telegraph.sprite = SquareSprite();
            if (spr != null) { telegraph.sortingLayerID = spr.sortingLayerID; telegraph.sortingOrder = spr.sortingOrder - 1; }
            else telegraph.sortingOrder = 50;
        }
        telegraph.transform.SetPositionAndRotation(center, Quaternion.identity);
        telegraph.transform.localScale = new Vector3(size.x, size.y, 1f);
        telegraph.color = color;
        telegraph.gameObject.SetActive(true);
    }

    static void Hide(SpriteRenderer area)
    {
        if (area != null) area.gameObject.SetActive(false);
    }

    void OnDestroy()
    {
        if (telegraph != null) Destroy(telegraph.gameObject);
    }

    static Sprite squareSprite, circleSprite;

    static Sprite SquareSprite()
    {
        if (squareSprite != null) return squareSprite;
        var tex = new Texture2D(4, 4) { filterMode = FilterMode.Point };
        var px = new Color[16];
        for (int i = 0; i < px.Length; i++) px[i] = Color.white;
        tex.SetPixels(px);
        tex.Apply();
        squareSprite = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
        return squareSprite;
    }

    static Sprite CircleSprite()
    {
        if (circleSprite != null) return circleSprite;
        const int n = 64;
        var tex = new Texture2D(n, n) { filterMode = FilterMode.Bilinear };
        var px = new Color[n * n];
        float r = n * 0.5f;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
                px[y * n + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(r - d));
            }
        tex.SetPixels(px);
        tex.Apply();
        circleSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
        return circleSprite;
    }

    protected override void OnDrawGizmosSelected()
    {
        base.OnDrawGizmosSelected();
        Vector3 c = transform.position;
        var col = GetComponent<Collider2D>();
        if (col != null) c = col.bounds.center;
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(c, engageRange);
        Gizmos.color = new Color(1f, 0.5f, 0f);
        Gizmos.DrawWireSphere(c, comboRange);
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(c, biteRange);
    }
}
