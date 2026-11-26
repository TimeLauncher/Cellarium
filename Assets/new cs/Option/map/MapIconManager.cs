using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

public class MapIconManager : MonoBehaviour
{
    [Header("Map")]
    [SerializeField] private RectTransform content;

    private Dictionary<string, RectTransform> iconRoots =
        new Dictionary<string, RectTransform>();

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void Start()
    {
        RefreshIcons();
    }

    private void OnSceneLoaded(
        Scene scene, LoadSceneMode mode)
    {
        RefreshIcons();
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

        Rect rect = area.RectTransform.rect;

        float iconX = Mathf.Lerp(
            rect.xMin,
            rect.xMax,
            normalizedX
        );

        float iconY = Mathf.Lerp(
            rect.yMin,
            rect.yMax,
            normalizedY
        );

        Vector2 mapPosition =
            new Vector2(iconX, iconY)
            + area.MarkerOffset;

        GameObject iconObject = new GameObject(
            target.IconType.ToString(),
            typeof(RectTransform),
            typeof(Image)
        );

        RectTransform iconRect =
            iconObject.GetComponent<RectTransform>();

        iconRect.SetParent(iconRoot, false);

        iconRect.anchorMin = iconRoot.pivot;
        iconRect.anchorMax = iconRoot.pivot;
        iconRect.pivot = new Vector2(0.5f, 0.5f);

        iconRect.sizeDelta = target.IconSize;
        iconRect.anchoredPosition = mapPosition;

        Image image = iconObject.GetComponent<Image>();

        image.sprite = target.IconSprite;
        image.preserveAspect = true;
        image.raycastTarget = false;
    }
}