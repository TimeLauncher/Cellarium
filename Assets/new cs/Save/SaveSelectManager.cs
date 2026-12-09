using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class SaveSelectManager : MonoBehaviour
{
    [Header("Scene Settings")]
    [SerializeField] private string firstStageSceneName = "Heart A00";
    [SerializeField] private string titleSceneName = "MainTitle";

    [Header("슬롯 선택")]
    [SerializeField] private GameObject[] slotHighlights;
    [SerializeField] private Button startButton;
    [Header("슬롯 버튼 위치")]
    [SerializeField] private RectTransform actionPanel;
    [SerializeField] private RectTransform[] actionPoints;
    [SerializeField] private Button deleteButton;
    private int selectedSlotIndex = -1;
    [Header("삭제 확인 팝업")]
    [SerializeField] private GameObject deleteConfirmPanel;
    [SerializeField] private SaveSlotUI[] saveSlotUIs;

    private int pendingDeleteSlot = -1;

    private bool IsDeletePopupOpen =>
        deleteConfirmPanel != null &&
        deleteConfirmPanel.activeSelf;
    // ========================================
    // 세이브 슬롯 선택
    // ========================================

    public void SelectSlot(int slotIndex)
    {
        if (IsDeletePopupOpen)
            return;
        if (slotIndex < 0 || slotIndex >= 3)
            return;

        selectedSlotIndex = slotIndex;

        UpdateSelectionUI();

        Debug.Log(
            $"[SaveSelectManager] 슬롯 {selectedSlotIndex} 선택"
        );
    }
    public void StartSelectedGame()
    {
        if (IsDeletePopupOpen)
            return;
        if (selectedSlotIndex < 0)
            return;

        if (SaveManager.Instance == null)
        {
            Debug.LogError(
                "[SaveSelectManager] SaveManager가 없습니다."
            );
            return;
        }

        if (SaveManager.Instance.HasSave(selectedSlotIndex))
        {
            ContinueGame(selectedSlotIndex);
        }
        else
        {
            StartNewGame(selectedSlotIndex);
        }
    }
    private void UpdateSelectionUI()
    {
        // 기존 슬롯 하이라이트 유지
        for (int i = 0; i < slotHighlights.Length; i++)
        {
            if (slotHighlights[i] != null)
            {
                slotHighlights[i].SetActive(
                    i == selectedSlotIndex
                );
            }
        }

        bool hasSelection =
            selectedSlotIndex >= 0 &&
            selectedSlotIndex < actionPoints.Length;

        // 시작 및 삭제 버튼 패널 표시
        if (actionPanel != null)
        {
            actionPanel.gameObject.SetActive(hasSelection);

            if (hasSelection &&
                actionPoints[selectedSlotIndex] != null)
            {
                actionPanel.position =
                    actionPoints[selectedSlotIndex].position;
            }
        }

        // 시작 버튼 활성화
        if (startButton != null)
        {
            startButton.interactable = hasSelection;
        }

        // 저장 데이터가 있을 때만 삭제 버튼 활성화
        if (deleteButton != null)
        {
            deleteButton.interactable =
                hasSelection &&
                SaveManager.Instance != null &&
                SaveManager.Instance.HasSave(selectedSlotIndex);
        }
    }

    private void Start()
    {
        CancelDelete();
        UpdateSelectionUI();
    }


    // ========================================
    // 새 게임
    // ========================================

    private void StartNewGame(int slotIndex)
    {
        SaveManager.Instance.CreateNewGame(slotIndex);

        GameStartPoint.ResetStartPosition();
        SaveLoadHandler.CancelLoad();

        SceneLoader.LoadScene(firstStageSceneName);
    }


    // ========================================
    // 이어하기
    // ========================================

    private void ContinueGame(int slotIndex)
    {
        bool success = SaveManager.Instance.LoadGame(slotIndex);

        if (!success)
        {
            Debug.LogError("[SaveSelectManager] 세이브 파일 불러오기 실패");
            return;
        }

        string sceneName = SaveManager.Instance.CurrentData.sceneName;
        if (WorldState.Instance != null)
        {
            WorldState.Instance.ImportFromSaveData(
                SaveManager.Instance.CurrentData.worldStates
            );
        }
        // 첫 세이브 포인트에 도달하기 전이라면
        // 최초 시작 위치를 다시 적용
        if (string.IsNullOrEmpty(
            SaveManager.Instance.CurrentData.savePointID))
        {
            GameStartPoint.ResetStartPosition();
        }

        SceneEntryPoint.ClearEntry();

        SaveLoadHandler.RequestLoad();

        SceneLoader.LoadScene(sceneName);
    }

    private void Update()
    {
        if (IsDeletePopupOpen &&
            Input.GetKeyDown(KeyCode.Escape))
        {
            CancelDelete();
        }
    }
    // ========================================
    // 타이틀로 돌아가기
    // ========================================

    public void BackToTitle()
    {
        if (IsDeletePopupOpen)
            return;
        SceneManager.LoadScene(titleSceneName);
    }
    public void RequestDelete()
    {
        if (selectedSlotIndex < 0 ||
            SaveManager.Instance == null ||
            deleteConfirmPanel == null)
            return;

        if (!SaveManager.Instance.HasSave(selectedSlotIndex))
            return;

        pendingDeleteSlot = selectedSlotIndex;

        deleteConfirmPanel.SetActive(true);
    }
    public void ConfirmDelete()
    {
        if (!IsDeletePopupOpen ||
            pendingDeleteSlot < 0 ||
            SaveManager.Instance == null)
            return;

        int slotIndex = pendingDeleteSlot;

        try
        {
            // 실제 세이브 파일 삭제
            SaveManager.Instance.DeleteSave(slotIndex);
        }
        catch (System.Exception e)
        {
            Debug.LogError(
                $"[SaveSelectManager] 삭제 실패: {e.Message}"
            );
            return;
        }

        // 삭제된 슬롯 UI 갱신
        if (saveSlotUIs != null &&
            slotIndex < saveSlotUIs.Length &&
            saveSlotUIs[slotIndex] != null)
        {
            saveSlotUIs[slotIndex].RefreshUI();
        }

        // 팝업 닫기
        CancelDelete();

        // 슬롯 하이라이트 및 버튼 상태 갱신
        UpdateSelectionUI();

        Debug.Log(
            $"[SaveSelectManager] 슬롯 {slotIndex} 삭제 완료"
        );
    }
    public void CancelDelete()
    {
        pendingDeleteSlot = -1;

        if (deleteConfirmPanel != null)
            deleteConfirmPanel.SetActive(false);
    }
}