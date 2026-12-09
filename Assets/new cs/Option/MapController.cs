using UnityEngine;

public class MapController : MonoBehaviour
{
    [Header("Map")]
    [SerializeField] private RectTransform content;
    [SerializeField] private RectTransform viewport;
    [SerializeField] private RectTransform playerMarker;
    [SerializeField] private MapPositionTracker positionTracker;

    [Header("Zoom")]
    [SerializeField] private float zoomSpeed = 0.15f;
    [SerializeField] private float minZoom = 1f;
    [SerializeField] private float maxZoom = 3f;
    [SerializeField] private float initialZoom = 1f;

    [Header("Move")]
    [SerializeField] private float moveSpeed = 500f;

    
    

    private float currentZoom = 1f;
    private bool wasMapOpen = false;
    private bool isDragging = false;
    private Vector2 lastMousePosition;

    private void Update()
    {
        if (LymphGateTravel.IsConfirmOpen ||
    LymphGateTravel.IsTraveling)
            return;
        bool isMapOpen = PauseMenu.IsMapOpen;

        if (!isMapOpen)
        {
            wasMapOpen = false;
            isDragging = false;
            return;
        }

        // 지도가 처음 열렸을 때
        if (!wasMapOpen)
        {
            ResetMapView();
            wasMapOpen = true;
            return;
        }

        HandleZoom();
        HandleMove();
        HandleMouseDrag();
    }

    private void OnDisable()
    {
        wasMapOpen = false;
        isDragging = false;
    }

    private void HandleZoom()
    {
        float scroll = Input.mouseScrollDelta.y;

        if (scroll == 0f)
            return;

        currentZoom += scroll * zoomSpeed;

        currentZoom =
            Mathf.Clamp(currentZoom, minZoom, maxZoom);

        content.localScale =
            Vector3.one * currentZoom;
    }

    private void HandleMove()
    {
        float horizontal = Input.GetAxisRaw("Horizontal");
        float vertical = Input.GetAxisRaw("Vertical");

        Vector2 input =
            new Vector2(horizontal, vertical);

        if (input.sqrMagnitude > 1f)
            input.Normalize();

        content.anchoredPosition -=
            input * moveSpeed * Time.unscaledDeltaTime;
    }
    public void CenterOnPlayer()
    {
        if (playerMarker == null || content == null || viewport == null)
            return;

        Vector3 markerWorldPos = playerMarker.position;
        Vector3 viewportCenterWorld = viewport.TransformPoint(viewport.rect.center);

        Vector3 delta = viewportCenterWorld - markerWorldPos;

        Vector3 contentWorldPos = content.position + delta;
        content.position = contentWorldPos;
    }
    private void ResetMapView()
    {
        isDragging = false;

        // 확대 배율 초기화
        currentZoom = Mathf.Clamp(
            initialZoom, minZoom, maxZoom
        );

        content.localScale = Vector3.one * currentZoom;

        Canvas.ForceUpdateCanvases();

        // 플레이어 마커 위치 즉시 갱신
        if (positionTracker != null)
        {
            positionTracker.UpdatePlayerMarker();
        }

        // 플레이어 위치를 화면 중앙으로 이동
        CenterOnPlayer();
    }
    private void HandleMouseDrag()
    {
        Canvas canvas = viewport.GetComponentInParent<Canvas>();

        Camera uiCamera = null;

        if (canvas != null &&
            canvas.renderMode != RenderMode.ScreenSpaceOverlay)
        {
            uiCamera = canvas.worldCamera;
        }

        // 우클릭 시작
        if (Input.GetMouseButtonDown(1))
        {
            isDragging = RectTransformUtility
                .RectangleContainsScreenPoint(
                    viewport,
                    Input.mousePosition,
                    uiCamera
                );

            lastMousePosition = Input.mousePosition;
        }

        // 우클릭 종료
        if (!Input.GetMouseButton(1))
        {
            isDragging = false;
            return;
        }

        if (!isDragging)
            return;

        RectTransform parentRect =
            content.parent as RectTransform;

        if (parentRect == null)
            return;

        // 마우스 좌표를 UI 좌표로 변환
        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            parentRect,
            lastMousePosition,
            uiCamera,
            out Vector2 previousPosition
        );

        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            parentRect,
            Input.mousePosition,
            uiCamera,
            out Vector2 currentPosition
        );

        // 마우스 이동 거리만큼 지도 이동
        content.anchoredPosition +=
            currentPosition - previousPosition;

        lastMousePosition = Input.mousePosition;
    }
}