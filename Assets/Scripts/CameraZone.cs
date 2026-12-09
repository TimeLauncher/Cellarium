using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;

// 카메라 구역 (기획서 A14 '카메라 연출 추가').
// 이 오브젝트의 트리거 박스(구역) 안에 '조종 중인' 화이트셀이 들어오면 카메라가 아래처럼 바뀌고, 나가면 원래대로 돌아온다.
//   ① Confine To      : 카메라가 비출 수 있는 범위를 이 콜라이더로 바꾼다.
//                       → 통로 구역의 범위를 통로까지만 잡아 두면, 보스방에 직접 들어가기 전엔 보스방이 화면에 안 보인다.
//   ② Lock Camera     : 화이트셀이 움직여도 카메라를 Lock Point(비우면 구역 가운데)에 고정한다.
//   ③ Ortho Size      : 화면 크기(확대/축소). 0이면 그대로. 기본 카메라는 9 — 크게 하면 넓게(축소), 작게 하면 좁게(확대)
//   ④ Damping         : 이 구역 안에서만 카메라 추적 속도(좌우 X / 상하 Y, 클수록 느리게 따라옴). 음수면 그대로
// 구역끼리 겹치면 Priority가 높은 쪽이 이긴다.
//
// 배치법: 빈 오브젝트 + BoxCollider2D(Is Trigger)로 구역 크기를 잡고 이 컴포넌트를 붙인다.
//         범위 제한을 쓸 거면 PolygonCollider2D(또는 BoxCollider2D, Is Trigger)를 따로 만들어 Confine To에 넣는다.
// ※ 기본 추적 속도는 각 씬 CinemachineCamera > Position Composer > Damping (X 좌우 / Y 상하, 현재 1/1)에서 바꾼다.
[RequireComponent(typeof(Collider2D))]
public class CameraZone : MonoBehaviour
{
    [Tooltip("구역끼리 겹칠 때 높은 쪽이 적용된다")]
    public int priority = 0;

    [Header("① 비추는 범위 제한")]
    [Tooltip("구역 안에 있는 동안 카메라가 이 콜라이더 밖을 비추지 않는다 (PolygonCollider2D/BoxCollider2D, Is Trigger). 비우면 씬 기본 범위")]
    public Collider2D confineTo;

    [Header("② 카메라 고정")]
    public bool lockCamera = false;
    [Tooltip("고정할 위치. 비우면 구역 가운데")]
    public Transform lockPoint;

    [Header("③ 화면 크기 (확대/축소)")]
    [Tooltip("0이면 그대로. 기본 9 — 크면 넓게 보이고(축소) 작으면 좁게 보인다(확대)")]
    [Min(0f)] public float orthoSize = 0f;

    [Header("④ 추적 속도")]
    [Tooltip("이 구역 안에서의 추적 지연 (X 좌우 / Y 상하). 클수록 천천히 따라온다. 음수면 씬 기본값 그대로")]
    public Vector2 damping = new Vector2(-1f, -1f);

    [Header("전환")]
    [Tooltip("구역에 들어가고 나올 때 카메라가 바뀌는 시간(초)")]
    [Min(0f)] public float blendTime = 0.6f;

    static readonly List<CameraZone> zones = new List<CameraZone>();
    static readonly Dictionary<CinemachineConfiner2D, Collider2D> originalShapes = new Dictionary<CinemachineConfiner2D, Collider2D>();
    static CameraZone current;
    static int resolvedFrame = -1;

    Collider2D area;
    CinemachineCamera zoneCam;
    CinemachinePositionComposer zoneComposer;
    CinemachineConfiner2D zoneConfiner;

    bool NeedsOwnCamera => lockCamera || orthoSize > 0f || damping.x >= 0f || damping.y >= 0f;

    void Awake()
    {
        area = GetComponent<Collider2D>();
        area.isTrigger = true;
    }

    void OnEnable() => zones.Add(this);

    void OnDisable()
    {
        zones.Remove(this);
        if (current == this) Switch(null, blendTime);
        if (zoneCam != null) zoneCam.enabled = false;
    }

    void LateUpdate()
    {
        if (resolvedFrame == Time.frameCount) { if (current == this) TickZoneCamera(); return; }
        resolvedFrame = Time.frameCount;

        Transform pc = ControlledPlayer();
        CameraZone best = null;
        if (pc != null)
            foreach (var z in zones)
                if (z != null && z.area != null && z.area.enabled && z.area.OverlapPoint(pc.position) && (best == null || z.priority > best.priority))
                    best = z;

        if (best != current) Switch(best, best != null ? best.blendTime : (current != null ? current.blendTime : 0.6f));
        if (current != null) current.TickZoneCamera();
    }

    static Transform ControlledPlayer()
    {
        if (PlayerManager.Instance != null && PlayerManager.Instance.currentPlayer != null)
            return PlayerManager.Instance.currentPlayer.transform;
        var pc = Object.FindFirstObjectByType<PlayerController>();
        return pc != null ? pc.transform : null;
    }

