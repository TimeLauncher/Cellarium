using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

// 구역(씬) 사이를 잇는 문/통로.
// 기존 ScenePortal과 달리 '도착 지점'을 지정할 수 있다 —
// 그냥 씬만 로드하면 플레이어는 그 씬에 배치된 원래 자리에서 시작하므로,
// A01↔A02처럼 양방향으로 오가는 문에는 도착 지점 지정이 반드시 필요하다.
//
// 사용법
//   1) 빈 게임오브젝트 + Collider2D(Is Trigger ✓)에 이 스크립트를 붙인다
//   2) Target Scene에 이동할 씬 이름 (Build Settings에 등록된 이름과 정확히 일치)
//   3) Target Entry Id에 도착할 SceneEntryPoint의 Entry Id
//   4) 도착 씬에 SceneEntryPoint를 만들고 같은 Entry Id를 넣는다
[RequireComponent(typeof(Collider2D))]
public class AreaPortal : MonoBehaviour
{
    [Header("이동할 곳")]
    [Tooltip("Build Settings에 등록된 씬 이름과 정확히 같아야 한다")]
    public string targetScene;
    [Tooltip("도착 씬의 SceneEntryPoint와 맞출 id. 비우면 그 씬에 배치된 원래 자리에서 시작한다")]
    public string targetEntryId = "";

    [Header("발동 방식")]
    [Tooltip("켜면 범위 안에서 E키를 눌러야 이동. 끄면 닿는 즉시 이동")]
    public bool requireKeyPress = false;
    public KeyCode interactKey = KeyCode.E;

    [Header("연출")]
    [Tooltip("켜면 화면이 검게 어두워진 뒤 씬을 로드한다. 새 씬에서 다시 밝아지는 건 " +
             "ScreenFadeManager가 sceneLoaded에서 자동 처리하므로 여기선 어둡게만 하면 된다. " +
             "씬에 ScreenFadeManager가 없으면 이 값과 무관하게 즉시 이동한다")]
    public bool fadeOnTransition = true;

    // A12~A13 Fix '분열체의 씬 이동 기능 제거': 분열체는 씬 이동 영역에 들어갈 수 없다.
    //   통로 영역에 분열체만 막는 방벽을 세운다 — 분열체를 조종해 다가가면 페이드 인으로 나타나 통과를 막고,
    //   멀어지면 페이드 아웃으로 사라진다. 본체는 방벽과 충돌하지 않는다.
    [Header("분열체 차단 방벽")]
    [Tooltip("켜면 분열체는 이 통로로 씬을 이동할 수 없고, 통로 영역에 분열체만 막는 방벽이 생긴다")]
    public bool blockClones = true;
    [Tooltip("조종 중인 분열체가 이 거리(타일) 안에 오면 방벽이 보인다")]
    [Min(0f)] public float barrierShowDistance = 3f;
    [Tooltip("방벽이 나타나고 사라지는 시간(초)")]
    [Min(0.01f)] public float barrierFadeTime = 0.25f;
    public Color barrierColor = new Color(0.6f, 0.85f, 1f, 0.45f);

    private bool triggered;
    private bool playerInRange;

    BoxCollider2D barrierCol;
    SpriteRenderer barrierView;
    float barrierAlpha;
    readonly System.Collections.Generic.HashSet<Collider2D> barrierIgnored = new System.Collections.Generic.HashSet<Collider2D>();

    static bool IsClone(Collider2D c)
    {
        PlayerController pc = c.GetComponentInParent<PlayerController>();
        return pc != null && pc.isClone;
    }

    void Awake()
    {
        Collider2D col = GetComponent<Collider2D>();
        if (col != null && !col.isTrigger)
        {
            col.isTrigger = true;
            Debug.LogWarning($"[{name}] Collider2D를 Is Trigger로 바꿨습니다. 통로는 트리거여야 합니다.", this);
        }
        if (blockClones && col != null) CreateBarrier(col);
    }

    void CreateBarrier(Collider2D area)
    {
        var go = new GameObject("CloneBarrier");
        go.layer = gameObject.layer;
        go.transform.SetParent(transform, false);
        // 통로 콜라이더 범위 그대로 (월드 기준 → 로컬로)
        Bounds b = area.bounds;
        go.transform.position = b.center;
        Vector3 ls = transform.lossyScale;
        barrierCol = go.AddComponent<BoxCollider2D>();
        barrierCol.size = new Vector2(b.size.x / Mathf.Max(0.0001f, Mathf.Abs(ls.x)), b.size.y / Mathf.Max(0.0001f, Mathf.Abs(ls.y)));

        barrierView = go.AddComponent<SpriteRenderer>();
        var tex = new Texture2D(1, 1);
        tex.SetPixel(0, 0, Color.white);
        tex.Apply();
        barrierView.sprite = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
        barrierView.drawMode = SpriteDrawMode.Sliced;
        barrierView.size = barrierCol.size;
        barrierView.sortingOrder = 50;
        SetBarrierAlpha(0f);
    }

