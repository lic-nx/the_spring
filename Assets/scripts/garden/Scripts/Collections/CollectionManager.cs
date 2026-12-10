// using System;
// using System.Collections.Generic;
// using UnityEngine;
// using YG;

// /// <summary>
// /// Учёт выращенных цветов и прогресса коллекций. Каждая коллекция — это
// /// отдельная строка в UI и отдельная награда за полный сбор.
// ///
// /// В коллекцию перетаскиваются ассеты SeedItem. Каждый вариант из
// /// seed.growthConditionsList становится отдельной записью CollectionEntry,
// /// поэтому выращивание конкретного варианта открывает именно его.
// /// Цветок при полном росте сам вызывает RegisterGrownFlower(this).
// /// </summary>
// [DefaultExecutionOrder(-40)]
// public sealed class CollectionManager : MonoBehaviour
// {
//     public static CollectionManager Instance
//     {
//         get
//         {
//             EnsureExists();
//             return _instance;
//         }
//     }
//     private static CollectionManager _instance;

//     /// <summary>Вызван, когда в коллекцию добавлена запись выращенного цветка.</summary>
//     public event Action<CollectionEntry> OnEntryCollected;

//     /// <summary>Вызван, когда коллекция собрана и награда выдана.</summary>
//     public event Action<CollectionDefinition> OnCollectionCompleted;

//     /// <summary>Любое изменение прогресса коллекций (для обновления UI).</summary>
//     public event Action OnCollectionChanged;

//     [Header("Коллекции")]
//     [Tooltip("Если список пуст, коллекции загружаются из Resources/Collections.")]
//     [SerializeField] private List<CollectionDefinition> collections = new List<CollectionDefinition>();

//     private readonly List<CollectionDefinition> _collections = new List<CollectionDefinition>();
//     private readonly HashSet<string> _collectedEntryIds = new HashSet<string>();
//     private readonly HashSet<string> _claimedCollectionIds = new HashSet<string>();
//     private readonly Dictionary<string, CollectionEntry> _entryById = new Dictionary<string, CollectionEntry>();
//     private readonly Dictionary<string, SeedItem> _seedById = new Dictionary<string, SeedItem>();
//     private bool _initialized;

//     private void Awake()
//     {
//         if (_instance != null && _instance != this)
//         {
//             Destroy(gameObject);
//             return;
//         }

//         _instance = this;
//         // DontDestroyOnLoad работает только с корневыми объектами.
//         if (transform.parent == null) DontDestroyOnLoad(gameObject);
//         Initialize();
//     }

//     private void OnDestroy()
//     {
//         if (_instance == this) _instance = null;
//     }

//     /// <summary>Создаёт менеджер, если его нет на сцене.</summary>
//     public static void EnsureExists()
//     {
//         if (_instance != null) return;

//         CollectionManager existing = FindObjectOfType<CollectionManager>();
//         if (existing != null)
//         {
//             _instance = existing;
//             existing.Initialize();
//             return;
//         }

//         GameObject managerObject = new GameObject("CollectionManager");
//         _instance = managerObject.AddComponent<CollectionManager>();
//         _instance.Initialize();
//     }

//     private void Initialize()
//     {
//         if (_initialized) return;
//         _initialized = true;

//         if (collections == null) collections = new List<CollectionDefinition>();

//         if (collections.Count == 0)
//         {
//             CollectionDefinition[] fromResources = Resources.LoadAll<CollectionDefinition>("Collections");
//             if (fromResources != null && fromResources.Length > 0)
//                 collections.AddRange(fromResources);
//         }

//         if (collections.Count == 0)
//         {
//             // Позволяет держать ассеты коллекций в любом месте Resources.
//             CollectionDefinition[] allResources = Resources.LoadAll<CollectionDefinition>(string.Empty);
//             if (allResources != null && allResources.Length > 0)
//                 collections.AddRange(allResources);
//         }

//         _collections.Clear();
//         _entryById.Clear();
//         _seedById.Clear();

//         if (collections.Count == 0)
//             Debug.LogWarning("[CollectionManager] Коллекции не настроены. Добавьте ассеты в список collections или в Resources/Collections.");

//         HashSet<string> knownCollectionIds = new HashSet<string>();
//         foreach (CollectionDefinition collection in collections)
//         {
//             if (collection == null || !knownCollectionIds.Add(collection.Id)) continue;
//             _collections.Add(collection);

//             // На случай, если seed.growthConditionsList менялся после прошлой игры.
//             collection.RebuildEntries();

//             IReadOnlyList<CollectionEntry> entries = collection.Entries;
//             for (int i = 0; i < entries.Count; i++)
//             {
//                 CollectionEntry entry = entries[i];
//                 if (entry == null || string.IsNullOrEmpty(entry.Id)) continue;

//                 if (!_entryById.ContainsKey(entry.Id))
//                     _entryById.Add(entry.Id, entry);

//                 if (!_seedById.ContainsKey(entry.seed.Id))
//                     _seedById.Add(entry.seed.Id, entry.seed);
//             }
//         }
//     }

//     // ===== Учёт выращенных цветов =====

//     /// <summary>Добавляет полностью выращенный цветок в подходящую коллекцию.</summary>
//     public bool RegisterGrownFlower(Flower flower)
//     {
//         if (flower == null || !flower.IsFullyGrown) return false;

//         Initialize();

//         // Обычный путь: цветок хранит прямую ссылку на свой SeedItem.
//         SeedItem seed = flower.Seed;

//         // Fallback для загруженных цветов, где известен только ID семени.
//         if (seed == null)
//             seed = ResolveSeed(flower.SeedId);

//         if (seed == null) return false;

