using UnityEngine;

// 일반비행균: 느린 속도로 체공하며 조우 시 추적, 근접 시 공중 돌진
public class FlyingGerm : MonsterBase
{
    // 추적 속도(chaseSpeed)는 MonsterBase로 옮겼다 (전 몬스터 공통 항목). 비행균은 체크와 상관없이 항상 그 값으로 추적한다.

    // 기획서 A12~A13 (3)의 거리 유지(Keep Distance 등)는 A12~A13 Fix에서 MonsterBase로 옮겼다 (전 몬스터 공통).
    // 필드 이름이 같아서 이미 배치된 비행균의 값은 그대로 남는다. 새로 붙이면 Reset에서 켜 준다.
    // ★ Keep Distance Range가 돌진 사거리(Dive Attack Range)보다 크면 돌진을 못 하니 같거나 작게 둘 것

    [Header("공중 돌진")]
    public float diveAttackRange = 3f; // 이 거리 이내면 돌진 시전
    public float diveSpeed = 8f;
    public float diveWindup = 0.3f;
    public float diveMaxDuration = 1f; // 모션 미완성 대비 안전장치 (추후 애니메이션 이벤트로 대체 가능)

    // Fix 문서 '일반비행균의 돌진 모션을 돌진 방향으로 재생되도록 수정'.
    // 좌우 반전(FaceDirection)만으로는 위/아래 대각선 돌진이 표현되지 않고, 방향별 클립도 아직 없다.
    // 클립이 나오기 전까지는 스프라이트를 돌진 방향으로 기울여서 방향을 보여준다 (PC 대시와 같은 방식).
    [Header("돌진 모션 방향")]
    [Tooltip("돌진하는 동안 스프라이트를 돌진 방향으로 기울인다. 방향별 돌진 클립이 생기면 꺼도 된다")]
    public bool rotateOnDive = true;
    [Range(0f, 90f)]
    [Tooltip("기울일 수 있는 최대 각도. 90이면 돌진 방향을 그대로 본다")]
    public float diveRotationMaxAngle = 70f;
    [Tooltip("스프라이트가 든 자식 오브젝트를 넣으면 그것만 돌린다. 비우면 본체를 돌린다(콜라이더도 같이 돈다)")]
    public Transform diveVisualRoot;

    [Header("바라보는 방향")]
    [Tooltip("PC와의 가로 거리가 이보다 가까우면 좌우를 바꾸지 않는다. " +
             "PC 바로 위/아래에서 x가 조금만 흔들려도 좌우가 계속 뒤집혀 엉뚱한 쪽을 보며 날아가던 문제 방지")]
    [Min(0f)] public float faceDeadZone = 0.3f;

    // 기획서 A12~A13 Fix (1) 비행균: 돌진 중 벽·바닥에 부딪혀도 정해진 시간만큼 돌진이 계속되던 문제
    [Header("돌진 중 지형 충돌")]
    [Tooltip("켜면 돌진 중 벽·바닥·천장 등 지형(PC·몬스터 제외)에 부딪히는 순간 돌진을 끊고 살짝 튕겨난 뒤 잠깐 멈춘다")]
    public bool stopDiveOnTerrainHit = true;
    [Tooltip("부딪힌 반대 방향으로 튕겨나는 속도")]
    [Min(0f)] public float diveBounceSpeed = 3f;
    [Tooltip("튕겨나는 시간(초)")]
    [Min(0f)] public float diveBounceTime = 0.15f;
    [Tooltip("튕겨난 뒤 제자리에 멈춰 있는 시간(초). 끝나면 행동 재개")]
    [Min(0f)] public float diveBouncePause = 0.5f;

    private Vector2 diveDir;
    private bool isDiving;

    // 컴포넌트를 처음 붙였을 때 — 비행균은 거리 유지가 원래 켜져 있었다
    void Reset()
    {
        keepDistance = true;
    }

