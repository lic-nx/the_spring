using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Отображение одной коллекции.
///
/// На вход получает SeedItem. Для каждого варианта из
/// seed.growthConditionsList создаётся копия базового префаба
/// (объекта с ColectionObject) внутри контейнера Content.
///
/// Пример: SeedItem «Роза» с вариантами «Роза» и «Красная роза»
/// даст две ячейки в Content.
/// </summary>
public class CollectionView : MonoBehaviour
{
    [Header("Данные")]
    [Tooltip("SeedItem, варианты которого нужно показать. Можно передать через SetSeed().")]
    [SerializeField] private SeedItem seed;

    [Header("Ссылки")]
    [Tooltip("Префаб базового элемента коллекции со скриптом ColectionObject.")]
    [SerializeField] private ColectionObject elementPrefab;

    [Tooltip("Куда создавать ячейки. Если пусто — дочерний объект Content.")]
    [SerializeField] private RectTransform content;

    [Header("Награда")]
    [Tooltip("Поле ввода, в которое записывается название семени. Перетащите сюда TMP Input Field.")]
    [SerializeField] private TMP_Text seedNameInput;

    [Tooltip("Обычное текстовое поле для названия семени. Используется, если поле ввода не назначено.")]
    [SerializeField] private TMP_Text seedNameText;

    [Tooltip("Кнопка выдачи награды. По нажатию выдаёт семя, название которого указано в поле.")]
    [SerializeField] private Button rewardButton;

    [Tooltip("Сколько семян выдавать за одно нажатие.")]
    [SerializeField, Min(1)] private int rewardAmount = 1;

    private readonly List<ColectionObject> _elements = new List<ColectionObject>();
    private readonly Dictionary<string, SeedItem> _seedLookup =
        new Dictionary<string, SeedItem>(StringComparer.OrdinalIgnoreCase);
    private bool _seedLookupBuilt;
    private bool _subscribed;

    /// <summary>Текущий SeedItem коллекции.</summary>
    public SeedItem Seed => seed;

    private void Awake()
    {
        UpdateSeedNameField();
    }

    private void OnEnable()
    {
        BindRewardButton();
        EnsureSubscribed();
        if (seed != null) Refresh();
    }

    private void OnDisable()
    {
        if (rewardButton != null)
            rewardButton.onClick.RemoveListener(GrantReward);

        if (!_subscribed) return;

        FlowerCollectionManager collections = FlowerCollectionManager.ExistingInstance;
        if (collections != null)
            collections.OnCollectionChanged -= OnCollectionChanged;

        _subscribed = false;
    }

    /// <summary>
    /// Задаёт SeedItem и пересоздаёт/обновляет отображение его вариантов.
    /// </summary>
    public void SetSeed(SeedItem newSeed)
    {
        seed = newSeed;
        EnsureSubscribed();
        UpdateSeedNameField();
        Refresh();
    }

    /// <summary>
    /// Задаёт префаб базового элемента коллекции, из которого создаются ячейки вариантов.
    /// </summary>
    public void SetElementPrefab(ColectionObject newElementPrefab)
    {
        elementPrefab = newElementPrefab;
    }

    /// <summary>
    /// Выдаёт пользователю награду: семя, название которого указано в поле.
    /// Если поле пустое, берётся семя текущей коллекции.
    /// </summary>
    public void GrantReward()
    {
        FlowerCollectionManager collections = FlowerCollectionManager.Instance;
        if (collections == null || seed == null)
        {
            Debug.LogWarning("[CollectionView] Коллекция не инициализирована — награда не выдана.", this);
            return;
        }

        // Порядок важен: если награда уже была получена, коллекция не считается
        // собранной, поэтому проверку награды нужно делать до проверки полноты.
        if (collections.IsCollectionClaimed(seed))
        {
            Debug.LogWarning($"[CollectionView] Награда за коллекцию '{seed.name}' уже получена.", this);
            return;
        }

        if (!collections.IsCollectionComplete(seed))
        {
            Debug.LogWarning($"[CollectionView] Коллекция '{seed.name}' ещё не собрана — награда не выдана.", this);
            return;
        }

        string seedName = ReadSeedName();
        SeedItem reward = ResolveSeedByName(seedName);

        if (reward == null)
        {
            Debug.LogWarning($"[CollectionView] Семя '{seedName}' не найдено — награда не выдана.", this);
            return;
        }

        if (InventoryManager.Instance == null)
        {
            Debug.LogError("[CollectionView] InventoryManager недоступен — награда не выдана.", this);
            return;
        }

        if (!collections.ClaimCollection(seed)) return;

        int amount = Mathf.Max(1, rewardAmount);
        InventoryManager.Instance.AddItem(reward, amount);
        Debug.Log($"[CollectionView] Выдана награда: '{reward.name}' x{amount}.", this);

        UpdateRewardButton();
    }

