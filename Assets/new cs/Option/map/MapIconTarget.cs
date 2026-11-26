using UnityEngine;

public enum MapIconType
{
    SavePoint,
    LymphGate,
    DroppedCell
}

public class MapIconTarget : MonoBehaviour
{
    [Header("Icon Settings")]
    [SerializeField] private MapIconType iconType;
    [SerializeField] private Sprite iconSprite;

    [Header("Position")]
    [SerializeField] private Vector2 worldOffset;

    [Header("Size")]
    [SerializeField]
    private Vector2 iconSize =
        new Vector2(40f, 40f);

    public MapIconType IconType => iconType;
    public Sprite IconSprite => iconSprite;
    public Vector2 IconSize => iconSize;

    public Vector2 WorldPosition =>
        (Vector2)transform.position + worldOffset;
}