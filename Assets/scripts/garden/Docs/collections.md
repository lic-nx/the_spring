# Коллекции выращенных цветов

Коллекция — это **одна строка в UI-панели**. В ней лежат семена, из которых нужно
вырастить цветы, и награда за полный сбор. Отдельных записей-дубликатов и
вложенных мини-коллекций больше нет.

Цветок считается собранным после полного выращивания. Удаление лопаткой или
пересадка ничего не меняют.

## Из чего состоит система

- `SeedItem` (ScriptableObject) — уже существующий ассет семени. Внутри него
  `growthConditionsList` содержит **все варианты выращивания** этого цветка.
- `CollectionDefinition` (ScriptableObject) — сама коллекция: `id`, `title`, `icon`,
  список `flowers` из `SeedItem` и `reward` за сбор. Создаётся через
  **Create → Garden → Collections → Collection**.
- `CollectionEntry` — небольшая runtime-запись `SeedItem + GrowthConditions`.
  Не является отдельным ассетом: название и иконку берём из `SeedItem`.
- `Flower` — выращенный цветок. При посадке получает ссылку на `SeedItem`
  (`AssignSeed`) и конкретный вариант (`Initialize(conditions)`), а при полном
  росте сам вызывает `RegisterGrownFlower(this)`.
- `CollectionManager` — singleton. Один раз разворачивает семена в записи по
  вариантам, строит словари `Id записи → CollectionEntry` и `Id семени → SeedItem`,
  учитывает прогресс, выдаёт награды и хранит его в `YG2.saves.collectionData`.
- `CollectionPresentation` — заполняет ваш готовый `Viewport → Content` строками коллекций.

Отдельного `CollectionFlower` больше нет: он дублировал данные `SeedItem` и
заставлял сравнивать строки `seedId`, `prefabName` и условия роста вручную.

## Варианты выращивания

Одного `SeedItem` достаточно, чтобы описать всю коллекцию. Если у семени в
`growthConditionsList` три варианта, коллекция автоматически получит три
записи. Выращенный цветок открывает только тот вариант, с которым он был посажен.

Запись сохранения — `SeedItem.Id + "::" + GrowthConditions.name`. Если у семени
нет вариантов, запись равна просто `SeedItem.Id` и открывается любым цветком
этого семени.

## Настройка

1. Создайте `CollectionDefinition` через **Create → Garden → Collections → Collection**.
2. Перетащите нужные ассеты `SeedItem` в поле `flowers` и настройте `reward`
   (солнышки и/или семена). Варианты подтянутся из `growthConditionsList`
   автоматически — их не нужно добавлять вручную.
3. Свяжите коллекции с менеджером одним из способов:
   - добавьте ассеты в список `collections` на объекте `CollectionManager` сцены;
   - или положите ассеты в `Resources/Collections` — они загрузятся автоматически.
4. Поместите `CollectionManager` на сцену сада. Если его нет, он создастся сам при
   первом обращении к `CollectionManager.Instance`.

`Id` семени берётся из поля `name` ассета `SeedItem` (или из имени файла, если поле
пусто), `Id` варианта — из имени ассета `GrowthConditions`. Менять их после релиза
нельзя — в сохранении хранятся именно они.

## Как работает

- При посадке `SeedDragManager` выбирает случайный вариант из
  `seed.growthConditionsList`, вызывает `flower.Initialize(condition)` и
  `flower.AssignSeed(seed)`.
- Когда цветок достигает последней стадии роста, он сам вызывает
  `CollectionManager.RegisterGrownFlower(this)`.
- Менеджер берёт `flower.Seed` и `flower.Conditions`, строит ключ вида
  `seedId::variantId` и находит запись по словарю за O(1). Для загруженных цветов,
  где известен только ID семени, есть fallback через `Id → SeedItem`.
- Как только собраны **все варианты** коллекции, `reward.Grant()` вызывается
  **один раз**, ID коллекции попадает в `claimedCollectionIds`, и событие
  `OnCollectionCompleted` уведомляет UI.
- При загрузке `GameSaveManager` применяет сохранение, восстанавливает ссылки на
  семена (`ResolveSeedItem`) и вызывает `SyncWithGarden()` для цветов, уже выросших
  на сцене.

