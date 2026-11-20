using UnityEngine;

// 트리거 콜라이더 오브젝트(회복셀·다크셀 조각 등)를 포물선으로 날려 지형에 부딪히게 하는 간단한 이동기.
// 트리거는 물리로 바닥에 설 수 없어서 직접 옮긴다. 몸 크기만 한 원을 쏴서
//   - 바닥(위를 보는 면)에 닿으면 그 자리에 멈춘다
//   - 벽·천장에 닿으면 그 면에서 살짝 튕겨 나온다 → 벽 바깥(맵 밖)으로 빠져나가지 않는다
// 몬스터·PC·트리거는 지형으로 치지 않는다 (MonsterBase.CastSurface와 같은 기준).
public class TerrainBallistic : MonoBehaviour
{
    public Vector2 velocity;
    public float gravity = 25f;
    public float radius = 0.25f;
    [Tooltip("벽·천장에 부딪혔을 때 남기는 속도 비율")]
    public float bounce = 0.3f;
    [Tooltip("이 시간(초)이 지나도 못 내려앉으면 그 자리에 멈춘다 (구멍으로 빠지는 경우 등 안전장치)")]
    public float maxFlightTime = 6f;

    public bool Landed { get; private set; }
    public System.Action onLanded;

    float flightTime;

    public static TerrainBallistic Launch(GameObject go, Vector2 velocity, float gravity, float radius)
    {
        var b = go.GetComponent<TerrainBallistic>();
        if (b == null) b = go.AddComponent<TerrainBallistic>();
        b.velocity = velocity;
        b.gravity = gravity;
        b.radius = Mathf.Max(0.01f, radius);
        b.Landed = false;
        b.flightTime = 0f;
        b.enabled = true;
        return b;
    }

    void Update()
    {
        if (Landed) return;
        float dt = Time.deltaTime;
        flightTime += dt;
        if (flightTime >= maxFlightTime) { Land(); return; }

        velocity.y -= gravity * dt;
        Vector2 step = velocity * dt;
        float len = step.magnitude;
        if (len < 0.00001f) return;

        Vector2 pos = transform.position;
        if (CastTerrain(pos, step / len, len, out RaycastHit2D hit))
        {
            if (hit.normal.y > 0.6f)
            {
                transform.position = hit.centroid + hit.normal * 0.01f;
                Land();
                return;
            }
            transform.position = hit.centroid + hit.normal * 0.02f;
            velocity = Vector2.Reflect(velocity, hit.normal) * bounce;
            return;
        }
        transform.position = pos + step;
    }

    void Land()
    {
        Landed = true;
        velocity = Vector2.zero;
        onLanded?.Invoke();
        enabled = false;
    }

    bool CastTerrain(Vector2 origin, Vector2 dir, float dist, out RaycastHit2D result)
    {
        result = default;
        float best = float.MaxValue;
        bool found = false;
        foreach (var h in Physics2D.CircleCastAll(origin, radius, dir, dist))
        {
            Collider2D c = h.collider;
            if (c == null || c.isTrigger) continue;
            if (c.transform == transform || c.transform.IsChildOf(transform)) continue;
            if (c.GetComponentInParent<MonsterBase>() != null) continue;
            if (c.GetComponentInParent<PlayerController>() != null) continue;
            if (h.fraction <= 0f) continue; // 시작부터 겹친 면은 무시 (빠져나갈 수 있게)
            if (h.distance < best) { best = h.distance; result = h; found = true; }
        }
        return found;
    }
}
