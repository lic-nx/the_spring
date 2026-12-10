using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Базовая ячейка коллекции (ветка). Просто подставляет переданные значения
/// в дочерние объекты: картинку — в flowerSprite, число — в flowerCount.
///
/// Число скрывается только когда оно равно 0. Во всех остальных случаях
/// и картинка, и число отображаются одновременно.
///
/// Пример использования:
///   collectionObject.SetData(flowerSprite, inventoryCount);
/// </summary>
public class ColectionObject : MonoBehaviour
{
    [Header("Дочерние объекты")]
    [Tooltip("Объект, в Image которого выводится картинка цветка.")]
    public GameObject flowerSprite;

    [Tooltip("Объект, в TextMeshPro которого выводится количество цветов в инвентаре.")]
    public GameObject flowerCount;

    [Header("Отображение")]
    [Tooltip("Скрывать число вместе с его плашкой, когда количество равно 0. " +
             "Если выключить — будет скрываться только текст.")]
    [SerializeField] private bool hideCountGroup = true;

    [Tooltip("Формат числа. {0} заменяется количеством.")]
    [SerializeField] private string countFormat = "{0}";

    private Image _spriteImage;
    private TMP_Text _countLabel;
    private GameObject _spriteSource;
    private GameObject _countSource;
    private GameObject _countRoot;

    /// <summary>Последняя переданная картинка.</summary>
    public Sprite CurrentSprite { get; private set; }

    /// <summary>Последнее переданное количество.</summary>
    public int CurrentCount { get; private set; }

    private void Awake()
    {
        ResolveReferences();
    }

    /// <summary>
    /// Подставляет картинку и количество в дочерние объекты.
    /// Картинка показывается, если она передана. Число скрывается только при 0.
    /// </summary>
    public void SetData(Sprite flowerImage, int inventoryCount)
    {
        CurrentSprite = flowerImage;
        CurrentCount = Mathf.Max(0, inventoryCount);

        ApplySprite(flowerImage);
        ApplyCount(CurrentCount);
    }

    /// <summary>Скрывает и картинку, и число.</summary>
    public void Clear()
    {
        CurrentSprite = null;
        CurrentCount = 0;

        ApplySprite(null);
        ApplyCount(0);
    }

    private void ResolveReferences()
    {
        if (flowerSprite != null && _spriteSource != flowerSprite)
        {
            _spriteSource = flowerSprite;

            _spriteImage = flowerSprite.GetComponent<Image>();
            if (_spriteImage == null)
                _spriteImage = flowerSprite.GetComponentInChildren<Image>(true);

            if (_spriteImage == null)
                Debug.LogWarning("[ColectionObject] На объекте flowerSprite не найден Image.", this);
        }

        if (flowerCount != null && _countSource != flowerCount)
        {
            _countSource = flowerCount;

            _countLabel = flowerCount.GetComponent<TMP_Text>();
            if (_countLabel == null)
                _countLabel = flowerCount.GetComponentInChildren<TMP_Text>(true);

            if (_countLabel == null)
                Debug.LogWarning("[ColectionObject] На объекте flowerCount не найден TextMeshPro.", this);

            _countRoot = ResolveCountRoot(flowerCount);
        }
    }

    /// <summary>
    /// При hideCountGroup = true берём верхний объект группы счётчика
    /// (плашку), чтобы он скрывался вместе с числом.
    /// </summary>
    private GameObject ResolveCountRoot(GameObject source)
    {
        if (!hideCountGroup || source == null) return source;

        Transform root = source.transform;
        while (root.parent != null && root.parent != transform && root.parent != root)
            root = root.parent;

        return root.gameObject;
    }

    private void ApplySprite(Sprite sprite)
    {
        ResolveReferences();

        bool visible = sprite != null;

        if (_spriteImage != null)
        {
            _spriteImage.sprite = sprite;
            _spriteImage.enabled = visible;
        }

        SetRootActive(flowerSprite, visible);
    }

    private void ApplyCount(int count)
    {
        ResolveReferences();

        bool visible = count > 0;

        if (_countLabel != null)
        {
            // Текст обновляем всегда — в том числе когда число скрыто.
            _countLabel.text = FormatCount(count);
            _countLabel.enabled = visible;
        }

        SetRootActive(_countRoot != null ? _countRoot : flowerCount, visible);
    }

    private string FormatCount(int count)
    {
        if (string.IsNullOrEmpty(countFormat)) return count.ToString();

        try
        {
            return string.Format(countFormat, count);
        }
        catch (FormatException)
        {
            return count.ToString();
        }
    }

    private void SetRootActive(GameObject root, bool active)
    {
        // Не выключаем сам объект с этим скриптом — иначе пропадёт вся ячейка.
        if (root == null || root == gameObject) return;
        if (root.activeSelf != active) root.SetActive(active);
    }
}
