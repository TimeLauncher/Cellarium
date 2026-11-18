
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public class LoadingManager : MonoBehaviour
{
    [Header("Game Session")]
    [SerializeField] private GameSessionRoot gameSessionPrefab;

    private void Start()
    {
        Time.timeScale = 1f;

        if (SceneLoader.nextSceneName == "maintitle")
        {
            CleanupGameObjects();
        }
        else
        {
            PrepareGameSession();
        }

        StartCoroutine(LoadAsync());
    }



    private void PrepareGameSession()
    {
        // 1. 기존 GameSessionRoot가 있는지 확인
        bool isNewSession = GameSessionRoot.Instance == null;

        // 2. GameSessionRoot가 없을 때만 새로 생성
        if (isNewSession)
        {
            if (gameSessionPrefab == null)
            {
                Debug.LogError(
                    "[LoadingManager] GameSessionRoot Prefab이 없습니다."
                );
                return;
            }

            Instantiate(gameSessionPrefab);
        }

        // 3. 기존 세션이면 포그를 다시 불러오지 않음
        // 일반 씬 이동 중 탐험 기록이 초기화되는 것 방지
        if (!isNewSession)
            return;

        // 4. 저장된 데이터 확인
        if (SaveManager.Instance == null ||
            SaveManager.Instance.CurrentData == null)
            return;

        var fogData = SaveManager.Instance.CurrentData.mapFogData;

        // 새 게임 또는 저장된 포그가 없으면 복원하지 않음
        if (fogData == null || fogData.Count == 0)
            return;

        // 5. 비활성화된 MapPanel에서도 매니저 검색
        MapFogSaveManager fogManager =
            FindFirstObjectByType<MapFogSaveManager>(
                FindObjectsInactive.Include
            );

        // 6. 저장된 포그 복원
        if (fogManager != null)
        {
            fogManager.ImportAllFog(fogData);

            Debug.Log("[LoadingManager] 지도 탐험 기록 복원 완료");
        }
        else
        {
            Debug.LogWarning(
                "[LoadingManager] MapFogSaveManager를 찾지 못했습니다."
            );
        }
    }



    private void CleanupGameObjects()
    {
        if (GameSessionRoot.Instance != null)
        {
            Destroy(GameSessionRoot.Instance.gameObject);

            Debug.Log("[LoadingManager] GameSessionRoot 정리 완료");
        }
    }

    private IEnumerator LoadAsync()
    {
        yield return new WaitForSeconds(0.5f);

        AsyncOperation operation =
            SceneManager.LoadSceneAsync(SceneLoader.nextSceneName);

        operation.allowSceneActivation = false;

        while (operation.progress < 0.9f)
        {
            yield return null;
        }

        yield return new WaitForSeconds(0.5f);

        operation.allowSceneActivation = true;
    }
}
