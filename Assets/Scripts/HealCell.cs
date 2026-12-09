using System.Collections;
using UnityEngine;

// 회복셀: 좌클릭 섭취 시 사라지며 체력 100(2칸) 회복. PC 접촉 판정 없음(섭취로만 상호작용)
// 섭취 대상은 PlayerController가 Monster 레이어에서 찾으므로 이 오브젝트도 Monster 레이어에 둘 것
[RequireComponent(typeof(Collider2D))]
public class HealCell : MonoBehaviour, IConsumable
{
    public float healAmount = 100f;

    [Tooltip("섭취하면 회복되는 분열 게이지 (보스 잔해 등). 0이면 체력만 회복")]
    public float fissionAmount = 0f;

    [Tooltip("DropTo로 떨어뜨릴 때 낙하 속도 (침식 거미균 회복 오브젝트 드랍 등)")]
    public float dropSpeed = 12f;

    bool dropping;
    TerrainBallistic flight;

    // 떨어지는(날아가는) 동안엔 먹을 수 없다
    public bool IsConsumable => !dropping && (flight == null || flight.Landed);

    // 포물선으로 튀어나와 중력을 받아 바닥에 내려앉는다. 벽·천장에 닿으면 튕겨서 벽 밖으로 나가지 않는다
    // (기획서 A12~A13 Fix (2): 침식 거미균 회복 오브젝트가 몸 중심에서 셀이 터져 나오듯)
    public void Launch(Vector2 velocity, float gravity)
    {
        StopAllCoroutines();
        dropping = false;
        Collider2D col = GetComponent<Collider2D>();
        float r = col != null ? Mathf.Min(col.bounds.extents.x, col.bounds.extents.y) : 0.25f;
        flight = TerrainBallistic.Launch(gameObject, velocity, gravity, r);
    }

    void Awake()
    {
        Collider2D col = GetComponent<Collider2D>();
        if (col != null) col.isTrigger = true;
    }

    public void OnConsumed(PlayerController consumer)
    {
        consumer.RestoreFromConsume(healAmount, fissionAmount);
    }

    // 지금 위치에서 landAt까지 떨어진다 (트리거 콜라이더라 물리로는 바닥에 못 서므로 직접 옮긴다)
    public void DropTo(Vector2 landAt)
    {
        StopAllCoroutines();
        StartCoroutine(DropRoutine(landAt));
    }

    IEnumerator DropRoutine(Vector2 landAt)
    {
        dropping = true;
        while (Vector2.Distance(transform.position, landAt) > 0.01f)
        {
            transform.position = Vector2.MoveTowards(transform.position, landAt, Mathf.Max(0.1f, dropSpeed) * Time.deltaTime);
            yield return null;
        }
        transform.position = landAt;
        dropping = false;
    }
}
