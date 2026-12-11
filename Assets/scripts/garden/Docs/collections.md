# Коллекции срезанных цветов

Коллекция — это карточка на панели коллекций. Она строится по одному
`SeedItem`: каждый вариант из `growthConditionsList` становится отдельной
ячейкой (`ColectionObject`), а число в ячейке показывает, сколько цветов
этого варианта уже **выращено и срезано**.

Семена в инвентаре в коллекцию не попадают. Покупка или получение семян
не открывает коллекцию: сначала нужно посадить семя, вырастить цветок до
последней стадии, а затем срезать его лопаткой.

## Из чего состоит система

- `SeedItem` — ассет семени. `growthConditionsList` содержит варианты роста.
- `CollectionsPanel` — создаёт по одному `CollectionView` на каждый `SeedItem`
  из своего списка `seeds`.
- `CollectionView` — показывает варианты выбранного `SeedItem` в виде ячеек
  и содержит кнопку награды.
- `ColectionObject` — одна ячейка: картинка цветка и количество срезанных
  цветов этого варианта. Ноль скрывает число.
- `FlowerCollectionManager` — singleton, который считает срезанные цветы,
  проверяет полноту коллекции и хранит, за какие коллекции награда уже выдана.
- `FlowerRemovalManager` — при подтверждении срезки лопаткой передаёт взрослый
  цветок в `FlowerCollectionManager`.

## Как цветок попадает в коллекцию

1. Игрок сажает семя. `SeedDragManager` выбирает вариант роста и вызывает
   `Flower.Initialize(condition)` и `Flower.AssignSeed(seed)`.
2. Игрок ухаживает за цветком, пока он не станет полностью взрослым
   (`Flower.IsFullyGrown`).
3. Игрок срезает цветок лопаткой и подтверждает действие.
4. `FlowerRemovalManager` вызывает
   `FlowerCollectionManager.RegisterCollectedFlower(flower)`.
5. Счётчик варианта увеличивается на 1, ячейка в панели обновляется.

Недоросший цветок при срезке просто удаляется и в коллекцию не попадает.

Ключ записи:

```
SeedItem.Id
SeedItem.Id + "::" + GrowthConditions.name   // если у семени есть вариант
```

## Награда

Кнопка награды в `CollectionView` активна только когда для каждого варианта
коллекции срезан хотя бы один цветок.

При получении награды коллекция расходует по одному срезанному цветку
каждого варианта: счётчики уменьшаются на 1. После этого награда становится
недоступной, пока коллекция не будет собрана снова новыми срезанными цветами.

Количество семян за награду задаётся полем `rewardAmount`, а название
выдаваемого семени берётся из поля коллекции.

## Сохранение

Прогресс хранится в `YG2.saves.collectionData`:

```csharp
public class CollectionSaveData
{
    public int version = 3;
    public List<string> collectedEntryIds = new List<string>();
    public List<string> claimedCollectionIds = new List<string>();
    public List<CollectedFlowerSaveData> collectedFlowers = new List<CollectedFlowerSaveData>();
}

public class CollectedFlowerSaveData
{
    public string entryId;   // SeedItem.Id или SeedItem.Id::GrowthConditions.name
    public int count;        // сколько таких цветов срезано
}
```

Сохранения версий 1 и 2 не применяются: старая логика считала собранным
просто выращенный цветок (а тестовая версия — семена в инвентаре), поэтому
учёт начинается заново по новой механике срезки.

`GameSaveManager` сохраняет коллекции в общем сохранении сада и восстанавливает
их при загрузке сцены.

## Настройка сцены

1. На панели коллекций должен быть объект с `CollectionsPanel`.
2. В `collectionPrefab` назначьте префаб с `CollectionView`.
3. В `elementPrefab` назначьте префаб с `ColectionObject`.
4. В список `seeds` добавьте `SeedItem`, для которых нужны коллекции.
5. В `CollectionView` назначьте `Content`, `elementPrefab` и кнопку награды.

`FlowerCollectionManager` создаётся автоматически при первом обращении,
отдельно добавлять его на сцену не обязательно.
