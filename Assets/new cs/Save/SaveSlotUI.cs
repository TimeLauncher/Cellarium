
using UnityEngine;
using TMPro;
using UnityEngine.UI;
public class SaveSlotUI : MonoBehaviour
{
    [Header("Slot Settings")]
    [SerializeField] private int slotIndex = 1;

    [Header("Text UI")]
    [SerializeField] private TMP_Text sceneNameText;
    [SerializeField] private TMP_Text progressText;
    [SerializeField] private TMP_Text cellCurrencyText;
    [SerializeField] private TMP_Text darkCellCurrencyText;
    [SerializeField] private TMP_Text fissionCountText;
    [SerializeField] private TMP_Text playTimeText;
    [SerializeField] private TMP_Text lastSaveTimeText;

    [Header("Slot Objects")]
    [SerializeField] private GameObject savedSlotObject;
    [SerializeField] private GameObject emptySlotObject;
    [Header("분열체 아이콘")]
    [SerializeField] private Image[] fissionIcons;

    private void Start()
    {
        RefreshUI();
    }

    public void RefreshUI()
    {
        Debug.Log($"[SaveSlotUI] 슬롯 {slotIndex} 확인 시작");

        if (SaveManager.Instance == null)
        {
            Debug.LogError("[SaveSlotUI] SaveManager가 없습니다.");
            return;
        }

        SaveData data = SaveManager.Instance.GetSaveData(slotIndex);

        bool hasSave = data != null;

        Debug.Log($"[SaveSlotUI] 슬롯 {slotIndex} 저장 데이터 존재: {hasSave}");

        if (savedSlotObject != null)
            savedSlotObject.SetActive(hasSave);

        if (emptySlotObject != null)
            emptySlotObject.SetActive(!hasSave);

        if (!hasSave)
            return;

        if (sceneNameText != null)
            sceneNameText.text = GetRegionName(data.sceneName);

        if (progressText != null)
            progressText.text = $"{data.progress}%";

        if (cellCurrencyText != null)
            cellCurrencyText.text = data.cellCurrency.ToString();

        if (darkCellCurrencyText != null)
            darkCellCurrencyText.text = data.darkCellCurrency.ToString();

        if (fissionCountText != null)
            fissionCountText.text = data.maxFissionCount.ToString();
       
        UpdateFissionIcons(data);

        if (playTimeText != null)
        {
            int totalSeconds = Mathf.FloorToInt(data.playTime);
            int hours = totalSeconds / 3600;
            int minutes = (totalSeconds % 3600) / 60;
            int seconds = totalSeconds % 60;

            playTimeText.text =
                $"{hours:00}:{minutes:00}:{seconds:00}";
        }

        if (lastSaveTimeText != null)
            lastSaveTimeText.text = data.lastSaveTime;
    }
    private void UpdateFissionIcons(SaveData data)
    {
        int count = data.fissionUnlocked
            ? data.maxFissionCount
            : 0;

        for (int i = 0; i < fissionIcons.Length; i++)
        {
            if (fissionIcons[i] != null)
            {
                fissionIcons[i].gameObject.SetActive(i < count);
            }
        }
    }
    private string GetRegionName(string sceneName)
    {
        if (string.IsNullOrEmpty(sceneName))
            return "알 수 없는 지역";

        if (sceneName == "Heart A00")
            return "어둠의 안식처";

        if (sceneName.StartsWith("Heart A"))
        {
            string areaNumber =
                sceneName.Substring("Heart A".Length);

            if (int.TryParse(areaNumber, out int number))
            {
                if (number >= 1 && number <= 13)
                    return "심장";
            }
        }

        return sceneName;
    }
}