    protected override void Update()
    {
        base.Update();

        if (animator == null || rb == null)
            return;

        bool isMoving =
            !IsDead &&
            !isAttacking &&
            rb.linearVelocity.sqrMagnitude > 0.01f;

        animator.SetBool("move", isMoving);
        animator.SetBool("isDiving", isDiving);
    }
    protected override void FaceDirection(float dirX)
    {
        if (Mathf.Abs(dirX) <= 0.01f)
            return;

        base.FaceDirection(dirX);

        if (spr != null)
            spr.flipX = dirX > 0f;
    }

    protected override void Awake()
    {
        base.Awake();
        avoidLedges = false; // 공중/벽면을 이동하므로 낭떠러지 감지 불필요
        if (rb != null) rb.gravityScale = 0f;
    }

    protected override void UpdateBehavior()
    {
        if (isAttacking) return;

        if (target != null && attackCooldownTimer <= 0f &&
            Vector2.Distance(transform.position, target.position) <= diveAttackRange)
        {
            TryStartAttack();
        }
    }

    protected override void TryStartAttack()
    {
        diveDir = ((Vector2)(target.position - transform.position)).normalized;
        // 거의 수직 돌진이면 좌우는 지금 보던 쪽을 유지한다 (아주 작은 x로 좌우가 뒤집히지 않게)
        if (Mathf.Abs(target.position.x - transform.position.x) > faceDeadZone * 0.5f)
            FaceDirection(diveDir.x); // 돌진 모션이 돌진 방향으로 재생되도록 (UpdateMovement는 공격 중 방향을 안 잡는다)
        ApplyDiveRotation(diveDir); // 위/아래 대각선까지 방향을 맞춘다
        isAttacking = true;
        isDiving = false;
        if (animator != null) animator.SetTrigger("Attack");

        if (!HasAnimatorController)
        {
            Invoke(nameof(StartDive), diveWindup);
            Invoke(nameof(StopAttack), diveWindup + diveMaxDuration);
        }
    }

    void StartDive()
    {
        if (!isAttacking || IsDead) return;
        isDiving = true;
        EnableHitbox();
    }

    protected override void UpdateMovement()
    {
        if (MovementSuppressed()) return;

        if (isAttacking)
        {
            if (isDiving && stopDiveOnTerrainHit &&
                CastBody(diveDir, diveSpeed * Time.fixedDeltaTime + 0.05f, false, out RaycastHit2D wall))
            {
                BounceOffTerrain(wall.normal);
                return;
            }
            rb.linearVelocity = isDiving ? diveDir * diveSpeed : Vector2.zero;
            return;
        }

        if (isRetreating)
        {
            RetreatFlying();
            return;
        }

        // 추격 제한: 원점에서 너무 멀어지면 복귀 (원점까지 다 돌아온 뒤 다시 추격)
        if (returningHome)
        {
            ReturnToOrigin();
            return;
        }
        if (IsBeyondLeash())
        {
            returningHome = true;
            ReturnToOrigin();
            return;
        }

        if (target != null)
        {
            Vector2 toTarget = target.position - transform.position;
            float dx = toTarget.x;

            if (KeepDistance2D(chaseSpeed, out Vector2 keepVel))
            {
                rb.linearVelocity = Steer(keepVel + SeparationPush() * chaseSpeed, false);
                if (Mathf.Abs(dx) > faceDeadZone) FaceDirection(dx);
                return;
            }

            // 추적 중 PC가 반대편으로 넘어가 이동 방향이 급전환되면 잠깐 멈췄다가 따라간다 (QA: 0.5초 내외)
            // 바로 위/아래에서 x가 살짝 흔들리는 것까지 '반대편으로 넘어감'으로 치면 멈칫+뒤돌기를 반복한다
            int hdir = dx > faceDeadZone ? 1 : (dx < -faceDeadZone ? -1 : 0);
            if (UpdateTurnPause(hdir))
            {
                rb.linearVelocity = Vector2.zero;
                if (Mathf.Abs(dx) > faceDeadZone) FaceDirection(dx);
                return;
            }

            rb.linearVelocity = Steer(toTarget.normalized * chaseSpeed + SeparationPush() * chaseSpeed, true);
            if (Mathf.Abs(dx) > faceDeadZone) FaceDirection(dx);
        }
        else
        {
            lastChaseDir = 0;
            hasWanderPoint = false;
            Patrol();
        }
    }