На кадр не тратится ничего: словари строятся один раз при инициализации, а события
вызываются только при завершении выращивания.

## Сохранение

```csharp
public class CollectionSaveData
{
    // Версия 2: записи коллекций создаются из SeedItem + вариант роста.
    public int version = 2;
    public List<string> collectedEntryIds = new List<string>();
    public List<string> claimedCollectionIds = new List<string>();
}
```

У старых сохранений нет поля `version` (фактически это версия 1) — они
игнорируются, и прогресс коллекций начинается с чистого листа.

## Отображение на сцене

`CollectionPresentation` **не создаёт панель, заголовок, кнопку закрытия и ScrollRect**.
Вы собираете их сами, а компонент только заполняет готовый `Content` карточками.
Карточки раскладываются так же, как семена в магазине: `GridLayoutGroup` с
фиксированным числом столбцов, пул переиспользуемых карточек и
`ContentSizeFitter` для скролла. `GridLayoutGroup` и `ContentSizeFitter`
компонент добавит на `Content` сам, если их там нет.

1. В Canvas создайте свою панель и внутри неё обычную структуру скролла:
   - объект со `ScrollRect`;
   - дочерний `Viewport` с `RectMask2D`;
   - дочерний `Content` с якорями сверху (`anchorMin/Max = (0.5, 1)`, `pivot = (0.5, 1)`).
2. Добавьте `CollectionPresentation` на объект со `ScrollRect` (или на любой другой).
3. В инспекторе у компонента:
   - **Viewport** — ваш `Viewport` (если не задан, возьмётся `scrollRect.viewport`);
   - **Content** — ваш `Content` (если не задан, возьмётся `Viewport/Content`);
   - **Panel** — объект панели, если `Open/Close/Toggle` должны управлять не объектом со скриптом, а всей панелью;
   - **Columns / Card Size / Card Spacing / Card Padding** — сетка карточек;
   - **Flower Cell Size / Cell Spacing** — размер и зазор ячеек цветов внутри карточки;
   - **Cell Sprite** — фон карточки и ячейки, по умолчанию `Resources/UI/UI_Rectangle`;
   - **Label Height / Reward Height / Text Inset** — размеры подписей.
4. Панель оставьте неактивной. На своей кнопке в `OnClick()` вызовите
   `CollectionPresentation → Open()` (или `Toggle()`, если нужно переключение).
   Закрытие делает ваша кнопка через `Close()`.

Размер и количество карточек задаётся полями **Card Size** и **Columns**.
Компонент сам меняет высоту `Content`, чтобы скролл работал. Ширину, якоря и
внешний вид панели вы задаёте в сцене сами. В редакторе до Play карточки не видны
— они создаются в `OnEnable`/при изменении прогресса.

Структура одной карточки:

- **Icon / Title** — иконка и подпись коллекции (`collection.Icon`, `collection.Title`);
- **Flowers** — ряд ячеек, по одной на каждый вариант коллекции (`collection.Entries`);
  каждая ячейка содержит картинку цветка и поверх неё замок;
- **Progress** — сколько вариантов собрано (`collected / required`);
- **Reward** — награда за сбор коллекции целиком (после получения — «Награда получена»).

Пока вариант не собран, виден `UI/UI_Lock` и картинка цветка выключена. Как только
игрок вырастит соответствующий вариант, `OnCollectionChanged` вызывает перерисовку:
замок выключается, а в ячейке появляется **последний спрайт из
`GrowthConditions.StageSprites`**. Если у семени нет вариантов, используется
`SeedItem.seedSprite`.

## API для UI

```csharp
var manager = CollectionManager.Instance;

IReadOnlyList<CollectionDefinition> collections = manager.Collections;
IReadOnlyList<CollectionEntry> entries = collections[0].Entries;
bool collected = manager.IsCollected(entries[0]);
int collectedInCollection = manager.GetCollectedCount(collection);
bool rewardReceived = manager.IsCollectionCompleted(collection);

manager.OnEntryCollected += entry => { /* обновить строку */ };
manager.OnCollectionCompleted += collection => { /* показать награду */ };
manager.OnCollectionChanged += () => { /* перерисовать панель */ };
```

Иконка и название доступны у `SeedItem.seedSprite` / `SeedItem.name`,
у коллекции — `Title` / `Icon` / `Reward`.
