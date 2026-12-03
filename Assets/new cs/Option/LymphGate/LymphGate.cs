using UnityEngine;

[RequireComponent(typeof(Collider2D))]
public class LymphGate : MonoBehaviour
{
    [Header("Gate Settings")]
    [SerializeField] private string gateId;

    [Header("Usage Hint")]
    [SerializeField] private Sprite usageHintSprite;
    [SerializeField] private float hintShowRange = 3f;
    [SerializeField]
    private Vector3 hintOffset =
        new Vector3(0f, 1.5f, 0f);
    [SerializeField] private float hintScale = 0.5f;

    private Collider2D interactionCollider;

    public string GateId => gateId;
    public string SceneName => gameObject.scene.name;

    private void Awake()
    {
        interactionCollider = GetComponent<Collider2D>();
        interactionCollider.isTrigger = true;

        BuildHint();
    }

    private void Update()
    {
        if (PauseMenu.IsPaused || PauseMenu.IsMapOpen)
            return;

        if (PlayerInputLock.IsLocked ||
            SceneEntryPoint.EntrySequenceActive)
            return;

        if (!Input.GetKeyDown(KeyCode.E))
            return;

        PlayerManager manager = PlayerManager.Instance;

        if (manager == null ||
            manager.allPlayers.Count == 0)
            return;

        PlayerController main = manager.allPlayers[0];

        if (main == null || manager.currentPlayer != main)
            return;

        if (!IsInRange(main))
            return;

        if (string.IsNullOrWhiteSpace(gateId))
        {
            Debug.LogWarning("림프 게이트 ID가 비어 있습니다.");
            return;
        }

        PauseMenu.OpenLymphGateMap(this);
    }

    private bool IsInRange(PlayerController player)
    {
        foreach (Collider2D body in
                 player.GetComponentsInChildren<Collider2D>())
        {
            if (body.enabled &&
                !body.isTrigger &&
                interactionCollider.Distance(body).isOverlapped)
            {
                return true;
            }
        }

        return false;
    }

    private void BuildHint()
    {
        if (usageHintSprite == null)
            return;

        GameObject go = new GameObject("UsageHint");

        go.transform.SetParent(transform, false);
        go.transform.localScale = Vector3.one * hintScale;

        SpriteRenderer hintSpr =
            go.AddComponent<SpriteRenderer>();

        hintSpr.sprite = usageHintSprite;

        WorldTooltip hint =
            go.AddComponent<WorldTooltip>();

        hint.showMode = WorldTooltip.ShowMode.PlayerNear;
        hint.showRange = hintShowRange;
        hint.followTarget = transform;
        hint.offset = hintOffset;
    }
}