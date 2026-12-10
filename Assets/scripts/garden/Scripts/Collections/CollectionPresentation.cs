// using System.Collections.Generic;
// using TMPro;
// using UnityEngine;
// using UnityEngine.UI;

// /// <summary>
// /// Заполняет переданный Content карточками коллекций по тому же принципу,
// /// по которому Shop раскладывает семена: сетка GridLayoutGroup, пул
// /// переиспользуемых карточек и ContentSizeFitter для скролла.
// /// Панель, заголовок, кнопку закрытия и ScrollRect компонент не создаёт —
// /// всё это настраивается в сцене.
// ///
// /// Одна карточка = одна коллекция:
// ///   подпись типа цветов,
// ///   ряд ячеек по числу вариантов этой коллекции,
// ///   прогресс и награда за сбор целиком.
// /// Пока вариант не собран, ячейка закрыта замком; после сбора показывается
// /// последний спрайт роста соответствующего GrowthConditions.
// /// </summary>
// public sealed class CollectionPresentation : MonoBehaviour
// {
//     private static readonly Color Dark = new Color(0.30f, 0.16f, 0.16f, 1f);
//     private static readonly Color Brown = new Color(0.45f, 0.25f, 0.1f, 1f);
//     private static readonly Color Green = new Color(0.1f, 0.45f, 0.1f, 1f);
//     private static readonly Color CompletedFrame = new Color(0.78f, 0.94f, 0.78f, 1f);

//     [Header("UI")]
//     [Tooltip("Viewport со ScrollRect. Если пусто — берётся viewport у ScrollRect на этом объекте.")]
//     [SerializeField] private RectTransform viewport;

//     [Tooltip("Куда добавлять карточки. Если пусто — дочерний объект Content у Viewport.")]
//     [SerializeField] private RectTransform content;

//     [Tooltip("Если задано, Open/Close/Toggle управляют этим объектом, а не объектом со скриптом.")]
//     [SerializeField] private GameObject panel;

//     [Header("Раскладка (как семена в магазине)")]
//     [Tooltip("Сколько карточек стоит в одном ряду.")]
//     [SerializeField, Min(1)] private int columns = 2;

//     [Tooltip("Размер одной карточки коллекции.")]
//     [SerializeField] private Vector2 cardSize = new Vector2(450f, 260f);

//     [Tooltip("Зазор между карточками по горизонтали и вертикали.")]
//     [SerializeField] private Vector2 cardSpacing = new Vector2(16f, 16f);

//     [SerializeField] private RectOffset cardPadding = new RectOffset(24, 24, 16, 16);

//     [Header("Ячейки цветов")]
//     [SerializeField] private Vector2 flowerCellSize = new Vector2(96f, 96f);
//     [SerializeField] private float cellSpacing = 12f;

//     [Tooltip("Фон карточки и ячейки. Если пусто — Resources/UI/UI_Rectangle.")]
//     [SerializeField] private Sprite cellSprite;

//     [Header("Текст")]
//     [SerializeField] private float labelHeight = 36f;
//     [SerializeField] private float rewardHeight = 32f;
//     [SerializeField] private float textInset = 8f;

//     private const float ProgressHeight = 24f;
//     private const float IconSize = 48f;

//     private CollectionManager _manager;
//     private Sprite _lockSprite;
//     private Sprite _frameSprite;

//     private List<CollectionCard> _cardPool = new List<CollectionCard>();
//     private bool _poolReady;

//     private sealed class CollectionCard
//     {
//         public RectTransform Root;
//         public Image Frame;
//         public Image Icon;
//         public TextMeshProUGUI Title;
//         public RectTransform Flowers;
//         public TextMeshProUGUI Progress;
//         public TextMeshProUGUI Reward;
//         public readonly List<FlowerCell> Cells = new List<FlowerCell>();
//     }

//     private sealed class FlowerCell
//     {
//         public RectTransform Root;
//         public Image Flower;
//         public Image Lock;
//     }

//     private void OnEnable()
//     {
//         _manager = CollectionManager.Instance;
//         _manager.OnCollectionChanged += Refresh;
//         Refresh();
//     }

//     private void OnDisable()
//     {
//         if (_manager != null)
//             _manager.OnCollectionChanged -= Refresh;
//     }

//     public void Open()
//     {
//         Target.SetActive(true);
//     }

//     public void Close()
//     {
//         Target.SetActive(false);
//     }

//     public void Toggle()
//     {
//         Target.SetActive(!Target.activeSelf);
//     }

//     private GameObject Target => panel != null ? panel : gameObject;

//     /// <summary>Перерисовывает карточки в Content. Вызывается автоматически при изменениях коллекций.</summary>
//     public void Refresh()
//     {
//         // После перезагрузки домена Unity field initializer может не выполниться.
//         if (_cardPool == null) _cardPool = new List<CollectionCard>();

