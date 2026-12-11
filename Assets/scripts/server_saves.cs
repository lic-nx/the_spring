using System.Collections.Generic;
using UnityEngine;

namespace YG
{
    [System.Serializable]
    public class ZoneSaveData
    {
        public string zoneId;
        public string potSpriteName;
    }

    [System.Serializable]
    public class PotSaveData
    {
        public string potId;
        public string spriteName;
        public string zoneId;
        public Vector3 position;
        public bool isOccupied;
        public string flowerId;
    }

    [System.Serializable]
    public class FlowerSaveData
    {
        public string flowerId;
        public string seedId;
        public string prefabName;
        public string spriteName;
        public int currentStageIndex;
        public float timeSinceLastWatering;
        public float timeSinceLastSunGeneration;
        public bool needWater;
        public bool needFertilize;
        public bool isFullyGrown;
        public bool maturityPresentationDismissed;
        public int careEventCount;
        public string growthConditionsName;
        public bool hasGivenSun;
    }

    [System.Serializable]
    public class GardenSaveData
    {
        public List<PotSaveData> pots = new List<PotSaveData>();
        public List<FlowerSaveData> flowers = new List<FlowerSaveData>();
        public long lastSaveUtcTicks;
    }

    [System.Serializable]
    public class InventorySlotData
    {
        public string seedId;
        public int quantity;
    }

    [System.Serializable]
    public class CollectedFlowerSaveData
    {
        public string entryId;
        public int count;
    }

    [System.Serializable]
    public class CollectionSaveData
    {
        // Версия 3: считаем срезанные цветы (entryId + count).
        // Данные версий 1 и 2 не применяются — они не учитывали срезку.
        public int version = 3;
        public List<string> collectedEntryIds = new List<string>();
        public List<string> claimedCollectionIds = new List<string>();
        public List<CollectedFlowerSaveData> collectedFlowers = new List<CollectedFlowerSaveData>();
    }

    public partial class SavesYG
    {
        public int UnlockedLevel = 1;
        public int CompletedLevel = 0;
        public int MusicEnabled = 1;
        public int ReachedIndex = 0;
        public bool EffectMusicEnabled = true;
        public int Coins = 500;

        
        public List<ZoneSaveData> occupiedZones = new List<ZoneSaveData>();
        public GardenSaveData gardenData;

        public List<InventorySlotData> inventory = new List<InventorySlotData>();
        public CollectionSaveData collectionData = new CollectionSaveData();
    }
}
