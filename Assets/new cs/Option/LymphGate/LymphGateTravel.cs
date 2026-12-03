using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class LymphGateTravel : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private PauseMenu pauseMenu;
    [SerializeField] private LymphGateMapSelector selector;

    [Header("Confirm UI")]
    [SerializeField] private GameObject confirmPanel;
    [SerializeField] private Button yesButton;
    [SerializeField] private Button noButton;

    public static bool IsConfirmOpen { get; private set; }
    public static bool IsTraveling { get; private set; }

    private string targetScene;
    private string targetGateId;

    private int confirmOpenedFrame;

    private void Start()
    {
        confirmPanel.SetActive(false);

        IsConfirmOpen = false;
        IsTraveling = false;

        yesButton.onClick.AddListener(ConfirmTravel);
        noButton.onClick.AddListener(CancelTravel);
    }

    private void Update()
    {
        if (IsTraveling)
            return;

        if (!PauseMenu.IsMapOpen ||
            !PauseMenu.IsLymphGateMode)
            return;

        // 확인 팝업이 열려 있는 상태
        if (IsConfirmOpen)
        {
            if (Time.frameCount == confirmOpenedFrame)
                return;

            if (Input.GetKeyDown(KeyCode.Escape))
            {
                CancelTravel();
            }

            return;
        }

        LymphGateMapIcon selected = selector.SelectedGate;

        if (selected == null || selected.IsCurrentGate)
            return;

        bool keyboardConfirm =
            Input.GetKeyDown(KeyCode.Return) ||
            Input.GetKeyDown(KeyCode.KeypadEnter) ||
            Input.GetKeyDown(KeyCode.E) ||
            Input.GetKeyDown(KeyCode.Space);

        bool mouseConfirm = Input.GetMouseButtonDown(0);

        if (keyboardConfirm || mouseConfirm)
        {
            OpenConfirm(selected);
        }
    }

    private void OpenConfirm(LymphGateMapIcon gate)
    {
        targetScene = gate.SceneName;
        targetGateId = gate.GateId;

        IsConfirmOpen = true;
        confirmOpenedFrame = Time.frameCount;

        confirmPanel.SetActive(true);
    }

    public void CancelTravel()
    {
        if (IsTraveling)
            return;

        confirmPanel.SetActive(false);

        IsConfirmOpen = false;

        targetScene = null;
        targetGateId = null;
    }

    public void ConfirmTravel()
    {
        if (!IsConfirmOpen || IsTraveling)
            return;

        if (string.IsNullOrEmpty(targetScene) ||
            string.IsNullOrEmpty(targetGateId))
            return;

        if (!Application.CanStreamedLevelBeLoaded(targetScene))
        {
            Debug.LogError(
                $"이동할 수 없는 씬: {targetScene}"
            );

            return;
        }

        StartCoroutine(TravelRoutine());
    }

    private IEnumerator TravelRoutine()
    {
        IsTraveling = true;

        string scene = targetScene;
        string gateId = targetGateId;

        // 화면 페이드 아웃
        if (ScreenFadeManager.Instance != null)
        {
            yield return
                ScreenFadeManager.Instance.FadeOut();
        }

        confirmPanel.SetActive(false);
        IsConfirmOpen = false;

        // 지도 종료 및 게임 시간 복구
        pauseMenu.CloseMap();

        // 목적지 게이트의 도착 위치 예약
        SceneEntryPoint.RequestEntry(gateId);

        Debug.Log(
            $"[LymphGate] 이동: {scene} / {gateId}"
        );

        AsyncOperation operation =
            SceneManager.LoadSceneAsync(scene);

        yield return operation;

        targetScene = null;
        targetGateId = null;

        IsTraveling = false;
    }

    private void OnDestroy()
    {
        if (yesButton != null)
            yesButton.onClick.RemoveListener(ConfirmTravel);

        if (noButton != null)
            noButton.onClick.RemoveListener(CancelTravel);

        IsConfirmOpen = false;
        IsTraveling = false;
    }
}