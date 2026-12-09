using UnityEngine;

// 열쇠 아이템 (보스 보상 등) — 기획서 A14: 보스 처치 시 '엔카의 갑각(가칭)' 드랍.
// 아직 아이템 시스템이 없어서 '획득했다'는 기록만 남긴다 (WorldCategory.Pickup, "item:" + itemId → 세이브 파일에 같이 저장된다).
// 나중에 강화·스킬트리 등에서 KeyItemPickup.Has("EncarCarapace")로 확인하면 된다.
// 다크셀 조각처럼 '섭취(좌클릭)'로 얻는다. 섭취 대상은 PlayerController가 Monster 레이어에서 찾으므로 Create가 Monster 레이어에 둔다.
[RequireComponent(typeof(Collider2D))]
public class KeyItemPickup : MonoBehaviour, IConsumable
{
    [Tooltip("아이템 식별자 (영문). 획득 기록 키가 된다")]
    public string itemId = "EncarCarapace";
    [Tooltip("표시용 이름")]
    public string displayName = "엔카의 갑각";

    TerrainBallistic flight;

    public bool IsConsumable => flight == null || flight.Landed;

    public static string KeyOf(string itemId) => "item:" + itemId;
    public static bool Has(string itemId) => WorldState.Has(WorldCategory.Pickup, KeyOf(itemId));

    void Awake()
    {
        Collider2D col = GetComponent<Collider2D>();
        if (col != null) col.isTrigger = true;
    }

    public void OnConsumed(PlayerController consumer)
    {
        if (!string.IsNullOrEmpty(itemId)) WorldState.Record(WorldCategory.Pickup, KeyOf(itemId));
        Debug.Log($"아이템 획득: {displayName} ({itemId})");
    }

    // prefab이 비면 동그라미로 임시 생성한다
    public static KeyItemPickup Create(Vector2 position, string itemId, string displayName, GameObject prefab,
                                       SpriteRenderer sortingRef, Color fallbackColor, Sprite fallbackSprite)
    {
        GameObject go;
        if (prefab != null)
        {
            go = Instantiate(prefab, position, Quaternion.identity);
        }
        else
        {
            go = new GameObject("KeyItem_" + itemId);
            go.transform.position = position;
            go.transform.localScale = Vector3.one * 0.9f;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = fallbackSprite;
            sr.color = fallbackColor;
            if (sortingRef != null) { sr.sortingLayerID = sortingRef.sortingLayerID; sr.sortingOrder = sortingRef.sortingOrder + 1; }
            go.AddComponent<CircleCollider2D>().radius = 0.5f;
        }

        int monster = LayerMask.NameToLayer("Monster");
        if (monster >= 0) go.layer = monster;
        if (go.GetComponent<Collider2D>() == null) go.AddComponent<CircleCollider2D>().radius = 0.5f;

        var item = go.GetComponent<KeyItemPickup>();
        if (item == null) item = go.AddComponent<KeyItemPickup>();
        item.itemId = itemId;
        item.displayName = displayName;

        if (go.GetComponent<ConsumeIndicator>() == null) go.AddComponent<ConsumeIndicator>();
        return item;
    }

    public void FallToGround(float gravity = 25f)
    {
        var col = GetComponent<Collider2D>();
        float r = col != null ? Mathf.Min(col.bounds.extents.x, col.bounds.extents.y) : 0.25f;
        flight = TerrainBallistic.Launch(gameObject, Vector2.zero, gravity, r);
    }
}