    private void BindRewardButton()
    {
        if (rewardButton == null) return;

        // Защита от повторной подписки, если метод вызван несколько раз.
        rewardButton.onClick.RemoveListener(GrantReward);
        rewardButton.onClick.AddListener(GrantReward);
    }

    /// <summary>Пишет название текущего семени в текстовое поле.</summary>
    private void UpdateSeedNameField()
    {
        string seedName = seed != null ? seed.name : string.Empty;

        if (seedNameInput != null) seedNameInput.text = seedName;
        if (seedNameText != null) seedNameText.text = seedName;
    }

    /// <summary>Название семени из поля ввода или текстового поля. Если пусто — имя текущего семени.</summary>
    private string ReadSeedName()
    {
        string value = seedNameInput != null
            ? seedNameInput.text
            : (seedNameText != null ? seedNameText.text : null);

        if (!string.IsNullOrWhiteSpace(value)) return value.Trim();
        return seed != null ? seed.name : string.Empty;
    }

    /// <summary>Ищет SeedItem по названию: текущая коллекция, панель коллекций, магазин, все ассеты.</summary>
    private SeedItem ResolveSeedByName(string seedName)
    {
        if (string.IsNullOrWhiteSpace(seedName)) return null;

        string value = seedName.Trim();
        if (MatchesName(seed, value)) return seed;

        CollectionsPanel panel = GetComponentInParent<CollectionsPanel>();
        if (panel != null && panel.Seeds != null)
        {
            IReadOnlyList<SeedItem> panelSeeds = panel.Seeds;
            for (int i = 0; i < panelSeeds.Count; i++)
            {
                if (MatchesName(panelSeeds[i], value)) return panelSeeds[i];
            }
        }

        Shop shop = Shop.Instance;
        if (shop != null && shop.availableSeedsForSale != null)
        {
            List<SeedItem> shopSeeds = shop.availableSeedsForSale;
            for (int i = 0; i < shopSeeds.Count; i++)
            {
                if (MatchesName(shopSeeds[i], value)) return shopSeeds[i];
            }
        }

        return FindSeedInAssets(value);
    }

    /// <summary>
    /// Поиск по всем загруженным ассетам SeedItem. Индекс строится один раз,
    /// чтобы не вызывать Resources.FindObjectsOfTypeAll при каждой награде.
    /// </summary>
    private SeedItem FindSeedInAssets(string value)
    {
        if (!_seedLookupBuilt)
        {
            _seedLookupBuilt = true;

            SeedItem[] all = Resources.FindObjectsOfTypeAll<SeedItem>();
            for (int i = 0; i < all.Length; i++)
                IndexSeed(all[i]);
        }

        return _seedLookup.TryGetValue(value, out SeedItem found) ? found : null;
    }

    private void IndexSeed(SeedItem item)
    {
        if (item == null) return;

        AddLookupKey(item.name, item);
        AddLookupKey(item.Id, item);
        AddLookupKey(((UnityEngine.Object)item).name, item);
    }

    private void AddLookupKey(string key, SeedItem item)
    {
        if (string.IsNullOrWhiteSpace(key)) return;

        string trimmed = key.Trim();
        if (!_seedLookup.ContainsKey(trimmed))
            _seedLookup.Add(trimmed, item);
    }

