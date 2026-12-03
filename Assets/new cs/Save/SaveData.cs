using System;
using System.Collections.Generic;

[Serializable]
public class WorldStateSaveEntry
{
    public WorldCategory category;
    public List<string> ids = new List<string>();
}

[Serializable]
public class MapFogSaveEntry
{
    public string sceneName;
    public string fogData;
}
[Serializable]
public class MapIconSaveEntry
{
    public string sceneName;
    public MapIconType iconType;

    public float normalizedX;
    public float normalizedY;

    public float sizeX;
    public float sizeY;

    public string gateId;
}


public class SaveData
{
    // =========================
    // 세이브 슬롯 기본 정보
    // =========================

    // 플레이 시간 (초 단위)
    public float playTime;

    // 마지막으로 저장한 날짜/시간
    public string lastSaveTime;


    // =========================
    // 현재 진행 위치
    // =========================

    // 저장 당시 씬 이름
    // 예: "Heart A00", "Heart A01"
    public string sceneName;

    // 마지막 세이브 포인트의 고유 ID
    public string savePointID;


    // =========================
    // 플레이어 데이터
    // =========================

    public int currentHP;
    public int maxHP;

    public int cellCurrency;
    public int darkCellCurrency;
    public int maxFissionCount;
    public bool fissionUnlocked;


    // =========================
    // 게임 진행도
    // =========================

    // 필요하면 나중에 구체적인 진행 데이터로 변경
    public int progress;


    // =========================
    // 월드 상태
    public List<WorldStateSaveEntry> worldStates =
        new List<WorldStateSaveEntry>();
    // =========================

    // 완료된 이벤트 ID
    public List<string> completedEvents = new List<string>();

    // 획득한 아이템 ID
    public List<string> collectedItems = new List<string>();

    // 처치된 보스 ID
    public List<string> defeatedBosses = new List<string>();

    public List<MapFogSaveEntry> mapFogData =
        new List<MapFogSaveEntry>();
   
    public List<MapIconSaveEntry> mapIconData =
    new List<MapIconSaveEntry>();





    // =========================
    // 생성자
    // =========================

    public SaveData()
    {
        playTime = 0f;
        lastSaveTime = "";

        sceneName = "Heart A00";
        savePointID = "";

        currentHP = 0;
        maxHP = 0;

        cellCurrency = 0;
        darkCellCurrency = 0;
        maxFissionCount = 0;
        fissionUnlocked = false;

        progress = 0;
    }
}