    void SetBarrierAlpha(float a)
    {
        barrierAlpha = a;
        if (barrierView == null) return;
        Color c = barrierColor;
        c.a = barrierColor.a * a;
        barrierView.color = c;
        barrierView.enabled = a > 0.001f;
    }

    // 본체와는 충돌하지 않게 하고, 조종 중인 분열체가 가까우면 방벽을 보인다
    void UpdateBarrier()
    {
        if (barrierCol == null) return;
        PlayerManager m = PlayerManager.Instance;
        bool show = false;
        if (m != null)
        {
            foreach (var p in m.allPlayers)
            {
                if (p == null) continue;
                if (!p.isClone)
                {
                    foreach (var c in p.GetComponentsInChildren<Collider2D>())
                        if (c != null && barrierIgnored.Add(c)) Physics2D.IgnoreCollision(barrierCol, c, true);
                    continue;
                }
                if (p == m.currentPlayer &&
                    Vector2.Distance(barrierCol.ClosestPoint(p.transform.position), p.transform.position) <= barrierShowDistance)
                    show = true;
            }
        }
        float target = show ? 1f : 0f;
        if (!Mathf.Approximately(barrierAlpha, target))
            SetBarrierAlpha(Mathf.MoveTowards(barrierAlpha, target, Time.deltaTime / barrierFadeTime));
    }

    void Update()
    {
        UpdateBarrier();
        if (!requireKeyPress || !playerInRange || triggered) return;
        if (SceneEntryPoint.EntrySequenceActive) return;
        if (PlayerInputLock.IsLocked) return;
        if (Input.GetKeyDown(interactKey)) Go();
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (other.GetComponentInParent<PlayerController>() == null) return;
        if (IsClone(other)) return; // 분열체는 씬을 이동하지 않는다
        playerInRange = true;

        // ★ 입장 연출 중엔 발동시키지 않는다. 걸어 나오는 시작 지점이 문 안쪽이라
        //   그대로 두면 도착하자마자 이 트리거를 밟아 왔던 씬으로 도로 튕긴다.
        if (SceneEntryPoint.EntrySequenceActive) return;

        // ★ 연출로 조작이 잠긴 동안(EventTriggerZone의 '끌려가는 연출' 등)에도 발동하지 않는다.
        //   A03에서 백혈구 병사가 플레이어를 A06 쪽으로 끌고 가는데, 그 목표 지점 근처에
        //   A06으로 가는 문이 있다. 막아두지 않으면 연출이 정한 LoadScene 대신 이 문이 먼저
        //   발동해서, 연출이 중간에 잘린 채 씬이 넘어간다.
        if (PlayerInputLock.IsLocked) return;

        if (!requireKeyPress) Go();
    }

    void OnTriggerExit2D(Collider2D other)
    {
        if (other.GetComponentInParent<PlayerController>() != null && !IsClone(other)) playerInRange = false;
    }

    void Go()
    {
        if (triggered) return;

        if (string.IsNullOrEmpty(targetScene))
        {
            Debug.LogError($"[{name}] Target Scene이 비어 있습니다.", this);
            return;
        }

        triggered = true;

        // 도착 지점 예약. 도착 씬의 SceneEntryPoint가 이 id를 보고 플레이어를 옮긴다.
        if (!string.IsNullOrEmpty(targetEntryId))
            SceneEntryPoint.RequestEntry(targetEntryId);
        else
            SceneEntryPoint.ClearEntry(); // 이전 예약이 남아 엉뚱한 곳으로 가지 않게

        Debug.Log($"[{name}] 씬 이동: {targetScene} (도착 지점: {(string.IsNullOrEmpty(targetEntryId) ? "지정 없음" : targetEntryId)})");

        if (fadeOnTransition && ScreenFadeManager.Instance != null)
            StartCoroutine(FadeThenLoad());
        else
            SceneManager.LoadScene(targetScene);
    }

    // 검게 어두워진 뒤 로드. 밝아지는 쪽은 ScreenFadeManager가 sceneLoaded에서 알아서 한다.
    IEnumerator FadeThenLoad()
    {
        yield return ScreenFadeManager.Instance.FadeOut();
        SceneManager.LoadScene(targetScene);
    }

    void OnDrawGizmos()
    {
        Collider2D c = GetComponent<Collider2D>();
        if (c == null) return;
        Gizmos.color = new Color(0.4f, 0.7f, 1f, 0.9f);
        Gizmos.DrawWireCube(c.bounds.center, c.bounds.size);
    }
}
