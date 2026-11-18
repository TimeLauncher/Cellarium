
using UnityEngine;
using TMPro;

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

    private void OnEnable()
    {
        RefreshUI();
    }

    public void RefreshUI()
    {
        if (SaveManager.Instance == null)
            return;

        SaveData data = SaveManager.Instance.GetSaveData(slotIndex);

        bool hasSave = data != null;

        if (savedSlotObject != null)
            savedSlotObject.SetActive(hasSave);

        if (emptySlotObject != null)
            emptySlotObject.SetActive(!hasSave);

        if (!hasSave)
            return;

        if (sceneNameText != null)
            sceneNameText.text = data.sceneName;

        if (progressText != null)
            progressText.text = $"{data.progress}%";

        if (cellCurrencyText != null)
            cellCurrencyText.text = data.cellCurrency.ToString();

        if (darkCellCurrencyText != null)
            darkCellCurrencyText.text = data.darkCellCurrency.ToString();

        if (fissionCountText != null)
            fissionCountText.text = data.maxFissionCount.ToString();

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
}