    static void Switch(CameraZone next, float blend)
    {
        CameraZone prev = current;
        current = next;

        foreach (var brain in Object.FindObjectsByType<CinemachineBrain>(FindObjectsSortMode.None))
            brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, blend);

        // ① 범위: 씬 카메라들의 Confiner 경계를 바꾼다 (원래 경계는 처음 바꿀 때 기억해 둔다)
        foreach (var conf in Object.FindObjectsByType<CinemachineConfiner2D>(FindObjectsSortMode.None))
        {
            if (prev != null && conf == prev.zoneConfiner) continue;
            if (next != null && conf == next.zoneConfiner) continue;
            if (!originalShapes.ContainsKey(conf)) originalShapes[conf] = conf.BoundingShape2D;
            Collider2D shape = next != null && next.confineTo != null ? next.confineTo : originalShapes[conf];
            if (conf.BoundingShape2D != shape)
            {
                conf.BoundingShape2D = shape;
                conf.InvalidateBoundingShapeCache();
            }
        }

        // ②③④: 구역 전용 카메라를 켠다 (우선순위가 높아 시네머신이 자동으로 넘어간다)
        if (prev != null && prev.zoneCam != null) prev.zoneCam.enabled = false;
        if (next != null && next.NeedsOwnCamera) next.EnableZoneCamera();
    }

    static CinemachineCamera MainCamera(CinemachineCamera except)
    {
        CinemachineCamera best = null;
        foreach (var c in Object.FindObjectsByType<CinemachineCamera>(FindObjectsSortMode.None))
        {
            if (c == except || c.GetComponentInParent<CameraZone>() != null) continue;
            if (best == null || c.Priority.Value > best.Priority.Value) best = c;
        }
        return best;
    }

    void EnableZoneCamera()
    {
        CinemachineCamera main = MainCamera(zoneCam);
        if (zoneCam == null)
        {
            var go = new GameObject("ZoneCamera");
            go.transform.SetParent(transform, false);
            zoneCam = go.AddComponent<CinemachineCamera>();
            zoneComposer = go.AddComponent<CinemachinePositionComposer>();
            zoneConfiner = go.AddComponent<CinemachineConfiner2D>();
            go.AddComponent<CameraShake>();
        }

        zoneCam.Priority = 1000 + priority;
        if (main != null)
        {
            zoneCam.Lens = main.Lens;
            var mc = main.GetComponent<CinemachinePositionComposer>();
            if (mc != null)
            {
                zoneComposer.Composition = mc.Composition;
                zoneComposer.Damping = mc.Damping;
                zoneComposer.TargetOffset = mc.TargetOffset;
                zoneComposer.CameraDistance = mc.CameraDistance;
            }
        }
        var lens = zoneCam.Lens;
        if (orthoSize > 0f) lens.OrthographicSize = orthoSize;
        zoneCam.Lens = lens;

        Vector3 d = zoneComposer.Damping;
        if (damping.x >= 0f) d.x = damping.x;
        if (damping.y >= 0f) d.y = damping.y;
        zoneComposer.Damping = d;

        // 범위: 이 구역의 Confine To, 없으면 씬 기본 범위
        Collider2D shape = confineTo;
        if (shape == null && main != null)
        {
            var mconf = main.GetComponent<CinemachineConfiner2D>();
            if (mconf != null) shape = originalShapes.TryGetValue(mconf, out var o) ? o : mconf.BoundingShape2D;
        }
        zoneConfiner.BoundingShape2D = shape;
        zoneConfiner.enabled = shape != null && !lockCamera;
        zoneConfiner.InvalidateBoundingShapeCache();

        float z = main != null ? main.transform.position.z : -10f;
        if (lockCamera)
        {
            zoneComposer.enabled = false;
            zoneCam.Follow = null;
            Vector3 p = lockPoint != null ? lockPoint.position : area.bounds.center;
            zoneCam.transform.position = new Vector3(p.x, p.y, z);
        }
        else
        {
            zoneComposer.enabled = true;
            zoneCam.Follow = ControlledPlayer();
            if (main != null) zoneCam.transform.position = main.transform.position; // 지금 화면에서 자연스럽게 이어지게
        }
        zoneCam.enabled = true;
    }

    // 분열체로 조종을 바꾸면 따라가는 대상도 바꾼다
    void TickZoneCamera()
    {
        if (zoneCam == null || !zoneCam.enabled || lockCamera) return;
        Transform pc = ControlledPlayer();
        if (zoneCam.Follow != pc) zoneCam.Follow = pc;
    }

    void OnDrawGizmos()
    {
        var c = GetComponent<Collider2D>();
        if (c == null) return;
        Gizmos.color = new Color(0.3f, 0.8f, 1f, 0.6f);
        Gizmos.DrawWireCube(c.bounds.center, c.bounds.size);
        if (lockCamera)
        {
            Vector3 p = lockPoint != null ? lockPoint.position : c.bounds.center;
            float h = orthoSize > 0f ? orthoSize : 9f;
            Gizmos.color = new Color(1f, 0.85f, 0.2f, 0.8f);
            Gizmos.DrawWireCube(p, new Vector3(h * 2f * 16f / 9f, h * 2f, 0f));
        }
    }
}