//         if (content == null && !TryResolveContent()) return;
//         if (_manager == null) _manager = CollectionManager.Instance;

//         if (_lockSprite == null) _lockSprite = Resources.Load<Sprite>("UI/UI_Lock");
//         _frameSprite = cellSprite != null ? cellSprite : Resources.Load<Sprite>("UI/UI_Rectangle");

//         EnsureGrid();

//         // Как в Shop: карточки создаём один раз и дальше только переиспользуем.
//         if (!_poolReady)
//         {
//             for (int i = content.childCount - 1; i >= 0; i--)
//                 Destroy(content.GetChild(i).gameObject);
//             _cardPool.Clear();
//             _poolReady = true;
//         }

//         IReadOnlyList<CollectionDefinition> collections = _manager.Collections;
//         int used = 0;

//         if (collections.Count == 0)
//         {
//             UpdateCard(GetCard(used++), null);
//         }
//         else
//         {
//             for (int i = 0; i < collections.Count; i++)
//             {
//                 CollectionDefinition collection = collections[i];
//                 if (collection == null) continue;
//                 UpdateCard(GetCard(used++), collection);
//             }
//         }

//         for (int i = used; i < _cardPool.Count; i++)
//             _cardPool[i].Root.gameObject.SetActive(false);

//         ApplyContentHeight(used);
//     }

//     private bool TryResolveContent()
//     {
//         if (viewport == null)
//         {
//             ScrollRect scroll = GetComponent<ScrollRect>();
//             if (scroll != null) viewport = scroll.viewport;
//         }

//         if (viewport != null)
//         {
//             Transform found = viewport.Find("Content");
//             if (found != null) content = found as RectTransform;
//         }

//         // Если скрипт висит прямо на Content, а Viewport не назначен.
//         if (content == null && viewport == null)
//             content = GetComponent<RectTransform>();

//         if (content == null)
//             Debug.LogError("[CollectionPresentation] Назначьте Viewport или Content в инспекторе.", this);

//         return content != null;
//     }

//     private void EnsureGrid()
//     {
//         GridLayoutGroup grid = content.GetComponent<GridLayoutGroup>();
//         if (grid == null) grid = content.gameObject.AddComponent<GridLayoutGroup>();

//         grid.padding = cardPadding;
//         grid.cellSize = cardSize;
//         grid.spacing = cardSpacing;
//         grid.startCorner = GridLayoutGroup.Corner.UpperLeft;
//         grid.startAxis = GridLayoutGroup.Axis.Horizontal;
//         grid.childAlignment = TextAnchor.UpperLeft;
//         grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
//         grid.constraintCount = Mathf.Max(1, columns);

//         ContentSizeFitter fitter = content.GetComponent<ContentSizeFitter>();
//         if (fitter == null) fitter = content.gameObject.AddComponent<ContentSizeFitter>();
//         fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
//         fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
//     }

//     private void ApplyContentHeight(int cardCount)
//     {
//         int rowCount = Mathf.CeilToInt(cardCount / (float)Mathf.Max(1, columns));
//         float height = cardPadding != null ? cardPadding.vertical : 0f;
//         height += rowCount * cardSize.y;
//         height += Mathf.Max(0, rowCount - 1) * cardSpacing.y;

//         Vector2 size = content.sizeDelta;
//         size.y = Mathf.Max(200f, height);
//         content.sizeDelta = size;
//     }

//     private CollectionCard GetCard(int index)
//     {
//         while (_cardPool.Count <= index)
//             _cardPool.Add(BuildCard());

//         CollectionCard card = _cardPool[index];
//         card.Root.gameObject.SetActive(true);
//         return card;
//     }

//     private CollectionCard BuildCard()
//     {
//         GameObject cardObject = new GameObject("CollectionCard",
//             typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
//         cardObject.layer = content.gameObject.layer;
//         cardObject.transform.SetParent(content, false);

//         RectTransform root = (RectTransform)cardObject.transform;
//         root.anchorMin = root.anchorMax = root.pivot = new Vector2(0.5f, 0.5f);
//         root.sizeDelta = cardSize;

//         Image frame = cardObject.GetComponent<Image>();
//         frame.sprite = _frameSprite;
//         frame.color = Color.white;
//         frame.raycastTarget = false;

//         float innerWidth = Mathf.Max(80f, cardSize.x - textInset * 2f);
//         float titleY = cardSize.y / 2f - labelHeight / 2f - textInset;
//         float rewardY = -cardSize.y / 2f + rewardHeight / 2f + textInset;
//         float progressY = rewardY + rewardHeight / 2f + ProgressHeight / 2f + 4f;
//         float flowersTop = titleY - labelHeight / 2f - 4f;
//         float flowersBottom = progressY + ProgressHeight / 2f + 4f;
//         float flowersHeight = Mathf.Max(40f, flowersTop - flowersBottom);

