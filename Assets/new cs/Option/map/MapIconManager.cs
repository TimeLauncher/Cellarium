using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

public class MapIconManager : MonoBehaviour
{
    [Header("Map")]
    [SerializeField] private RectTransform content;

    [Header("Restore Icon Sprites")]
    [SerializeField] private Sprite savePointSprite;
    [SerializeField] private Sprite lymphGateSprite;
    [SerializeField] private Sprite droppedCellSprite;

    private Dictionary<string, RectTransform> iconRoots =
        new Dictionary<string, RectTransform>();

    private List<MapIconSaveEntry> savedIcons =
        new List<MapIconSaveEntry>();

    private SaveData loadedSaveData;
    [Header("Dropped Cell Icon")]
    [SerializeField]
    private Vector2 droppedCellIconSize =
    new Vector2(24f, 24f);

    private List<GameObject> droppedCellIcons =
        new List<GameObject>();

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;

        DeathCellStash.OnChanged += RefreshDroppedCellIcons;

        RefreshDroppedCellIcons();
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;

        DeathCellStash.OnChanged -= RefreshDroppedCellIcons;
    }

    private void Start()
    {
        RestoreSavedIconsIfNeeded();
        RefreshIcons();
        RefreshDroppedCellIcons();
    }

    private void OnSceneLoaded(
        Scene scene,
        LoadSceneMode mode)
    {
        RestoreSavedIconsIfNeeded();
        RefreshIcons();
        RefreshDroppedCellIcons();
    }

    public void RefreshIcons()
    {
        string sceneName =
            SceneManager.GetActiveScene().name;

        MapArea area = FindMapArea(sceneName);

        if (area == null)
            return;

        MapCameraBounds cameraBounds =
            FindFirstObjectByType<MapCameraBounds>();

        if (cameraBounds == null ||
            cameraBounds.Collider == null)
            return;

        RectTransform iconRoot = GetIconRoot(area);
        // 현재 씬의 기존 저장 기록 제거
        savedIcons.RemoveAll(
            entry => entry.sceneName == sceneName
        );
        // 기존 씬 아이콘 제거
        for (int i = iconRoot.childCount - 1; i >= 0; i--)
        {
            GameObject oldIcon =
                iconRoot.GetChild(i).gameObject;

            oldIcon.SetActive(false);
            Destroy(oldIcon);
        }

        // 현재 씬의 아이콘 대상 검색
        MapIconTarget[] targets =
            FindObjectsByType<MapIconTarget>(
                FindObjectsSortMode.None
            );

        foreach (MapIconTarget target in targets)
        {
            if (target.gameObject.scene.name != sceneName)
                continue;

            if (target.IconType == MapIconType.DroppedCell)
                continue;

            CreateIcon(
                target,
                area,
                cameraBounds.Collider.bounds,
                iconRoot
            );
        }
        // 아이콘 생성 이후에도 플레이어 마커를 최상단에 유지
        MapPlayerMarker marker =
            area.GetComponentInChildren<MapPlayerMarker>(true);

        if (marker != null)
        {
            marker.transform.SetAsLastSibling();
        }
        RefreshDroppedCellIcons();
    }

    private MapArea FindMapArea(string sceneName)
    {
        if (content == null)
            return null;

        MapArea[] areas =
            content.GetComponentsInChildren<MapArea>(true);

        foreach (MapArea area in areas)
        {
            if (area.SceneName == sceneName)
                return area;
        }

        return null;
    }

    private RectTransform GetIconRoot(MapArea area)
    {
        if (iconRoots.TryGetValue(
            area.SceneName, out RectTransform root))
        {
            if (root != null)
                return root;
        }

        GameObject rootObject = new GameObject(
            "MapIcons",
            typeof(RectTransform)
        );

        root = rootObject.GetComponent<RectTransform>();

        root.SetParent(area.RectTransform, false);

        root.anchorMin = Vector2.zero;
        root.anchorMax = Vector2.one;
        root.offsetMin = Vector2.zero;
        root.offsetMax = Vector2.zero;
        root.pivot = area.RectTransform.pivot;

        // Fog 바로 뒤에 오브젝트 아이콘 배치
        if (area.Fog != null &&
            area.Fog.transform.parent == area.RectTransform)
        {
            root.SetSiblingIndex(
                area.Fog.transform.GetSiblingIndex()
            );
        }
        else
        {
            root.SetAsLastSibling();
        }

        iconRoots[area.SceneName] = root;

        return root;
    }

    private void CreateIcon(
    MapIconTarget target,
    MapArea area,
    Bounds worldBounds,
    RectTransform iconRoot)
    {
        if (target.IconSprite == null)
            return;

        Vector2 worldPosition = target.WorldPosition;

        float normalizedX = Mathf.InverseLerp(
            worldBounds.min.x,
            worldBounds.max.x,
            worldPosition.x
        );

        float normalizedY = Mathf.InverseLerp(
            worldBounds.min.y,
            worldBounds.max.y,
            worldPosition.y
        );

        // 아이콘 저장용 데이터 생성
        MapIconSaveEntry entry = new MapIconSaveEntry
        {
            sceneName = area.SceneName,
            iconType = target.IconType,

            normalizedX = normalizedX,
            normalizedY = normalizedY,

            sizeX = target.IconSize.x,
            sizeY = target.IconSize.y
        };
        // 림프 게이트 고유 ID 저장
        if (target.IconType == MapIconType.LymphGate)
        {
            LymphGate gate = target.GetComponentInParent<LymphGate>();

            if (gate != null)
            {
                entry.gateId = gate.GateId;
            }
        }
        // 고정 아이콘만 저장
        if (target.IconType != MapIconType.DroppedCell)
        {
            savedIcons.Add(entry);
        }

        // 실제 지도 아이콘 생성
        CreateIconFromData(
            entry,
            area,
            iconRoot,
            target.IconSprite
        );
    }
    private void RestoreSavedIconsIfNeeded()
    {
        if (SaveManager.Instance == null)
            return;

        SaveData data = SaveManager.Instance.CurrentData;

        if (data == null || loadedSaveData == data)
            return;

        loadedSaveData = data;

        ImportAllIcons(data.mapIconData);
    }
    private void CreateIconFromData(
    MapIconSaveEntry entry,
    MapArea area,
    RectTransform iconRoot,
    Sprite sprite)
    {
        if (sprite == null)
            return;

        Rect rect = area.RectTransform.rect;

        float iconX = Mathf.Lerp(
            rect.xMin,
            rect.xMax,
            entry.normalizedX
        );

        float iconY = Mathf.Lerp(
            rect.yMin,
            rect.yMax,
            entry.normalizedY
        );

        Vector2 mapPosition =
            new Vector2(iconX, iconY)
            + area.MarkerOffset;

        GameObject iconObject = new GameObject(
            entry.iconType.ToString(),
            typeof(RectTransform),
            typeof(Image)
        );

        RectTransform iconRect =
            iconObject.GetComponent<RectTransform>();

        iconRect.SetParent(iconRoot, false);

        iconRect.anchorMin = iconRoot.pivot;
        iconRect.anchorMax = iconRoot.pivot;

        iconRect.pivot =
            new Vector2(0.5f, 0.5f);

        iconRect.sizeDelta =
            new Vector2(entry.sizeX, entry.sizeY);

        iconRect.anchoredPosition = mapPosition;

        Image image =
            iconObject.GetComponent<Image>();

        image.sprite = sprite;
        image.preserveAspect = true;
        image.raycastTarget = false;
        // 림프 게이트 선택 정보 연결
        if (entry.iconType == MapIconType.LymphGate &&
            !string.IsNullOrEmpty(entry.gateId))
        {
            LymphGateMapIcon gateIcon =
                iconObject.AddComponent<LymphGateMapIcon>();

            gateIcon.Initialize(
                entry.gateId,
                entry.sceneName,
                image
            );
        }
    }
    private Sprite GetIconSprite(MapIconType iconType)
    {
        switch (iconType)
        {
            case MapIconType.SavePoint:
                return savePointSprite;

            case MapIconType.LymphGate:
                return lymphGateSprite;

            case MapIconType.DroppedCell:
                return droppedCellSprite;

            default:
                return null;
        }
    }
    public List<MapIconSaveEntry> ExportAllIcons()
    {
        Debug.Log(
            $"[MapIconManager] 아이콘 {savedIcons.Count}개 저장"
        );

        return new List<MapIconSaveEntry>(savedIcons);
    }
    public void ImportAllIcons(
    List<MapIconSaveEntry> data)
    {
        // 기존 아이콘 제거
        foreach (RectTransform root in iconRoots.Values)
        {
            if (root == null)
                continue;

            for (int i = root.childCount - 1; i >= 0; i--)
            {
                GameObject oldIcon =
                    root.GetChild(i).gameObject;

                oldIcon.SetActive(false);
                Destroy(oldIcon);
            }
        }

        savedIcons.Clear();

        if (data == null)
        {
            RefreshDroppedCellIcons();
            return;
        }

        foreach (MapIconSaveEntry entry in data)
        {
            if (entry == null)
                continue;

            // 드롭된 셀은 별도 시스템에서 관리
            if (entry.iconType == MapIconType.DroppedCell)
                continue;

            MapArea area = FindMapArea(entry.sceneName);

            if (area == null)
                continue;

            savedIcons.Add(entry);

            Sprite sprite =
                GetIconSprite(entry.iconType);

            if (sprite == null)
                continue;

            RectTransform iconRoot = GetIconRoot(area);

            CreateIconFromData(
                entry,
                area,
                iconRoot,
                sprite
            );

            // 플레이어 마커 최상단 유지
            MapPlayerMarker marker =
                area.GetComponentInChildren<MapPlayerMarker>(true);

            if (marker != null)
            {
                marker.transform.SetAsLastSibling();
            }
        }

        Debug.Log(
            $"[MapIconManager] 아이콘 {savedIcons.Count}개 복원 완료"
        );
        RefreshDroppedCellIcons();
    }
    public void RefreshDroppedCellIcons()
    {
        // 기존 드롭 셀 아이콘만 제거
        foreach (GameObject icon in droppedCellIcons)
        {
            if (icon == null)
                continue;

            icon.SetActive(false);
            Destroy(icon);
        }

        droppedCellIcons.Clear();

        if (content == null || droppedCellSprite == null)
            return;

        // 현재 남아 있는 사망 셀 기록 가져오기
        List<MapIconSaveEntry> entries =
            DeathCellStash.GetMapIcons();

        foreach (MapIconSaveEntry entry in entries)
        {
            MapArea area = FindMapArea(entry.sceneName);

            if (area == null)
                continue;

            RectTransform iconRoot = GetIconRoot(area);

            entry.sizeX = droppedCellIconSize.x;
            entry.sizeY = droppedCellIconSize.y;

            int previousChildCount = iconRoot.childCount;

            CreateIconFromData(
                entry,
                area,
                iconRoot,
                droppedCellSprite
            );

            if (iconRoot.childCount > previousChildCount)
            {
                GameObject icon =
                    iconRoot.GetChild(
                        iconRoot.childCount - 1
                    ).gameObject;

                droppedCellIcons.Add(icon);
            }

            // 플레이어 마커 최상단 유지
            MapPlayerMarker marker =
                area.GetComponentInChildren<MapPlayerMarker>(true);

            if (marker != null)
            {
                marker.transform.SetAsLastSibling();
            }
        }
    }
}