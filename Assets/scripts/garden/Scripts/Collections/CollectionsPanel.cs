using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Панель со всеми коллекциями.
///
/// На вход получает список семян, префаб коллекции (CollectionView)
/// и префаб базового элемента (ColectionObject). Для каждого переданного
/// семени создаётся отдельная коллекция внутри Content.
///
/// Коллекции собираются динамически в зависимости от количества семян.
/// </summary>
public class CollectionsPanel : MonoBehaviour
{
    [Header("Данные")]
    [Tooltip("Семена, для которых нужно создать коллекции. Можно передать через SetSeeds().")]
    [SerializeField] private List<SeedItem> seeds = new List<SeedItem>();

    [Header("Префабы")]
    [Tooltip("Префаб объекта коллекции со скриптом CollectionView.")]
    [SerializeField] private CollectionView collectionPrefab;

    [Tooltip("Префаб базового элемента коллекции со скриптом ColectionObject. " +
             "Если задан, передаётся в каждую создаваемую коллекцию.")]
    [SerializeField] private ColectionObject elementPrefab;

    [Header("Контейнер")]
    [Tooltip("Куда создавать коллекции. Если пусто — дочерний объект Content.")]
    [SerializeField] private RectTransform content;

    [Header("Поведение")]
    [Tooltip("Пересобирать коллекции при включении объекта.")]
    [SerializeField] private bool rebuildOnEnable = true;

    [Tooltip("Пропускать пустые ссылки на семена.")]
    [SerializeField] private bool skipNullSeeds = true;

    [Tooltip("Не создавать дублирующиеся коллекции для одного и того же SeedItem.")]
    [SerializeField] private bool uniqueSeedsOnly = true;

    private readonly List<CollectionView> _views = new List<CollectionView>();
    private readonly List<SeedItem> _seeds = new List<SeedItem>();
    private readonly HashSet<SeedItem> _seenSeeds = new HashSet<SeedItem>();
    private bool _seedsInitialized;
    private bool _built;

    /// <summary>Текущий список семян панели.</summary>
    public IReadOnlyList<SeedItem> Seeds => _seeds;

    /// <summary>Созданные представления коллекций.</summary>
    public IReadOnlyList<CollectionView> Views => _views;

    private void Awake()
    {
        ResolveContent();
        SyncSeedsFromInspector();
    }

    private void OnEnable()
    {
        if (rebuildOnEnable || !_built)
            Rebuild();
    }

    /// <summary>
    /// Задаёт список семян и пересобирает панель.
    /// </summary>
    public void SetSeeds(IEnumerable<SeedItem> newSeeds)
    {
        _seeds.Clear();

        if (newSeeds != null)
            _seeds.AddRange(newSeeds);

        // Список задан явно — инспектор больше не должен его перезаписывать.
        _seedsInitialized = true;
        Rebuild();
    }

    /// <summary>
    /// Задаёт префабы, используемые при создании коллекций.
    /// </summary>
    public void SetPrefabs(CollectionView newCollectionPrefab, ColectionObject newElementPrefab)
    {
        collectionPrefab = newCollectionPrefab;
        elementPrefab = newElementPrefab;
    }

    /// <summary>
    /// Пересобирает коллекции по текущему списку семян.
    /// Существующие представления переиспользуются, лишние скрываются.
    /// </summary>
    public void Rebuild()
    {
        RectTransform container = ResolveContent();
        if (container == null) return;

        if (collectionPrefab == null)
        {
            Debug.LogError("[CollectionsPanel] Не назначен collectionPrefab.", this);
            return;
        }

        // Если список ещё не инициализирован из кода, берём значения из инспектора.
        if (!_seedsInitialized)
            SyncSeedsFromInspector();

        int used = 0;
        HashSet<SeedItem> seen = null;
        if (uniqueSeedsOnly)
        {
            _seenSeeds.Clear();
            seen = _seenSeeds;
        }

        for (int i = 0; i < _seeds.Count; i++)
        {
            SeedItem seed = _seeds[i];

            if (skipNullSeeds && seed == null) continue;
            if (seen != null && seed != null && !seen.Add(seed)) continue;

            CollectionView view = GetView(container, used++);
            view.gameObject.SetActive(true);
            view.name = "Collection_" + GetSeedName(seed, used - 1);

            if (elementPrefab != null)
                view.SetElementPrefab(elementPrefab);

            view.SetSeed(seed);
        }

        for (int i = used; i < _views.Count; i++)
        {
            CollectionView view = _views[i];
            if (view != null)
                view.gameObject.SetActive(false);
        }

        _built = true;
    }

    /// <summary>Скрывает все созданные коллекции.</summary>
    public void ClearViews()
    {
        for (int i = 0; i < _views.Count; i++)
        {
            CollectionView view = _views[i];
            if (view != null)
                view.gameObject.SetActive(false);
        }
    }

    /// <summary>Полностью уничтожает созданные коллекции.</summary>
    public void DestroyViews()
    {
        for (int i = 0; i < _views.Count; i++)
        {
            CollectionView view = _views[i];
            if (view == null) continue;

            if (Application.isPlaying)
                Destroy(view.gameObject);
            else
                DestroyImmediate(view.gameObject);
        }

        _views.Clear();
        _built = false;
    }

    private void SyncSeedsFromInspector()
    {
        _seeds.Clear();

        if (seeds != null)
            _seeds.AddRange(seeds);

        _seedsInitialized = true;
    }

    private CollectionView GetView(RectTransform container, int index)
    {
        while (_views.Count <= index)
            _views.Add(CreateView(container));

        CollectionView existing = _views[index];
        if (existing == null)
        {
            // Представление могло быть уничтожено — пересоздаём и кэшируем заново.
            existing = CreateView(container);
            _views[index] = existing;
        }

        return existing;
    }

    private CollectionView CreateView(RectTransform container)
    {
        return Instantiate(collectionPrefab, container, false);
    }

    private static string GetSeedName(SeedItem seed, int index)
    {
        if (seed == null) return "Empty_" + index;
        if (!string.IsNullOrWhiteSpace(seed.name)) return seed.name.Trim();
        return "Seed_" + index;
    }

    private RectTransform ResolveContent()
    {
        if (content != null) return content;

        Transform found = transform.Find("Content");
        if (found != null)
            content = found as RectTransform;

        if (content == null)
            content = GetComponent<RectTransform>();

        if (content == null)
            Debug.LogError("[CollectionsPanel] Не назначен Content и не найден дочерний объект Content.", this);

        return content;
    }
}
