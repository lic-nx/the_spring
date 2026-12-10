// using System;
// using System.Collections.Generic;
// using UnityEngine;

// /// <summary>Награда за полный сбор коллекции.</summary>
// [Serializable]
// public sealed class CollectionReward
// {
//     [Min(0)] public int currency;
//     public List<SeedItem> seeds = new List<SeedItem>();

//     /// <summary>Выдаётся один раз — в момент завершения коллекции.</summary>
//     public void Grant()
//     {
//         if (currency > 0)
//         {
//             if (CurrencyManager.Instance != null)
//                 CurrencyManager.Instance.AddCurrency(currency);
//             else
//                 Debug.LogError("[CollectionReward] CurrencyManager недоступен — валюта не начислена.");
//         }

//         if (seeds == null) return;
//         foreach (SeedItem seed in seeds)
//         {
//             if (seed == null) continue;

//             if (InventoryManager.Instance != null)
//                 InventoryManager.Instance.AddItem(seed, 1);
//             else
//                 Debug.LogError("[CollectionReward] InventoryManager недоступен — семя не выдано.");
//         }
//     }
// }

// /// <summary>
// /// Одна запись коллекции: семя + конкретный вариант выращивания.
// /// variant == null означает «любой вариант этого семени».
// /// Отдельным ScriptableObject не является — данных SeedItem достаточно.
// /// </summary>
// [Serializable]
// public sealed class CollectionEntry
// {
//     public SeedItem seed;
//     public GrowthConditions variant;

//     /// <summary>Стабильный ключ записи в сохранении.</summary>
//     public string Id => BuildId(seed, variant);

//     public string DisplayName => seed != null
//         ? (string.IsNullOrWhiteSpace(seed.name) ? seed.Id : seed.name.Trim())
//         : string.Empty;

//     public Sprite Icon => seed != null ? seed.seedSprite : null;

//     public static string BuildId(SeedItem seed, GrowthConditions variant)
//     {
//         if (seed == null) return string.Empty;

//         string seedId = seed.Id;
//         if (string.IsNullOrEmpty(seedId)) return string.Empty;

//         string variantId = variant != null && !string.IsNullOrWhiteSpace(variant.name)
//             ? variant.name.Trim()
//             : string.Empty;

//         return string.IsNullOrEmpty(variantId) ? seedId : seedId + "::" + variantId;
//     }
// }

// /// <summary>
// /// Одна коллекция — отдельная строка в UI. В неё перетаскиваются ассеты SeedItem.
// /// Каждый вариант из growthConditionsList автоматически становится отдельной
// /// записью коллекции, поэтому одного семени достаточно, чтобы описать всю коллекцию.
// /// </summary>
// [CreateAssetMenu(fileName = "Collection", menuName = "Garden/Collections/Collection")]
// public sealed class CollectionDefinition : ScriptableObject
// {
//     [Header("Идентификация")]
//     [Tooltip("Стабильный ключ коллекции в сохранении. По умолчанию — имя ассета.")]
//     [SerializeField] private string id;

//     [Header("Отображение")]
//     [SerializeField] private string title;
//     [SerializeField] private Sprite icon;

//     [Header("Семена коллекции")]
//     [Tooltip("Перетащите ассеты SeedItem. Все их варианты из growthConditionsList попадут в коллекцию автоматически.")]
//     [SerializeField] private List<SeedItem> flowers = new List<SeedItem>();

//     [Header("Награда")]
//     [Tooltip("Выдаётся один раз, когда собраны все варианты коллекции.")]
//     [SerializeField] private CollectionReward reward = new CollectionReward();

//     private List<CollectionEntry> _entries = new List<CollectionEntry>();
//     private bool _entriesBuilt;

//     public string Id => string.IsNullOrWhiteSpace(id) ? name : id.Trim();

//     public string Title => string.IsNullOrWhiteSpace(title) ? name : title;

//     public Sprite Icon => icon;

//     public CollectionReward Reward => reward;

//     public IReadOnlyList<SeedItem> Seeds
//     {
//         get
//         {
//             if (flowers == null) flowers = new List<SeedItem>();
//             return flowers;
//         }
//     }

//     /// <summary>Развёрнутые записи: по одной на каждый вариант семени.</summary>
//     public IReadOnlyList<CollectionEntry> Entries
//     {
//         get
//         {
//             if (!_entriesBuilt) RebuildEntries();
//             return _entries;
//         }
//     }

//     /// <summary>Сколько вариантов нужно собрать. Некорректные записи не считаются.</summary>
//     public int RequiredCount
//     {
//         get
//         {
//             int count = 0;
//             IReadOnlyList<CollectionEntry> entries = Entries;
//             for (int i = 0; i < entries.Count; i++)
//             {
//                 if (!string.IsNullOrEmpty(entries[i].Id)) count++;
//             }
//             return count;
//         }
//     }

//     /// <summary>Пересобирает записи после изменения семян в инспекторе.</summary>
//     public void RebuildEntries()
//     {
//         _entriesBuilt = true;
//         _entries = new List<CollectionEntry>();

//         IReadOnlyList<SeedItem> seeds = Seeds;
//         for (int i = 0; i < seeds.Count; i++)
//         {
//             SeedItem seed = seeds[i];
//             if (seed == null || string.IsNullOrEmpty(seed.Id)) continue;

//             List<GrowthConditions> variants = seed.growthConditionsList;
//             int before = _entries.Count;

//             if (variants != null)
//             {
//                 HashSet<string> seen = new HashSet<string>();
//                 for (int v = 0; v < variants.Count; v++)
//                 {
//                     GrowthConditions variant = variants[v];
//                     if (variant == null || string.IsNullOrWhiteSpace(variant.name)) continue;

//                     string variantId = variant.name.Trim();
//                     if (!seen.Add(variantId)) continue;

//                     _entries.Add(new CollectionEntry { seed = seed, variant = variant });
//                 }
//             }

//             // Нет валидных вариантов — считаем семя целиком, без привязки к варианту.
//             if (_entries.Count == before)
//                 _entries.Add(new CollectionEntry { seed = seed });
//         }
//     }

//     private void OnValidate()
//     {
//         if (flowers == null) flowers = new List<SeedItem>();
//         if (reward == null) reward = new CollectionReward();
//         RebuildEntries();
//     }
// }