//         string id = CollectionEntry.BuildId(seed, flower.Conditions);
//         CollectionEntry entry;
//         if (!_entryById.TryGetValue(id, out entry) && flower.Conditions != null)
//         {
//             // Если в коллекции семя описано без привязки к варианту.
//             _entryById.TryGetValue(CollectionEntry.BuildId(seed, null), out entry);
//         }

//         return entry != null && RegisterEntry(entry);
//     }

//     /// <summary>Добавляет запись напрямую (например, из отладочного меню).</summary>
//     public bool RegisterSeed(SeedItem seed, GrowthConditions variant = null)
//     {
//         if (seed == null) return false;

//         Initialize();

//         string id = CollectionEntry.BuildId(seed, variant);
//         CollectionEntry entry;
//         if (!_entryById.TryGetValue(id, out entry) && variant != null)
//             _entryById.TryGetValue(CollectionEntry.BuildId(seed, null), out entry);

//         return entry != null && RegisterEntry(entry);
//     }

//     private bool RegisterEntry(CollectionEntry entry)
//     {
//         if (entry == null || string.IsNullOrEmpty(entry.Id)) return false;

//         if (!_collectedEntryIds.Add(entry.Id)) return false;

//         Debug.Log($"[CollectionManager] '{entry.Id}' добавлено в коллекцию.");
//         OnEntryCollected?.Invoke(entry);

//         CheckCollections();
//         OnCollectionChanged?.Invoke();
//         SaveState();
//         return true;
//     }

//     private SeedItem ResolveSeed(string seedId)
//     {
//         if (string.IsNullOrWhiteSpace(seedId)) return null;

//         SeedItem seed;
//         return _seedById.TryGetValue(seedId.Trim(), out seed) ? seed : null;
//     }

//     /// <summary>
//     /// Проверяет уже растущие в саду цветы. Нужна для сохранений,
//     /// где выращенные цветы ещё не были отмечены в коллекции.
//     /// </summary>
//     public void SyncWithGarden()
//     {
//         Initialize();

//         Flower[] flowers = FindObjectsOfType<Flower>();
//         foreach (Flower flower in flowers)
//         {
//             if (flower != null && flower.IsFullyGrown)
//                 RegisterGrownFlower(flower);
//         }
//     }

//     // ===== Завершение коллекций =====

//     private void CheckCollections()
//     {
//         for (int i = 0; i < _collections.Count; i++)
//         {
//             CollectionDefinition collection = _collections[i];
//             if (_claimedCollectionIds.Contains(collection.Id)) continue;
//             if (!IsCollectionComplete(collection)) continue;

//             _claimedCollectionIds.Add(collection.Id);
//             Debug.Log($"[CollectionManager] Коллекция '{collection.Title}' собрана! Награда выдана.");

//             if (collection.Reward != null)
//                 collection.Reward.Grant();

//             OnCollectionCompleted?.Invoke(collection);
//         }
//     }

//     private bool IsCollectionComplete(CollectionDefinition collection)
//     {
//         if (collection == null) return false;

//         IReadOnlyList<CollectionEntry> entries = collection.Entries;
//         if (entries.Count == 0) return false;

//         for (int i = 0; i < entries.Count; i++)
//         {
//             CollectionEntry entry = entries[i];
//             if (entry == null || string.IsNullOrEmpty(entry.Id)) continue;
//             if (!_collectedEntryIds.Contains(entry.Id)) return false;
//         }
//         return true;
//     }

//     // ===== API для UI =====

//     public IReadOnlyList<CollectionDefinition> Collections
//     {
//         get
//         {
//             Initialize();
//             return _collections;
//         }
//     }

//     public bool IsCollected(CollectionEntry entry)
//     {
//         if (entry == null || string.IsNullOrEmpty(entry.Id)) return false;
//         Initialize();
//         return _collectedEntryIds.Contains(entry.Id);
//     }

//     public int GetCollectedCount(CollectionDefinition collection)
//     {
//         if (collection == null) return 0;
//         Initialize();

//         int count = 0;
//         IReadOnlyList<CollectionEntry> entries = collection.Entries;
//         for (int i = 0; i < entries.Count; i++)
//         {
//             if (entries[i] != null && _collectedEntryIds.Contains(entries[i].Id)) count++;
//         }
//         return count;
//     }

//     /// <summary>True, если за коллекцию уже выдана награда.</summary>
//     public bool IsCollectionCompleted(CollectionDefinition collection)
//     {
//         if (collection == null) return false;
//         Initialize();
//         return _claimedCollectionIds.Contains(collection.Id);
//     }

//     // ===== Сохранение / загрузка =====

//     public CollectionSaveData GetSaveData()
//     {
//         Initialize();
//         return new CollectionSaveData
//         {
//             version = 2,
//             collectedEntryIds = new List<string>(_collectedEntryIds),
//             claimedCollectionIds = new List<string>(_claimedCollectionIds)
//         };
//     }

//     public void ApplySave(CollectionSaveData data)
//     {
//         Initialize();

//         _collectedEntryIds.Clear();
//         _claimedCollectionIds.Clear();

//         // Старый формат не конвертируем: начинаем с чистого листа.
//         if (data != null && data.version >= 2)
//         {
//             AddIds(_collectedEntryIds, data.collectedEntryIds);
//             AddIds(_claimedCollectionIds, data.claimedCollectionIds);
//         }

//         OnCollectionChanged?.Invoke();
//     }

//     private static void AddIds(HashSet<string> target, List<string> source)
//     {
//         if (source == null) return;
//         foreach (string id in source)
//         {
//             if (!string.IsNullOrWhiteSpace(id)) target.Add(id.Trim());
//         }
//     }

//     public void SaveState()
//     {
//         if (GameSaveManager.IsLoading) return;
//         if (GameSaveManager.Instance != null)
//             GameSaveManager.Instance.SaveCollectionState();
//     }
// }