//         Image icon = CreateImage(root, "Icon", null,
//             new Vector2(-innerWidth / 2f + IconSize / 2f, titleY),
//             new Vector2(IconSize, IconSize), Color.white);
//         icon.preserveAspect = true;

//         TextMeshProUGUI title = CreateText(root, "Title", string.Empty,
//             new Vector2(0f, titleY), new Vector2(innerWidth, labelHeight), 24f, Dark,
//             TextAlignmentOptions.Center);

//         RectTransform flowers = CreateRect("Flowers", root);
//         flowers.anchorMin = flowers.anchorMax = flowers.pivot = new Vector2(0.5f, 0.5f);
//         flowers.anchoredPosition = new Vector2(0f, (flowersTop + flowersBottom) / 2f);
//         flowers.sizeDelta = new Vector2(innerWidth, flowersHeight);

//         HorizontalLayoutGroup layout = flowers.gameObject.AddComponent<HorizontalLayoutGroup>();
//         layout.spacing = cellSpacing;
//         layout.childAlignment = TextAnchor.MiddleCenter;
//         layout.childControlWidth = false;
//         layout.childControlHeight = false;
//         layout.childForceExpandWidth = false;
//         layout.childForceExpandHeight = false;

//         TextMeshProUGUI progress = CreateText(root, "Progress", string.Empty,
//             new Vector2(0f, progressY), new Vector2(innerWidth, ProgressHeight), 20f, Brown,
//             TextAlignmentOptions.Center);

//         TextMeshProUGUI reward = CreateText(root, "Reward", string.Empty,
//             new Vector2(0f, rewardY), new Vector2(innerWidth, rewardHeight), 20f, Brown,
//             TextAlignmentOptions.Center);

//         return new CollectionCard
//         {
//             Root = root,
//             Frame = frame,
//             Icon = icon,
//             Title = title,
//             Flowers = flowers,
//             Progress = progress,
//             Reward = reward
//         };
//     }

//     private void UpdateCard(CollectionCard card, CollectionDefinition collection)
//     {
//         card.Root.gameObject.SetActive(true);

//         if (collection == null)
//         {
//             card.Icon.gameObject.SetActive(false);
//             card.Title.text = "Коллекции не настроены";
//             card.Progress.text = string.Empty;
//             card.Reward.text = string.Empty;
//             card.Frame.color = Color.white;
//             UpdateFlowerCells(card, null);
//             return;
//         }

//         Sprite iconSprite = collection.Icon;
//         card.Icon.sprite = iconSprite;
//         card.Icon.enabled = iconSprite != null;
//         card.Icon.gameObject.SetActive(iconSprite != null);

//         float innerWidth = Mathf.Max(80f, cardSize.x - textInset * 2f);
//         float titleWidth = iconSprite != null ? innerWidth - IconSize - textInset : innerWidth;
//         card.Title.rectTransform.sizeDelta = new Vector2(titleWidth, labelHeight);
//         card.Title.rectTransform.anchoredPosition = new Vector2(
//             iconSprite != null ? (IconSize + textInset) / 2f : 0f,
//             card.Title.rectTransform.anchoredPosition.y);
//         card.Title.text = collection.Title;

//         int required = collection.RequiredCount;
//         int collected = _manager.GetCollectedCount(collection);
//         card.Progress.text = required > 0 ? $"{collected} / {required}" : "— / —";

//         bool completed = _manager.IsCollectionCompleted(collection);
//         card.Reward.text = completed ? "Награда получена" : RewardText(collection.Reward);
//         card.Reward.color = completed ? Green : Brown;
//         card.Frame.color = completed ? CompletedFrame : Color.white;

//         UpdateFlowerCells(card, collection.Entries);
//     }

//     private void UpdateFlowerCells(CollectionCard card, IReadOnlyList<CollectionEntry> entries)
//     {
//         int used = 0;

//         if (entries != null)
//         {
//             for (int i = 0; i < entries.Count; i++)
//             {
//                 CollectionEntry entry = entries[i];
//                 if (entry == null || string.IsNullOrEmpty(entry.Id)) continue;

//                 FlowerCell cell;
//                 if (used < card.Cells.Count)
//                 {
//                     cell = card.Cells[used];
//                 }
//                 else
//                 {
//                     cell = BuildFlowerCell(card.Flowers);
//                     card.Cells.Add(cell);
//                 }

//                 cell.Root.name = "Flower_" + entry.Id;
//                 cell.Root.gameObject.SetActive(true);

//                 bool isCollected = _manager.IsCollected(entry);
//                 Sprite finalSprite = isCollected ? GetFinalSprite(entry) : null;
//                 bool showFlower = isCollected && finalSprite != null;

