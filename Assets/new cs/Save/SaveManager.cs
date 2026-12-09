using System;
using System.IO;
using UnityEngine;

public class SaveManager : MonoBehaviour
{
    public static SaveManager Instance { get; private set; }

    // 현재 선택된 세이브 슬롯
    public int SelectedSlot { get; private set; } = -1;

    // 현재 플레이 중인 세이브 데이터
    public SaveData CurrentData { get; private set; }
    private float lastPlayTimeUpdate;

    private void Awake()
    {
        // SaveManager 중복 생성 방지
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        lastPlayTimeUpdate = Time.unscaledTime;
    }

    private void Update()
    {
        float now = Time.unscaledTime;
        float delta = now - lastPlayTimeUpdate;
        lastPlayTimeUpdate = now;

        if (CurrentData == null)
            return;

        // 실제 게임 플레이 씬에서만 시간 누적
        string sceneName =
            UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;

        if (!sceneName.StartsWith("Heart A"))
            return;

        // 일시정지 상태에서는 플레이타임 누적하지 않음
        if (Time.timeScale <= 0f)
            return;

        CurrentData.playTime += delta;
    }


    // ========================================
    // 세이브 파일 경로
    // ========================================

    private string GetSavePath(int slotIndex)
    {
        return Path.Combine(
            Application.persistentDataPath,
            $"save_{slotIndex}.json"
        );
    }


    // ========================================
    // 새 게임 생성
    // ========================================

    public void CreateNewGame(int slotIndex)
    {
        SelectedSlot = slotIndex;

        // 새 게임용 데이터만 메모리에 생성한다.
        // 실제 파일 저장은 SavePoint를 활성화했을 때 한다.
        CurrentData = new SaveData();
        GameStartPoint.ResetStartPosition();

        Debug.Log($"[SaveManager] 새 게임 시작 - Slot {slotIndex} (아직 저장되지 않음)");
    }


    // ========================================
    // 게임 저장
    // ========================================

    public void SaveGame()
    {
        if (SelectedSlot < 0)
        {
            Debug.LogWarning("[SaveManager] 선택된 세이브 슬롯이 없습니다.");
            return;
        }

        if (CurrentData == null)
        {
            Debug.LogWarning("[SaveManager] 저장할 SaveData가 없습니다.");
            return;
        }

        CurrentData.lastSaveTime =
            DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");

        string json =
            JsonUtility.ToJson(CurrentData, true);

        string path =
            GetSavePath(SelectedSlot);

        File.WriteAllText(path, json);

        Debug.Log($"[SaveManager] 저장 완료 : {path}");
    }


    // ========================================
    // 게임 불러오기
    // ========================================

    public bool LoadGame(int slotIndex)
    {
        string path = GetSavePath(slotIndex);

        if (!File.Exists(path))
        {
            Debug.LogWarning(
                $"[SaveManager] Slot {slotIndex} 세이브 파일이 없습니다."
            );

            return false;
        }

        string json = File.ReadAllText(path);

        CurrentData =
            JsonUtility.FromJson<SaveData>(json);

        SelectedSlot = slotIndex;

        Debug.Log($"[SaveManager] 불러오기 완료 - Slot {slotIndex}");

        return true;
    }


    // ========================================
    // 세이브 파일 존재 확인
    // ========================================

    public bool HasSave(int slotIndex)
    {
        return File.Exists(GetSavePath(slotIndex));
    }


    // ========================================
    // 특정 슬롯 데이터 확인
    // SaveSelect 화면에서 사용 예정
    // ========================================

    public SaveData GetSaveData(int slotIndex)
    {
        string path = GetSavePath(slotIndex);

        if (!File.Exists(path))
            return null;

        string json = File.ReadAllText(path);

        return JsonUtility.FromJson<SaveData>(json);
    }


    // ========================================
    // 세이브 삭제
    // ========================================

    public void DeleteSave(int slotIndex)
    {
        string path = GetSavePath(slotIndex);

        if (!File.Exists(path))
            return;

        File.Delete(path);

        // 현재 플레이 중인 슬롯을 삭제한 경우
        if (SelectedSlot == slotIndex)
        {
            SelectedSlot = -1;
            CurrentData = null;
        }

        Debug.Log($"[SaveManager] 세이브 삭제 - Slot {slotIndex}");
    }

    public bool SaveCurrentProgress()
    {
        // 저장 가능한 상태인지 확인
        if (CurrentData == null || SelectedSlot < 0)
            return false;

        string sceneName =
            UnityEngine.SceneManagement.SceneManager
            .GetActiveScene().name;

        // 게임 플레이 씬에서만 저장
        if (!sceneName.StartsWith("Heart A"))
            return false;

        PlayerManager pm = PlayerManager.Instance;

        if (pm == null || pm.allPlayers.Count == 0 ||
            pm.allPlayers[0] == null)
            return false;

        // 플레이어 진행 데이터
        CurrentData.cellCurrency = pm.cellCurrency;
        CurrentData.darkCellCurrency = pm.darkCellCurrency;
        CurrentData.maxFissionCount = pm.maxFissionCount;
        CurrentData.fissionUnlocked = pm.fissionUnlocked;

        // 월드 상태 저장
        if (WorldState.Instance != null)
        {
            CurrentData.worldStates =
                WorldState.Instance.ExportToSaveData();
        }

        // 지도 포그 저장
        MapFogSaveManager fogManager =
            MapFogSaveManager.Instance;

        if (fogManager == null)
        {
            fogManager =
                FindFirstObjectByType<MapFogSaveManager>(
                    FindObjectsInactive.Include
                );
        }

        if (fogManager != null)
        {
            CurrentData.mapFogData =
                fogManager.ExportAllFog();

            CurrentData.progress =
                fogManager.GetTotalExplorationProgress();

            Debug.Log(
                $"[SaveManager] 전체 탐험률: {CurrentData.progress}%"
            );
        }
        // 지도 아이콘 저장
        MapIconManager iconManager =
            FindFirstObjectByType<MapIconManager>(
                FindObjectsInactive.Include
            );

        if (iconManager != null)
        {
            CurrentData.mapIconData =
                iconManager.ExportAllIcons();
        }
        // 기존 JSON 저장 함수 사용
        SaveGame();

        Debug.Log(
            $"[SaveManager] 진행 상태 저장 완료 - " +
            $"복귀 위치: {CurrentData.sceneName}, " +
            $"Point: {CurrentData.savePointID}"
        );

        return true;
    }

}