using System.Reflection;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

// A14 보스방(엔카) 배치 생성기 — 기획서 Cellarium_A14_Boss p5 '심장 지역 보스방 맵 기믹' 그림 그대로.
// Heart A14 씬(타일맵 + 기획 이미지만 있던 씬)에 아래를 넣는다. 다시 돌리면 이전에 만든 것을 지우고 새로 만든다.
//   · outline 타일맵에 지형 판정 (A01과 같은 방식: Ground 레이어 + TilemapCollider2D + CompositeCollider2D + Static Rigidbody2D)
//   · 카메라/이벤트시스템/로더/화면 페이드 기본 세트 (A01에서 복사, 카메라 경계는 A14의 camera line)
//   · 진입 지점 (왼쪽 통로) — 에디터에서 A14만 열고 Play하면 여기서 시작
//   · 엔카 + 보스방 관리자 + 좌/우 혈류·상단 구역(수축 조직 바닥·분열 회복 영역·신경 다발·낙하 혈전) + 추적 해제 영역 + 심장 코어 자리
// 좌표는 타일 단위 월드 좌표 (바닥 윗면 y=-30, 보스방 안쪽 x=-25~25, 상단 천장 y=-12).
// 메뉴: Cellarium > A14 보스방 배치
public static class EncarBossRoomBuilder
{
    const string ScenePath = "Assets/Scenes/Heart A14.unity";
    const string BaseSetScene = "Assets/Scenes/Heart A01.unity";
    const string SquarePath = "Packages/com.unity.2d.sprite/Editor/ObjectMenuCreation/DefaultAssets/Textures/v2/Square.png";
    const string RootName = "== A14 BOSS ROOM ==";
    static readonly string[] BaseSet = { "CinemachineCamera", "EventSystem", "Loader", "screenFade" };

    const float FloorY = -30f;

    static Sprite square;

    [MenuItem("Cellarium/A14 보스방 배치")]
    public static void Build()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        square = AssetDatabase.LoadAssetAtPath<Sprite>(SquarePath);
        if (square == null) Debug.LogWarning("[A14] 사각형 스프라이트를 못 찾음");

        foreach (var go in scene.GetRootGameObjects())
            if (go.name == RootName) Object.DestroyImmediate(go);

        SetupTerrain(scene);
        CopyBaseSet(scene);

        var root = new GameObject(RootName);
        SceneManager.MoveGameObjectToScene(root, scene);

        Entry(root, "SceneEntryPoint_A14_Left", new Vector2(-40f, FloorY + 1f));

        EncarBoss boss = BuildBoss(root);
        var room = new GameObject("EV_EncarBossRoom").AddComponent<EncarBossRoom>();
        room.transform.SetParent(root.transform, false);
        room.boss = boss;
        room.left = BuildSide(root, -1, "Left");
        room.right = BuildSide(root, +1, "Right");

        boss.upperAreas = new Collider2D[]
        {
            UpperArea(root, "EV_UpperArea_Left", -1),
            UpperArea(root, "EV_UpperArea_Right", +1),
        };

        // 처치 후 생기는 심장 코어 자리 (기획서상 연출은 아직 제외 — 켜지기만 한다)
        var core = Block(root, "OBJ_HeartCore (처치 후)", new Vector2(0f, -22.5f), new Vector2(12f, 11f), new Color(1f, 0.45f, 0.45f, 0.55f), null, 5);
        Object.DestroyImmediate(core.GetComponent<BoxCollider2D>());
        room.enableOnDefeat = new[] { core };