//                 cell.Flower.sprite = finalSprite;
//                 cell.Flower.enabled = showFlower;
//                 cell.Flower.gameObject.SetActive(showFlower);
//                 cell.Lock.gameObject.SetActive(!isCollected);

//                 used++;
//             }
//         }

//         for (int i = used; i < card.Cells.Count; i++)
//             card.Cells[i].Root.gameObject.SetActive(false);
//     }

//     private FlowerCell BuildFlowerCell(Transform parent)
//     {
//         GameObject cellObject = new GameObject("Flower", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
//         cellObject.layer = parent.gameObject.layer;
//         cellObject.transform.SetParent(parent, false);

//         RectTransform cellRect = (RectTransform)cellObject.transform;
//         cellRect.anchorMin = cellRect.anchorMax = cellRect.pivot = new Vector2(0.5f, 0.5f);
//         cellRect.sizeDelta = flowerCellSize;

//         Image frame = cellObject.GetComponent<Image>();
//         frame.sprite = _frameSprite;
//         frame.color = Color.white;
//         frame.raycastTarget = false;

//         Image flower = CreateImage(cellObject.transform, "Flower", null, Vector2.zero,
//             flowerCellSize - new Vector2(8f, 8f), Color.white);
//         Image lockOverlay = CreateImage(cellObject.transform, "Lock", _lockSprite, Vector2.zero,
//             flowerCellSize - new Vector2(8f, 8f), Color.white);

//         return new FlowerCell
//         {
//             Root = cellRect,
//             Flower = flower,
//             Lock = lockOverlay
//         };
//     }

//     /// <summary>Последний спрайт роста варианта. Если варианта нет — иконка семени.</summary>
//     private static Sprite GetFinalSprite(CollectionEntry entry)
//     {
//         GrowthConditions variant = entry.variant;

//         if (variant == null && entry.seed != null && entry.seed.growthConditionsList != null)
//         {
//             for (int i = 0; i < entry.seed.growthConditionsList.Count; i++)
//             {
//                 if (entry.seed.growthConditionsList[i] != null)
//                 {
//                     variant = entry.seed.growthConditionsList[i];
//                     break;
//                 }
//             }
//         }

//         Sprite[] stages = variant != null ? variant.StageSprites : null;
//         if (stages != null && stages.Length > 0 && stages[stages.Length - 1] != null)
//             return stages[stages.Length - 1];

//         return entry.seed != null ? entry.seed.seedSprite : null;
//     }

//     private static string RewardText(CollectionReward reward)
//     {
//         if (reward == null) return "Награда: —";

//         string text = "Награда: ";
//         if (reward.currency > 0) text += reward.currency + " ☀";

//         if (reward.seeds != null)
//         {
//             foreach (SeedItem seed in reward.seeds)
//             {
//                 if (seed == null) continue;
//                 if (reward.currency > 0) text += " + ";
//                 text += "1 " + seed.name;
//             }
//         }

//         return reward.currency <= 0 && (reward.seeds == null || reward.seeds.Count == 0)
//             ? "Награда: —"
//             : text;
//     }

//     private static RectTransform CreateRect(string name, Transform parent)
//     {
//         GameObject result = new GameObject(name, typeof(RectTransform));
//         result.layer = parent.gameObject.layer;
//         result.transform.SetParent(parent, false);
//         return (RectTransform)result.transform;
//     }

//     private static Image CreateImage(Transform parent, string name, Sprite sprite, Vector2 position, Vector2 size, Color color)
//     {
//         GameObject imageObject = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
//         imageObject.layer = parent.gameObject.layer;
//         imageObject.transform.SetParent(parent, false);

//         RectTransform rect = (RectTransform)imageObject.transform;
//         rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
//         rect.anchoredPosition = position;
//         rect.sizeDelta = size;

//         Image image = imageObject.GetComponent<Image>();
//         image.sprite = sprite;
//         image.color = color;
//         image.preserveAspect = false;
//         image.raycastTarget = false;
//         return image;
//     }

//     private static TextMeshProUGUI CreateText(Transform parent, string name, string text, Vector2 position, Vector2 size,
//         float fontSize, Color color, TextAlignmentOptions alignment)
//     {
//         GameObject textObject = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
//         textObject.layer = parent.gameObject.layer;
//         textObject.transform.SetParent(parent, false);

//         RectTransform rect = (RectTransform)textObject.transform;
//         rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
//         rect.anchoredPosition = position;
//         rect.sizeDelta = size;

//         TextMeshProUGUI label = textObject.GetComponent<TextMeshProUGUI>();
//         label.text = text;
//         label.fontSize = fontSize;
//         label.color = color;
//         label.alignment = alignment;
//         label.enableAutoSizing = true;
//         label.fontSizeMin = Mathf.Max(8f, fontSize * 0.6f);
//         label.fontSizeMax = fontSize;
//         label.raycastTarget = false;
//         return label;
//     }
// }
