using System;
using System.Collections.Generic;
using UnityEngine;
using YG;

/// <summary>
/// Учёт срезанных цветов для коллекций.
///
/// В отличие от инвентаря (который хранит семена), этот менеджер считает
/// именно собранные цветы: цветок попадает в коллекцию только после того,
/// как его вырастили и срезали лопаткой.
///
/// Ключ записи: SeedItem.Id, а если у семени есть вариант роста —
/// SeedItem.Id + "::" + GrowthConditions.name.
/// </summary>
[DefaultExecutionOrder(-45)]
public sealed class FlowerCollectionManager : MonoBehaviour
{
    public static FlowerCollectionManager Instance
    {
        get
        {
            if (_instance == null) EnsureExists();
            return _instance;
        }
    }

    private static FlowerCollectionManager _instance;
    private static bool _applicationQuitting;

    /// <summary>Уже созданный менеджер или null. В отличие от Instance не создаёт объект.</summary>
    public static FlowerCollectionManager ExistingInstance => _instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        _instance = null;
        _applicationQuitting = false;
    }

    /// <summary>Любое изменение коллекций (для обновления UI).</summary>
    public event Action OnCollectionChanged;

    private readonly Dictionary<string, int> _counts = new Dictionary<string, int>();
    private readonly HashSet<string> _claimedCollections = new HashSet<string>();

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }

        _instance = this;
        if (transform.parent == null) DontDestroyOnLoad(gameObject);
    }

    private void OnDestroy()
    {
        if (_instance == this) _instance = null;
    }

    /// <summary>Создаёт менеджер, если его ещё нет на сцене.</summary>
    public static void EnsureExists()
    {
        if (_instance != null || _applicationQuitting) return;

        FlowerCollectionManager existing = FindAnyObjectByType<FlowerCollectionManager>();
        if (existing != null)
        {
            _instance = existing;
            return;
        }

        GameObject managerObject = new GameObject("FlowerCollectionManager");
        _instance = managerObject.AddComponent<FlowerCollectionManager>();
    }

    private void OnApplicationQuit()
    {
        _applicationQuitting = true;
    }

    // ===== Учёт срезанных цветов =====

    /// <summary>
    /// Добавляет срезанный цветок в коллекцию. Цветок должен быть полностью
    /// выращен — иначе он не считается собранным.
    /// </summary>
    public bool RegisterCollectedFlower(Flower flower)
    {
        if (flower == null || !flower.IsFullyGrown) return false;

        SeedItem seed = flower.Seed;
        string seedId = seed != null ? seed.Id : flower.SeedId;
        return RegisterCollectedFlower(seedId, flower.Conditions);
    }

    /// <summary>Добавляет один цветок указанного типа/варианта в коллекцию.</summary>
    public bool RegisterCollectedFlower(string seedId, GrowthConditions variant)
    {
        string entryId = BuildEntryId(seedId, variant);
        if (string.IsNullOrEmpty(entryId)) return false;

        int collected = _counts.TryGetValue(entryId, out int current) ? current + 1 : 1;
        _counts[entryId] = collected;

        Debug.Log($"[FlowerCollectionManager] В коллекцию добавлен цветок '{entryId}'. Всего: {collected}.");

        OnCollectionChanged?.Invoke();
        SaveState();
        return true;
    }

    /// <summary>Сколько цветов указанного варианта уже срезано и добавлено в коллекцию.</summary>
    public int GetCollectedCount(SeedItem seed, GrowthConditions variant)
    {
        return GetCollectedCount(seed != null ? seed.Id : null, variant);
    }

    /// <summary>Сколько цветов указанного варианта уже срезано и добавлено в коллекцию.</summary>
    public int GetCollectedCount(string seedId, GrowthConditions variant)
    {
        string entryId = BuildEntryId(seedId, variant);
        if (string.IsNullOrEmpty(entryId)) return 0;

        return _counts.TryGetValue(entryId, out int count) ? Mathf.Max(0, count) : 0;
    }

    /// <summary>
    /// Коллекция собрана, когда для каждого варианта семени срезан хотя бы
    /// один цветок. Если вариантов нет, достаточно одного цветка этого семени.
    /// </summary>
    public bool IsCollectionComplete(SeedItem seed)
    {
        if (seed == null) return false;

        List<GrowthConditions> variants = seed.growthConditionsList;
        if (variants == null || variants.Count == 0)
            return GetCollectedCount(seed, null) > 0;

        bool hasVariants = false;
        for (int i = 0; i < variants.Count; i++)
        {
            GrowthConditions variant = variants[i];
            if (variant == null) continue;

            hasVariants = true;
            if (GetCollectedCount(seed, variant) <= 0) return false;
        }

        return hasVariants;
    }

    /// <summary>
    /// True, если награда за коллекцию уже была получена.
    /// Для повторяемых коллекций (после расходования цветов) это означает,
    /// что коллекция сейчас не собрана заново.
    /// </summary>
    public bool IsCollectionClaimed(SeedItem seed)
    {
        if (seed == null) return false;

        string id = BuildEntryId(seed, null);
        return !string.IsNullOrEmpty(id)
            && _claimedCollections.Contains(id)
            && !IsCollectionComplete(seed);
    }

    /// <summary>
    /// Выдаёт награду за коллекцию и расходует по одному срезанному цветку
    /// каждого варианта. После этого счётчики уменьшаются, и коллекцию можно
    /// собрать снова, когда появятся новые цветы.
    /// </summary>
    public bool ClaimCollection(SeedItem seed)
    {
        if (!IsCollectionComplete(seed)) return false;

        // Нормализуем идентификатор так же, как в IsCollectionClaimed и в сохранении.
        string collectionId = BuildEntryId(seed, null);
        if (string.IsNullOrEmpty(collectionId)) return false;

        ConsumeCollectionFlowers(seed);
        _claimedCollections.Add(collectionId);

        Debug.Log($"[FlowerCollectionManager] Награда за коллекцию '{collectionId}' получена. Цветы коллекции расходованы.");

        OnCollectionChanged?.Invoke();
        SaveState();
        return true;
    }

    /// <summary>
    /// Уменьшает счётчик каждого варианта коллекции на 1.
    /// </summary>
    private void ConsumeCollectionFlowers(SeedItem seed)
    {
        if (seed == null) return;

        List<GrowthConditions> variants = seed.growthConditionsList;
        if (variants == null || variants.Count == 0)
        {
            DecrementCount(BuildEntryId(seed, null));
            return;
        }

        bool hasVariants = false;
        for (int i = 0; i < variants.Count; i++)
        {
            GrowthConditions variant = variants[i];
            if (variant == null) continue;

            hasVariants = true;
            DecrementCount(BuildEntryId(seed, variant));
        }

        if (!hasVariants)
            DecrementCount(BuildEntryId(seed, null));
    }

    private void DecrementCount(string entryId)
    {
        if (string.IsNullOrEmpty(entryId)) return;
        if (!_counts.TryGetValue(entryId, out int current) || current <= 0) return;

        int next = current - 1;
        if (next <= 0)
            _counts.Remove(entryId);
        else
            _counts[entryId] = next;
    }

    // ===== Ключи записей =====

    public static string BuildEntryId(SeedItem seed, GrowthConditions variant)
    {
        return BuildEntryId(seed != null ? seed.Id : null, variant);
    }

    public static string BuildEntryId(string seedId, GrowthConditions variant)
    {
        if (string.IsNullOrWhiteSpace(seedId)) return string.Empty;

        string id = seedId.Trim();
        if (variant == null) return id;

        string variantId = variant.name != null ? variant.name.Trim() : string.Empty;
        return string.IsNullOrEmpty(variantId) ? id : id + "::" + variantId;
    }

    // ===== Сохранение / загрузка =====

    public CollectionSaveData GetSaveData()
    {
        CollectionSaveData data = new CollectionSaveData
        {
            version = 3,
            collectedEntryIds = new List<string>(_counts.Count),
            claimedCollectionIds = new List<string>(_claimedCollections),
            collectedFlowers = new List<CollectedFlowerSaveData>(_counts.Count)
        };

        foreach (KeyValuePair<string, int> pair in _counts)
        {
            if (string.IsNullOrEmpty(pair.Key) || pair.Value <= 0) continue;

            // Дублируем ключи в старом поле, чтобы прогресс можно было прочитать
            // старой версией кода.
            data.collectedEntryIds.Add(pair.Key);
            data.collectedFlowers.Add(new CollectedFlowerSaveData
            {
                entryId = pair.Key,
                count = pair.Value
            });
        }

        return data;
    }

    public void ApplySave(CollectionSaveData data)
    {
        _counts.Clear();
        _claimedCollections.Clear();

        // Сохранения до версии 3 считали собранным просто выращенный цветок
        // (а текущая тестовая версия — вообще количество семян). Такой прогресс
        // не соответствует новой механике «вырастить и срезать», поэтому
        // начинаем учёт заново.
        if (data != null && data.version >= 3)
        {
            if (data.collectedFlowers != null)
            {
                for (int i = 0; i < data.collectedFlowers.Count; i++)
                {
                    CollectedFlowerSaveData entry = data.collectedFlowers[i];
                    if (entry == null || string.IsNullOrWhiteSpace(entry.entryId) || entry.count <= 0) continue;

                    string entryId = entry.entryId.Trim();
                    _counts[entryId] = _counts.TryGetValue(entryId, out int current)
                        ? current + entry.count
                        : entry.count;
                }
            }

            AddIds(_claimedCollections, data.claimedCollectionIds);
        }

        OnCollectionChanged?.Invoke();
    }

    private static void AddIds(HashSet<string> target, List<string> source)
    {
        if (source == null) return;

        for (int i = 0; i < source.Count; i++)
        {
            if (!string.IsNullOrWhiteSpace(source[i])) target.Add(source[i].Trim());
        }
    }

    public void SaveState()
    {
        if (GameSaveManager.IsLoading) return;
        if (GameSaveManager.Instance != null)
            GameSaveManager.Instance.SaveCollectionState();
    }
}
