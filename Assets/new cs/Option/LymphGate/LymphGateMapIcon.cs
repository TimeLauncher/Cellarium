using UnityEngine;
using UnityEngine.UI;

public class LymphGateMapIcon : MonoBehaviour
{
    public string GateId { get; private set; }
    public string SceneName { get; private set; }

    private Image iconImage;

    private Vector3 originalScale;
    private Color originalColor;

    private bool isSelected;

    public RectTransform RectTransform =>
        transform as RectTransform;

    public bool IsSelected => isSelected;

    public bool IsCurrentGate
    {
        get
        {
            LymphGate current = PauseMenu.CurrentLymphGate;

            return current != null &&
                   current.GateId == GateId &&
                   current.SceneName == SceneName;
        }
    }

    public void Initialize(
        string gateId,
        string sceneName,
        Image image)
    {
        GateId = gateId;
        SceneName = sceneName;

        iconImage = image;

        originalScale = transform.localScale;
        originalColor = iconImage.color;
    }

    public void SetSelected(bool selected)
    {
        isSelected = selected;

        if (iconImage == null)
            return;

        transform.localScale = selected
            ? originalScale * 1.3f
            : originalScale;

        iconImage.color = selected
            ? Color.yellow
            : originalColor;
    }

    private void OnDisable()
    {
        SetSelected(false);
    }
}