    private static bool MatchesName(SeedItem item, string value)
    {
        if (item == null || string.IsNullOrWhiteSpace(value)) return false;

        return string.Equals(item.name, value, StringComparison.OrdinalIgnoreCase)
            || string.Equals(item.Id, value, StringComparison.OrdinalIgnoreCase)
            || string.Equals(((UnityEngine.Object)item).name, value, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Заполняет Content ячейками по вариантам текущего SeedItem.
    /// Существующие ячейки переиспользуются, лишние скрываются.
    /// </summary>
    public void Refresh()
    {
        RectTransform container = ResolveContent();
        if (container == null) return;

        if (elementPrefab == null)
        {
            Debug.LogError("[CollectionView] Не назначен elementPrefab.", this);
            return;
        }

        List<GrowthConditions> variants = seed != null ? seed.growthConditionsList : null;

        int used = 0;
        if (variants != null)
        {
            for (int i = 0; i < variants.Count; i++)
            {
                GrowthConditions variant = variants[i];
                if (variant == null) continue;

                ColectionObject element = GetElement(container, used++);
                element.gameObject.SetActive(true);
                element.name = "CollectionElement_" + variant.name;

                Sprite sprite = GetSprite(variant);
                int count = ResolveCount(variant);

                element.SetData(sprite, count);
            }
        }

        for (int i = used; i < _elements.Count; i++)
        {
            ColectionObject element = _elements[i];
            if (element != null)
                element.gameObject.SetActive(false);
        }

        UpdateRewardButton();
    }

    /// <summary>
    /// Кнопка награды активна, когда коллекция собрана. Проверять «награда уже
    /// получена» отдельно не нужно: после получения коллекция перестаёт быть
    /// собранной (цветы расходуются), поэтому IsCollectionClaimed здесь всегда false.
    /// </summary>
    private void UpdateRewardButton()
    {
        if (rewardButton == null) return;

        FlowerCollectionManager collections = FlowerCollectionManager.Instance;
        rewardButton.interactable = collections != null
            && seed != null
            && collections.IsCollectionComplete(seed);
    }

    private ColectionObject GetElement(RectTransform container, int index)
    {
        while (_elements.Count <= index)
            _elements.Add(CreateElement(container));

        ColectionObject element = _elements[index];
        if (element == null)
        {
            // Ячейка могла быть уничтожена — пересоздаём и кэшируем заново.
            element = CreateElement(container);
            _elements[index] = element;
        }

        return element;
    }

    private ColectionObject CreateElement(RectTransform container)
    {
        return Instantiate(elementPrefab, container, false);
    }

    /// <summary>Последний спрайт роста варианта. Если его нет — иконка семени.</summary>
    private Sprite GetSprite(GrowthConditions variant)
    {
        Sprite[] stages = variant.StageSprites;
        if (stages != null)
        {
            for (int i = stages.Length - 1; i >= 0; i--)
            {
                if (stages[i] != null) return stages[i];
            }
        }

        return seed != null ? seed.seedSprite : null;
    }

    /// <summary>
    /// Количество для ячейки — сколько цветов этого варианта уже выращено
    /// и срезано. Семена в инвентаре не учитываются.
    /// </summary>
    protected virtual int ResolveCount(GrowthConditions variant)
    {
        if (seed == null) return 0;

        FlowerCollectionManager collections = FlowerCollectionManager.Instance;
        return collections != null ? collections.GetCollectedCount(seed, variant) : 0;
    }

    private RectTransform ResolveContent()
    {
        if (content != null) return content;

        Transform found = transform.Find("Content");
        if (found != null) content = found as RectTransform;

        if (content == null) content = GetComponent<RectTransform>();

        if (content == null)
            Debug.LogError("[CollectionView] Не назначен Content и не найден дочерний объект Content.", this);

        return content;
    }

    private void EnsureSubscribed()
    {
        if (_subscribed) return;

        FlowerCollectionManager collections = FlowerCollectionManager.Instance;
        if (collections == null) return;

        collections.OnCollectionChanged += OnCollectionChanged;
        _subscribed = true;
    }

    private void OnCollectionChanged()
    {
        if (seed != null) Refresh();
    }
}