    // 돌진 중 지형에 부딪힘 — 돌진을 끊고 반대로 살짝 튕긴 뒤 잠깐 멈췄다가 행동 재개
    void BounceOffTerrain(Vector2 normal)
    {
        StopAttack();
        Vector2 back = normal.sqrMagnitude > 0.01f ? normal.normalized : -diveDir;
        rb.linearVelocity = back * diveBounceSpeed;
        knockbackTimer = diveBounceTime;                                   // 튕겨나는 동안은 AI가 속도를 덮어쓰지 않는다
        actionPauseTimer = Mathf.Max(actionPauseTimer, diveBounceTime + diveBouncePause); // 그 뒤 정지
    }

    // 몸이 이미 지형에 닿아 있는 경우(캐스트가 못 잡는 시작 겹침) 대비 — 실제 충돌로도 끊는다
    void OnCollisionEnter2D(Collision2D collision)
    {
        if (!isDiving || !stopDiveOnTerrainHit || IsDead) return;
        Collider2D c = collision.collider;
        if (c == null || c.isTrigger) return;
        if (c.GetComponentInParent<PlayerController>() != null || c.GetComponentInParent<MonsterBase>() != null) return;
        Vector2 n = collision.contactCount > 0 ? collision.GetContact(0).normal : -diveDir;
        BounceOffTerrain(n);
    }

    // 비행형은 중력이 없으므로 x/y 모두 원점 방향으로 복귀
    protected override void ReturnToOrigin()
    {
        Vector2 toOrigin = patrolOrigin - (Vector2)transform.position;
        if (toOrigin.magnitude <= 0.2f)
        {
            returningHome = false;
            rb.linearVelocity = Vector2.zero;
            return;
        }
        rb.linearVelocity = Steer(toOrigin.normalized * chaseSpeed, false);
        if (Mathf.Abs(toOrigin.x) > faceDeadZone) FaceDirection(toOrigin.x);
    }

    // 돌진 방향으로 기울이기 (좌우는 FaceDirection이 이미 처리했으므로 여기서는 위/아래 기울기만 만든다)
    //
    // ★ 기타 메모 '돌진 모션 방향이 이상하게 출력됨':
    //   예전엔 PC 대시와 똑같이 'flipX면 각도 반전'으로 계산했다. 그런데 비행균 그림은 원래 왼쪽을 보고 있어서
    //   flipX의 의미가 PC와 반대다(위 FaceDirection 참고: 오른쪽을 볼 때 flipX = true).
    //   그 결과 위로 돌진하면 머리가 아래로, 아래로 돌진하면 위로 기울었다.
    //   그림 방향과 상관없이 '지금 바라보는 쪽(facingDir)'으로 판단한다 — 오른쪽을 보면 반시계(+)가 머리 위쪽.
    void ApplyDiveRotation(Vector2 dir)
    {
        if (!rotateOnDive) return;
        Transform pivot = diveVisualRoot != null ? diveVisualRoot : transform;

        float tilt = Mathf.Atan2(dir.y, Mathf.Abs(dir.x)) * Mathf.Rad2Deg;
        tilt = Mathf.Clamp(tilt, -diveRotationMaxAngle, diveRotationMaxAngle);
        if (facingDir < 0) tilt = -tilt;

        pivot.localRotation = Quaternion.Euler(0f, 0f, tilt);
    }

    void ClearDiveRotation()
    {
        Transform pivot = diveVisualRoot != null ? diveVisualRoot : transform;
        pivot.localRotation = Quaternion.identity;
    }

    public override void StopAttack()
    {
        ClearDiveRotation();
        CancelInvoke(nameof(StartDive));
        CancelInvoke(nameof(StopAttack));
        isAttacking = false;
        isDiving = false;
        ShowTelegraph(false);
        DisableHitbox();
        attackCooldownTimer = attackCooldown; // 공격이 끝난 시점부터 쿨다운 시작
        actionPauseTimer = postAttackPause;   // 돌진 종료 후 잠깐 멈췄다가 움직이도록
    }
}