        Label(root, "A14 Boss Room (Encar) - builder: Cellarium > A14 보스방 배치", new Vector2(0f, -10f));
        BuildCameraZones(root);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[A14] 보스방 배치 완료");
    }

    // ── 지형 ──────────────────────────────────────────────

    static void SetupTerrain(Scene scene)
    {
        GameObject outline = null;
        foreach (var tm in Object.FindObjectsByType<Tilemap>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (tm.gameObject.scene == scene && tm.name == "outline") outline = tm.gameObject;
        if (outline == null) { Debug.LogError("[A14] outline 타일맵을 못 찾음"); return; }

        outline.layer = LayerMask.NameToLayer("Ground");
        // (에디터에서 GetComponent가 '가짜 null'을 돌려줄 수 있어 ?? 대신 TryGetComponent)
        if (!outline.TryGetComponent(out TilemapCollider2D tc)) tc = outline.AddComponent<TilemapCollider2D>();
        if (!outline.TryGetComponent(out Rigidbody2D rb)) rb = outline.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Static;
        if (!outline.TryGetComponent(out CompositeCollider2D cc)) cc = outline.AddComponent<CompositeCollider2D>();
        cc.geometryType = CompositeCollider2D.GeometryType.Outlines;
        tc.compositeOperation = Collider2D.CompositeOperation.Merge;
    }

    static void CopyBaseSet(Scene scene)
    {
        bool missing = false;
        foreach (var n in BaseSet) if (FindRoot(scene, n) == null) missing = true;
        if (!missing) return;

        Scene src = EditorSceneManager.OpenScene(BaseSetScene, OpenSceneMode.Additive);
        PolygonCollider2D bounds = null;
        foreach (var p in Object.FindObjectsByType<PolygonCollider2D>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (p.gameObject.scene == scene && p.name == "camera line") bounds = p;

        foreach (var n in BaseSet)
        {
            if (FindRoot(scene, n) != null) continue;
            GameObject from = FindRoot(src, n);
            if (from == null) { Debug.LogWarning($"[A14] A01에 {n} 없음"); continue; }
            GameObject copy = Object.Instantiate(from);
            copy.name = n;
            SceneManager.MoveGameObjectToScene(copy, scene);

            var conf = copy.GetComponent<CinemachineConfiner2D>();
            if (conf != null)
            {
                conf.BoundingShape2D = bounds;
                if (bounds == null) conf.enabled = false;
            }
            var cam = copy.GetComponent<CinemachineCamera>();
            if (cam != null)
            {
                cam.Follow = null;
                cam.LookAt = null;
                copy.transform.position = new Vector3(-40f, FloorY + 3f, copy.transform.position.z);
            }
            ClearCrossSceneRefs(copy, scene);
        }
        EditorSceneManager.CloseScene(src, true);
    }

    // A01 쪽 오브젝트를 가리키는 참조가 남으면 저장 때 끊기므로 미리 비운다
    static void ClearCrossSceneRefs(GameObject go, Scene scene)
    {
        foreach (var c in go.GetComponentsInChildren<Component>(true))
        {
            if (c == null) continue;
            var so = new SerializedObject(c);
            var it = so.GetIterator();
            bool changed = false;
            while (it.Next(true))
            {
                if (it.propertyType != SerializedPropertyType.ObjectReference) continue;
                Object r = it.objectReferenceValue;
                GameObject owner = r is Component rc ? rc.gameObject : r as GameObject;
                if (owner == null || owner.scene == scene || !owner.scene.IsValid()) continue;
                Debug.Log($"[A14] {c.GetType().Name}.{it.propertyPath} → A01의 {owner.name} 참조 해제");
                it.objectReferenceValue = null;
                changed = true;
            }
            if (changed) so.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    static GameObject FindRoot(Scene s, string name)
    {
        foreach (var go in s.GetRootGameObjects()) if (go.name == name) return go;
        return null;
    }

    // ── 카메라 구역 (기획서 A14 카메라 연출 ①: 들어가기 전엔 보스방을 안 비춘다) ──

    static void BuildCameraZones(GameObject root)
    {
        var bounds = new GameObject("CAM_Bounds");
        bounds.transform.SetParent(root.transform, false);
        var roomShape = Zone(bounds, "CAM_Bounds_Room", new Vector2(0f, -19.5f), new Vector2(52f, 27f));
        var leftShape = Zone(bounds, "CAM_Bounds_LeftCorridor", new Vector2(-39.5f, -26f), new Vector2(29f, 14f));
        var rightShape = Zone(bounds, "CAM_Bounds_RightCorridor", new Vector2(39.5f, -26f), new Vector2(29f, 14f));
        foreach (var s in new[] { roomShape, leftShape, rightShape }) s.layer = LayerMask.NameToLayer("Ignore Raycast");

        CamZone(root, "CAM_Zone_Room", new Vector2(0f, -19.5f), new Vector2(50f, 23f), roomShape.GetComponent<Collider2D>());
        CamZone(root, "CAM_Zone_LeftCorridor", new Vector2(-38.5f, -26f), new Vector2(27f, 10f), leftShape.GetComponent<Collider2D>());
        CamZone(root, "CAM_Zone_RightCorridor", new Vector2(38.5f, -26f), new Vector2(27f, 10f), rightShape.GetComponent<Collider2D>());
    }

    static void CamZone(GameObject root, string name, Vector2 pos, Vector2 size, Collider2D confine)
    {
        var go = Zone(root, name, pos, size);
        go.layer = LayerMask.NameToLayer("Ignore Raycast");
        var z = go.AddComponent<CameraZone>();
        z.confineTo = confine;
    }

    // ── 엔카 ──────────────────────────────────────────────

    static EncarBoss BuildBoss(GameObject root)
    {
        // 그림 기준 보스는 방 가운데보다 약간 오른쪽, 왼쪽(PC 쪽)을 보고 있다. 몸 8x5, 피벗 = 몸 가운데
        var go = new GameObject("MS_Boss_Encar");
        go.transform.SetParent(root.transform, false);
        go.transform.position = new Vector3(3f, FloorY + 2.5f, 0f);

        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = square;
        sr.drawMode = SpriteDrawMode.Sliced;
        sr.size = new Vector2(8f, 5f);
        sr.color = new Color(0.32f, 0.42f, 0.55f);
        sr.sortingOrder = 40;

        // 복합 사각형 판정 (기획서 p2 그림: 넓은 몸통 + 등 + 등 위 돌기)
        AddBox(go, new Vector2(0f, -1f), new Vector2(8f, 3f));
        AddBox(go, new Vector2(0.4f, 1.1f), new Vector2(6f, 1.2f));
        AddBox(go, new Vector2(0.6f, 2.1f), new Vector2(3f, 0.8f));

        var rb = go.AddComponent<Rigidbody2D>();
        rb.freezeRotation = true;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;

        // 머리 방향 표시 (그림이 생기면 지울 것)
        var head = Block(go, "Head (임시 표시)", new Vector2(-3.4f, -0.2f), new Vector2(1.2f, 1.2f), new Color(0.75f, 0.95f, 0.3f), null, 41);
        Object.DestroyImmediate(head.GetComponent<BoxCollider2D>());

        var boss = go.AddComponent<EncarBoss>();
        CallReset(boss);
        boss.spriteFacesRight = false;
        return boss;
    }

    static void AddBox(GameObject go, Vector2 offset, Vector2 size)
    {
        var b = go.AddComponent<BoxCollider2D>();
        b.offset = offset;
        b.size = size;
    }

    // ── 좌/우 상단 구역 ─────────────────────────────────────
    // s = -1(왼쪽) / +1(오른쪽). 왼쪽 기준 좌표를 적고 x만 뒤집는다.

    static EncarBossRoom.Side BuildSide(GameObject root, int s, string label)
    {
        var side = new EncarBossRoom.Side { label = label };

        // 혈류: 바닥에서 상단 천장까지 2칸 폭 (x -11~-9)
        var flowGo = Block(root, $"OBJ_BloodFlow_{label}", X(s, -10f, -21f), new Vector2(2f, 18f), new Color(0.25f, 0.6f, 1f, 0.55f), null, 10, true);
        var flow = flowGo.AddComponent<BloodFlow>();
        CallReset(flow);
        flow.flowDirection = BloodFlow.Direction.Up;
        side.bloodFlow = flowGo;

        var zone = new GameObject($"ZONE_Upper_{label}");
        zone.transform.SetParent(root.transform, false);
        side.upperZone = zone;

        // 수축 조직 바닥 (x -19~-11, y -18~-16). 사라지는 시점은 보스방 관리자가 정한다(15~20초) — 밟아도 먼저 꺼지지 않게 길게
        var floor = Block(zone, $"TL_PulseFloor_{label}", X(s, -15f, -17f), new Vector2(8f, 2f), new Color(0.95f, 0.25f, 0.25f), "Ground", 10);
        var pf = floor.AddComponent<PulseFloor>();
        pf.collapseDelay = 20f;
        pf.restoreDelay = 2f;

        // 분열 게이지 회복 영역 (x -17~-11, y -16~-12)
        var fz = Zone(zone, $"EV_FissionRecharge_{label}", X(s, -14f, -14f), new Vector2(6f, 4f));
        CallReset(fz.AddComponent<FissionRechargeZone>());

        // 신경 다발 (x -18~-17, y -16~-12) — 바닥과 천장 사이를 막는 1x4. 대시로 부수면 낙하 혈전이 떨어진다
        var nerveGo = Block(zone, $"OBJ_NerveBundle_{label}", X(s, -17.5f, -14f), new Vector2(1f, 4f), new Color(1f, 0.9f, 0.1f), "Ground", 12);
        var nerve = nerveGo.AddComponent<DestructibleActivator>();
        CallReset(nerve);
        nerve.blocksPlayer = true;
        nerve.persistent = false;
        side.nerve = nerve;

        // 낙하 혈전 (윗 공간 x -25~-19, 천장에 매달림 y -11.5~-10) + 매달린 고리(장식, 안 떨어짐)
        Block(zone, $"Deco_ClotAnchor_{label}", X(s, -22f, -9f), new Vector2(2f, 2f), new Color(1f, 0.9f, 0.1f), null, 11, false, true);
        var clotGo = Block(zone, $"OBJ_FallingClot_{label}", X(s, -22f, -10.75f), new Vector2(5.6f, 1.5f), new Color(0.85f, 0.1f, 0.15f), null, 12, true);
        var clot = clotGo.AddComponent<FallingClot>();
        CallReset(clot);
        clot.activators = new WorldActivator[] { nerve };
        clot.persistent = false;
        side.clot = clot;

        return side;
    }

    // PC가 이 안에 있으면 엔카가 추적을 멈춘다 (상단 구역 = 수축 조직 바닥 위 + 혈전 공간)
    static Collider2D UpperArea(GameObject root, string name, int s)
    {
        var go = Zone(root, name, X(s, -18f, -12f), new Vector2(14f, 8f));
        go.layer = LayerMask.NameToLayer("Ignore Raycast");
        return go.GetComponent<Collider2D>();
    }

    static Vector2 X(int s, float leftX, float y) => new Vector2(s < 0 ? leftX : -leftX, y);

    // ── 도우미 ─────────────────────────────────────────────

    static void CallReset(Component c)
    {
        for (var t = c.GetType(); t != null && t != typeof(MonoBehaviour); t = t.BaseType)
        {
            var m = t.GetMethod("Reset", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
            if (m != null) { m.Invoke(c, null); return; }
        }
    }

    static GameObject Block(GameObject parent, string name, Vector2 worldPos, Vector2 size, Color color, string layer, int order,
                            bool trigger = false, bool noCollider = false)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent.transform, false);
        go.transform.position = worldPos;
        if (!string.IsNullOrEmpty(layer)) go.layer = LayerMask.NameToLayer(layer);

        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = square;
        sr.drawMode = SpriteDrawMode.Sliced;
        sr.size = size;
        sr.color = color;
        sr.sortingOrder = order;

        if (!noCollider)
        {
            var box = go.AddComponent<BoxCollider2D>();
            box.size = size;
            box.isTrigger = trigger;
        }
        return go;
    }

    static GameObject Zone(GameObject parent, string name, Vector2 worldPos, Vector2 size)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent.transform, false);
        go.transform.position = worldPos;
        var box = go.AddComponent<BoxCollider2D>();
        box.size = size;
        box.isTrigger = true;
        return go;
    }

    static void Entry(GameObject root, string name, Vector2 pos)
    {
        var go = new GameObject(name);
        go.transform.SetParent(root.transform, false);
        go.transform.position = pos;
        var e = go.AddComponent<SceneEntryPoint>();
        e.entryId = "A14_Left";
        e.walkInDirection = SceneEntryPoint.WalkDirection.Right;
    }

    static void Label(GameObject root, string text, Vector2 pos)
    {
        var go = new GameObject("Label");
        go.transform.SetParent(root.transform, false);
        go.transform.position = pos;
        go.tag = "EditorOnly";
        var tm = go.AddComponent<TextMesh>();
        tm.text = text;
        tm.fontSize = 48;
        tm.characterSize = 0.08f;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.color = Color.white;
        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font != null)
        {
            tm.font = font;
            go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
        }
        go.GetComponent<MeshRenderer>().sortingOrder = 600;
    }
}
