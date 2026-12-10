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
    private SeedItem _seed;
    private bool _subscribed;

    /// <summary>Текущий SeedItem коллекции.</summary>
    public SeedItem Seed => _seed;

    private void Awake()
    {
        // SeedItem, назначенный в инспекторе.
        _seed = seed;
        UpdateSeedNameField();
        BindRewardButton();
    }

    private void OnEnable()
    {
        BindRewardButton();
        EnsureSubscribed();
        if (_seed != null) Refresh();
    }

    private void OnDisable()
    {
        if (rewardButton != null)
            rewardButton.onClick.RemoveListener(GrantReward);

        if (!_subscribed) return;

        InventoryManager inventory = InventoryManager.Instance;
        if (inventory != null)
        {
            inventory.OnItemQuantityChanged -= OnItemQuantityChanged;
            inventory.OnInventoryRefreshed -= OnInventoryRefreshed;
        }

        _subscribed = false;
    }

    /// <summary>
    /// Задаёт SeedItem и пересоздаёт/обновляет отображение его вариантов.
    /// </summary>
    public void SetSeed(SeedItem newSeed)
    {
        seed = newSeed;
        _seed = newSeed;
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

        int amount = Mathf.Max(1, rewardAmount);
        InventoryManager.Instance.AddItem(reward, amount);
        Debug.Log($"[CollectionView] Выдана награда: '{reward.name}' x{amount}.", this);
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
        string seedName = _seed != null ? _seed.name : string.Empty;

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
        return _seed != null ? _seed.name : string.Empty;
    }

    /// <summary>Ищет SeedItem по названию: текущая коллекция, панель коллекций, магазин, все ассеты.</summary>
    private SeedItem ResolveSeedByName(string seedName)
    {
        if (string.IsNullOrWhiteSpace(seedName)) return null;

        string value = seedName.Trim();
        if (MatchesName(_seed, value)) return _seed;

        CollectionsPanel panel = GetComponentInParent<CollectionsPanel>();
        if (panel != null && panel.Seeds != null)
        {
            for (int i = 0; i < panel.Seeds.Count; i++)
            {
                if (MatchesName(panel.Seeds[i], value)) return panel.Seeds[i];
            }
        }

        if (Shop.Instance != null && Shop.Instance.availableSeedsForSale != null)
        {
            List<SeedItem> shopSeeds = Shop.Instance.availableSeedsForSale;
            for (int i = 0; i < shopSeeds.Count; i++)
            {
                if (MatchesName(shopSeeds[i], value)) return shopSeeds[i];
            }
        }

        // Отладочный поиск по всем загруженным ассетам SeedItem.
        SeedItem[] all = Resources.FindObjectsOfTypeAll<SeedItem>();
        for (int i = 0; i < all.Length; i++)
        {
            if (MatchesName(all[i], value)) return all[i];
        }

        return null;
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

        List<GrowthConditions> variants = _seed != null ? _seed.growthConditionsList : null;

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
            _elements[i].gameObject.SetActive(false);
    }

    private ColectionObject GetElement(RectTransform container, int index)
    {
        while (_elements.Count <= index)
        {
            ColectionObject element = Instantiate(elementPrefab, container);
            element.transform.SetParent(container, false);
            _elements.Add(element);
        }

        return _elements[index];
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

        return _seed != null ? _seed.seedSprite : null;
    }

    /// <summary>
    /// Количество для ячейки. Инвентарь считает количество по SeedItem,
    /// поэтому все варианты одного семени получают одно и то же значение.
    /// При необходимости переопределите метод в наследнике.
    /// </summary>
    protected virtual int ResolveCount(GrowthConditions variant)
    {
        if (_seed == null) return 0;

        InventoryManager inventory = InventoryManager.Instance;
        return inventory != null ? inventory.GetQuantity(_seed) : 0;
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

        InventoryManager inventory = InventoryManager.Instance;
        if (inventory == null) return;

        inventory.OnItemQuantityChanged += OnItemQuantityChanged;
        inventory.OnInventoryRefreshed += OnInventoryRefreshed;
        _subscribed = true;
    }

    private void OnItemQuantityChanged(SeedItem changedSeed, int quantity)
    {
        if (_seed == null || changedSeed != _seed) return;
        Refresh();
    }

    private void OnInventoryRefreshed()
    {
        if (_seed != null) Refresh();
    }
}
