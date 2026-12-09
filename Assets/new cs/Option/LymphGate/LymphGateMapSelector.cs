using UnityEngine;

public class LymphGateMapSelector : MonoBehaviour
{
    [Header("Map References")]
    [SerializeField] private RectTransform content;
    [SerializeField] private RectTransform viewport;

    [Header("Selection")]
    [SerializeField] private float selectionRadius = 80f;
    
    [Header("Auto Center")]
    [SerializeField] private float centerDelay = 0.25f;
    [SerializeField] private float centerSpeed = 8f;

    private float selectionTimer;
    private bool isCentering;
    private bool hasCentered;

    public LymphGateMapIcon SelectedGate
    {
        get;
        private set;
    }

    private void LateUpdate()
    {
        if (LymphGateTravel.IsConfirmOpen ||
    LymphGateTravel.IsTraveling)
            return;
        if (!PauseMenu.IsMapOpen ||
            !PauseMenu.IsLymphGateMode)
        {
            ClearSelection();
            return;
        }

        if (content == null || viewport == null)
            return;
        bool isManualMoving =
    Mathf.Abs(Input.GetAxisRaw("Horizontal")) > 0.01f ||
    Mathf.Abs(Input.GetAxisRaw("Vertical")) > 0.01f ||
    Input.GetMouseButton(1) ||
    Mathf.Abs(Input.mouseScrollDelta.y) > 0.01f;

        if (isManualMoving)
        {
            isCentering = false;
            selectionTimer = 0f;
            hasCentered = false;
        }

        if (isCentering)
        {
            CenterSelectedGate();
            return;
        }
        Canvas canvas =
            viewport.GetComponentInParent<Canvas>();

        Camera uiCamera = null;

        if (canvas != null &&
            canvas.renderMode != RenderMode.ScreenSpaceOverlay)
        {
            uiCamera = canvas.worldCamera;
        }

        LymphGateMapIcon[] gates =
            content.GetComponentsInChildren<LymphGateMapIcon>();

        LymphGateMapIcon hoveredGate = null;
        LymphGateMapIcon nearestGate = null;

        float nearestDistance = selectionRadius;

        Vector2 viewportCenter =
            RectTransformUtility.WorldToScreenPoint(
                uiCamera,
                viewport.TransformPoint(viewport.rect.center)
            );

        bool mouseInsideViewport =
            RectTransformUtility.RectangleContainsScreenPoint(
                viewport,
                Input.mousePosition,
                uiCamera
            );

        foreach (LymphGateMapIcon gate in gates)
        {
            if (gate.IsCurrentGate)
                continue;

            RectTransform gateRect = gate.RectTransform;

            Vector2 gatePosition =
                RectTransformUtility.WorldToScreenPoint(
                    uiCamera,
                    gateRect.position
                );

            if (!RectTransformUtility.RectangleContainsScreenPoint(
                    viewport, gatePosition, uiCamera))
                continue;

            // 마우스 호버 우선
            if (mouseInsideViewport &&
                RectTransformUtility.RectangleContainsScreenPoint(
                    gateRect,
                    Input.mousePosition,
                    uiCamera))
            {
                hoveredGate = gate;
            }

            // 화면 중앙에 가까운 게이트 검색
            float distance =
                Vector2.Distance(
                    viewportCenter,
                    gatePosition
                );

            if (distance < nearestDistance)
            {
                nearestDistance = distance;
                nearestGate = gate;
            }
        }

        // 중앙 정렬 이후 마우스가 빈 공간에 있어도
        // 기존 선택 유지
        if (hoveredGate == null &&
            hasCentered &&
            SelectedGate != null &&
            !isManualMoving)
        {
            return;
        }

        SetSelection(
            hoveredGate != null
                ? hoveredGate
                : nearestGate
        );

        if (SelectedGate != null &&
            !isManualMoving &&
            !hasCentered)
        {
            selectionTimer += Time.unscaledDeltaTime;

            if (selectionTimer >= centerDelay)
            {
                isCentering = true;
            }
        }
    }

    private void SetSelection(LymphGateMapIcon gate)
    {
        if (SelectedGate == gate)
            return;

        if (SelectedGate != null)
            SelectedGate.SetSelected(false);

        SelectedGate = gate;
        selectionTimer = 0f;
        isCentering = false;
        hasCentered = false;

        if (SelectedGate != null)
        {
            SelectedGate.SetSelected(true);

            Debug.Log(
                $"[LymphGate] 선택: {SelectedGate.GateId}"
            );
        }
    }

    public void ClearSelection()
    {
        if (SelectedGate != null)
            SelectedGate.SetSelected(false);

        SelectedGate = null;
        selectionTimer = 0f;
        isCentering = false;
        hasCentered = false;
    }

    private void OnDisable()
    {
        ClearSelection();
    }
    private void CenterSelectedGate()
    {
        if (SelectedGate == null)
        {
            isCentering = false;
            return;
        }

        Vector3 viewportCenter =
            viewport.TransformPoint(viewport.rect.center);

        Vector3 gatePosition =
            SelectedGate.RectTransform.position;

        Vector3 offset = viewportCenter - gatePosition;

        Vector3 targetPosition =
            content.position + offset;

        if (offset.sqrMagnitude < 0.25f)
        {
            content.position = targetPosition;

            isCentering = false;
            hasCentered = true;

            return;
        }

        content.position = Vector3.Lerp(
            content.position,
            targetPosition,
            1f - Mathf.Exp(
                -centerSpeed * Time.unscaledDeltaTime
            )
        );
    }
}