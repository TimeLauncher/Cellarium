using UnityEngine;

// 다크셀 조각 — 침식 거미균 등 준보스를 처치하면 사망 위치에 생긴다 (기획서 A12~A13 Fix (2)).
// 닿아서 줍는 셀과 달리 '섭취(좌클릭)'로만 얻는다. 섭취하면 다크셀 재화가 오른다.
// (DarkCellResidue는 분열 능력을 해금하는 다른 물건이다)
// 섭취 대상은 PlayerController가 Monster 레이어에서 찾으므로 Create가 Monster 레이어에 둔다.
[RequireComponent(typeof(Collider2D))]
public class DarkCellFragment : MonoBehaviour, IConsumable
{
    public int amount = 1;

    [Tooltip("섭취 기록용 식별자. 비우면 기록하지 않는다 (만든 쪽이 넣어 준다)")]
    public string persistentId = "";

    TerrainBallistic flight;

    // 떨어지는 동안엔 먹을 수 없다
    public bool IsConsumable => flight == null || flight.Landed;

    void Awake()
    {
        Collider2D col = GetComponent<Collider2D>();
        if (col != null) col.isTrigger = true;
    }

    public void OnConsumed(PlayerController consumer)
    {
        if (PlayerManager.Instance != null) PlayerManager.Instance.AddDarkCell(amount);
        // 재화처럼 세이브 시점으로 되돌아가야 하므로 Pickup 카테고리에 남긴다 (먹고 죽으면 조각도 다시 나온다)
        if (!string.IsNullOrEmpty(persistentId)) WorldState.Record(WorldCategory.Pickup, persistentId);
        Debug.Log($"다크셀 조각 섭취: +{amount}");
    }

    // 조각 생성. prefab이 비면 보라색 동그라미로 임시 생성한다
    public static DarkCellFragment Create(Vector2 position, int amount, GameObject prefab, SpriteRenderer sortingRef,
                                          Color fallbackColor, Sprite fallbackSprite, string id)
    {
        GameObject go;
        if (prefab != null)
        {
            go = Instantiate(prefab, position, Quaternion.identity);
        }
        else
        {
            go = new GameObject("DarkCellFragment");
            go.transform.position = position;
            go.transform.localScale = Vector3.one * 0.6f;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = fallbackSprite;
            sr.color = fallbackColor;
            if (sortingRef != null) { sr.sortingLayerID = sortingRef.sortingLayerID; sr.sortingOrder = sortingRef.sortingOrder + 1; }
            go.AddComponent<CircleCollider2D>().radius = 0.5f;
        }

        int monster = LayerMask.NameToLayer("Monster");
        if (monster >= 0) go.layer = monster;
        if (go.GetComponent<Collider2D>() == null) go.AddComponent<CircleCollider2D>().radius = 0.5f;

        var frag = go.GetComponent<DarkCellFragment>();
        if (frag == null) frag = go.AddComponent<DarkCellFragment>();
        frag.amount = amount;
        frag.persistentId = id ?? "";

        // 섭취 사정거리 원·커서 링 (IConsumable을 먼저 붙인 뒤에 붙여야 주인을 찾는다)
        if (go.GetComponent<ConsumeIndicator>() == null) go.AddComponent<ConsumeIndicator>();
        return frag;
    }

    // 바닥까지 떨어뜨린다 (공중·벽에서 죽었을 때)
    public void FallToGround(float gravity = 25f)
    {
        var col = GetComponent<Collider2D>();
        float r = col != null ? Mathf.Min(col.bounds.extents.x, col.bounds.extents.y) : 0.25f;
        flight = TerrainBallistic.Launch(gameObject, Vector2.zero, gravity, r);
    }
}
