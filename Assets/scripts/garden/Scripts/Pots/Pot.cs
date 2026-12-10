using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using YG;

public class Pot : MonoBehaviour, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    private const int PotSpriteOrder = 5;
    private const int PlantedFlowerSpriteOrder = PotSpriteOrder + 2;

    [SerializeField] private Transform flowerAttachment;
    [SerializeField] private Transform zoneAttachmentPoint;

    [Header("Размещение горшка")]
    [Tooltip("Радиус поиска зоны вокруг центра горшка в мировых единицах.")]
    [SerializeField, Min(0f)] private float dropCheckRadius = 1.25f;

    private Flower currentFlower;
    public Flower CurrentFlower => currentFlower;
    private iPotDropArea currentZone;
    public iPotDropArea CurrentZone => currentZone;

    public string PotId
    {
        get
        {
            if (string.IsNullOrEmpty(potId))
            {
                potId = System.Guid.NewGuid().ToString();
            }
            return potId;
        }
    }

    /// <summary>Восстанавливает сохранённый идентификатор горшка (используется при загрузке).</summary>
    public void AssignId(string id)
    {
        if (!string.IsNullOrEmpty(id))
        {
            potId = id;
        }
    }

    public string PotSpriteName =>
        _mySpriteRenderer != null && _mySpriteRenderer.sprite != null ? _mySpriteRenderer.sprite.name : string.Empty;

    [Header("Настройки сохранения")]
    [Tooltip("Уникальный идентификатор горшка. Если оставить пустым, будет сгенерирован автоматически.")]
    [SerializeField] private string potId;

    [Header("Визуальная подсветка")]
    [Tooltip("Дочерний объект-спрайт (например, желтая обводка), который будет включаться при наведении лопатки")]
    [SerializeField] private GameObject highlightIndicator;
    

    
    private SpriteRenderer _mySpriteRenderer;
    private Color _originalColor;
    private Camera _mainCamera;
    private Collider2D _collider;
    private bool _isDragging = false;
    private Vector3 _dragOffset;
    private SortingGroup _depthSortingGroup;
    private int _baseSortingOrder;
    private int _originalSortingOrder;
    private bool _wasMenuActiveBeforeDrag = false;

    private void Awake()
    {
        _mainCamera = Camera.main;
        _collider = GetComponent<Collider2D>();
        GardenInputSetup.EnsureConfigured();
        
        Debug.Log($"[Pot] Initialized. Collider: {_collider != null}, Camera: {_mainCamera != null}");
        
        _mySpriteRenderer = GetComponent<SpriteRenderer>();
        if (_mySpriteRenderer != null)
        {
            _originalColor = _mySpriteRenderer.color;
            _baseSortingOrder = _mySpriteRenderer.sortingOrder;
            _originalSortingOrder = _mySpriteRenderer.sortingOrder;
            _depthSortingGroup = GetComponent<SortingGroup>();
            if (_depthSortingGroup == null) _depthSortingGroup = gameObject.AddComponent<SortingGroup>();
            _depthSortingGroup.sortingLayerID = _mySpriteRenderer.sortingLayerID;
            RefreshDepthSorting();
        }
    }

    private void LateUpdate()
    {
        RefreshDepthSorting();
    }

    private void RefreshDepthSorting()
    {
        if (_depthSortingGroup == null) return;
        if (_isDragging)
        {
            _depthSortingGroup.sortingOrder = 32000;
            return;
        }

        float baseY = zoneAttachmentPoint != null
            ? zoneAttachmentPoint.position.y
            : _mySpriteRenderer.bounds.min.y;
        // Keep normal plants below the tools' drag order (100).
        _depthSortingGroup.sortingOrder = Mathf.Clamp(50 - Mathf.RoundToInt(baseY * 3f), 1, 90);
    }

    private void OnDestroy()
    {
        if (_isDragging)
        {
            FlowerDragPresentation.End();
        }
    }

    // ===== Логика работы с зоной =====
    public void SetCurrentZone(iPotDropArea zone)
    {
        currentZone = zone;
    }

    public void AlignToZone(Transform zoneRoot)
    {
        Transform zoneAttach = zoneRoot.childCount > 0 ? zoneRoot.GetChild(0) : zoneRoot;
        Transform potAttach = zoneAttachmentPoint != null
            ? zoneAttachmentPoint
            : (transform.childCount > 0 ? transform.GetChild(0) : transform);
        Vector3 originalOffset = potAttach.position - transform.position;
        transform.position = zoneAttach.position - originalOffset;
        potAttach.position = zoneAttach.position;
    }

    // ===== Логика цветка =====
    public bool PlantFlower(Flower flower)
    {
        if (currentFlower != null)
        {
            Debug.LogWarning("Attempted to plant a flower in an already occupied pot.");
            return false;
        }
        if (flower == null)
        {
            Debug.LogWarning("Cannot plant a null flower.");
            return false;
        }
        if (flowerAttachment != null)
        {
            // Сохраняем исходный мировой масштаб цветка и всех его индикаторов.
            flower.transform.SetParent(flowerAttachment, true);
            flower.transform.position = flowerAttachment.position;
        }
        else
        {
            flower.transform.SetParent(transform, true);
            flower.transform.position = transform.position;
        }

        PlaceFlowerBehindPot(flower);
        currentFlower = flower;
        SaveState();
        if (GameSaveManager.Instance != null)
        {
            GameSaveManager.Instance.SaveFlower(flower);
        }

        // Цветок может быть сразу взрослым (один спрайт роста) — он тоже должен попасть в коллекцию.
        // if (flower.IsFullyGrown && CollectionManager.Instance != null)
        //     CollectionManager.Instance.RegisterGrownFlower(flower);

        return true;
    }

    private void PlaceFlowerBehindPot(Flower flower)
    {
        if (flower == null) return;

        if (_mySpriteRenderer == null)
            _mySpriteRenderer = GetComponent<SpriteRenderer>();

        SpriteRenderer flowerRenderer = flower.GetComponent<SpriteRenderer>();
        if (_mySpriteRenderer == null || flowerRenderer == null) return;

        // Keep the pot behind the flower and its visuals.
        flower.SetSortingLayerAndSpriteOrder(_mySpriteRenderer.sortingLayerID, PlantedFlowerSpriteOrder);
        _mySpriteRenderer.sortingOrder = PotSpriteOrder;
        _originalSortingOrder = _mySpriteRenderer.sortingOrder;
    }

    public void RemoveFlower()
    {
        if (currentFlower != null)
        {
            Debug.Log($"Цветок {currentFlower.name} удален из горшка.");
            if (GameSaveManager.Instance != null)
            {
                GameSaveManager.Instance.RemoveFlower(currentFlower.FlowerId);
            }
            Destroy(currentFlower.gameObject);
            currentFlower = null;
            if (_mySpriteRenderer != null)
            {
                _mySpriteRenderer.sortingOrder = _baseSortingOrder;
                _originalSortingOrder = _baseSortingOrder;
            }
            SaveState();
        }
    }

    // ===== Save/Load Methods =====
    /// <summary>
    /// Передаёт текущее состояние горшка в GameSaveManager для сохранения.
    /// Вызывается при любом изменении статуса (размещение, посадка, удаление цветка и т.д.).
    /// </summary>
    public void SaveState()
    {
        if (GameSaveManager.IsLoading) return;
        if (GameSaveManager.Instance != null)
        {
            GameSaveManager.Instance.SavePot(this);
        }
    }

    // ===== Подсветка (для лопатки) =====
    public void SetHighlight(bool isActive)
    {
        if (highlightIndicator != null)
        {
            highlightIndicator.SetActive(isActive);
        }
        else if (_mySpriteRenderer != null)
        {
            _mySpriteRenderer.color = isActive
                ? new Color(1.3f, 1.3f, 1.3f, 1f)
                : _originalColor;
        }
    }

    // ===== Обработка кликов для меню действий =====
    public void OnPointerClick(PointerEventData eventData)
    {
        if (_isDragging) return;
        
        Debug.Log("clic on pot !!");
        if (eventData.button == PointerEventData.InputButton.Left)
        {
            Debug.Log("left clic on pot !!");
            ToggleActionMenu();
        }
    }

    // ===== Drag and Drop for moving the pot directly =====
    public void OnBeginDrag(PointerEventData eventData)
    {
        if (currentZone == null) return;
        
        _isDragging = true;
        
        // Track if menu was active before dragging
        _wasMenuActiveBeforeDrag = currentActionMenu != null && currentActionMenu.gameObject.activeSelf;
        
        // Hide action menu when starting to drag
        HideActionMenu();
        
        // Calculate drag offset
        Vector3 worldPoint = ScreenToWorld(eventData.position);
        _dragOffset = transform.position - worldPoint;
        
        // Disable collider to avoid interference
        if (_collider != null)
        {
            _collider.enabled = false;
        }
        
        // Bring to front
        if (_mySpriteRenderer != null)
        {
            RefreshDepthSorting();
        }
        
        // Show drop zones
        if (DropZoneManager.Instance != null)
        {
            DropZoneManager.Instance.SetZonesVisibility(true);
        }

        // Dim foreground flowers so the target zone behind them is reachable.
        FlowerDragPresentation.Begin();
        
        Debug.Log($"[Pot] OnBeginDrag: {gameObject.name}");
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (!_isDragging) return;
        
        Vector3 worldPoint = ScreenToWorld(eventData.position);
        transform.position = new Vector3(
            worldPoint.x + _dragOffset.x,
            worldPoint.y + _dragOffset.y,
            transform.position.z
        );
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        if (!_isDragging) return;
        
        OnDrag(eventData);
        _isDragging = false;
        
        // Re-enable collider
        if (_collider != null)
        {
            _collider.enabled = true;
        }
        
        // Restore sorting order
        if (_mySpriteRenderer != null)
        {
            _mySpriteRenderer.sortingOrder = _originalSortingOrder;
        }
        
        // Search nearby zones from the visible pot centre, nearest first.
        Vector3 potCenter = _mySpriteRenderer != null && _mySpriteRenderer.sprite != null
            ? _mySpriteRenderer.bounds.center
            : transform.position;
        Collider2D[] hits = Physics2D.OverlapCircleAll(potCenter, Mathf.Max(0f, dropCheckRadius));
        System.Array.Sort(hits, (left, right) =>
        {
            float leftDistance = ((Vector2)potCenter - left.ClosestPoint(potCenter)).sqrMagnitude;
            float rightDistance = ((Vector2)potCenter - right.ClosestPoint(potCenter)).sqrMagnitude;
            return leftDistance.CompareTo(rightDistance);
        });
        
        bool placed = false;
        iPotDropArea originalZone = currentZone;
        foreach (Collider2D hit in hits)
        {
            var dropArea = hit.GetComponent<iPotDropArea>();
            if (dropArea != null)
            {
                if (dropArea == currentZone)
                {
                    Debug.Log("[Pot] Already in this zone!");
                    currentZone.AlignPotToZone(this);
                    placed = true;
                    break;
                }

                if (dropArea.OnPotDrop(gameObject))
                {
                    placed = true;
                    Debug.Log($"[Pot] Successfully moved to new zone!");
                    SaveState();
                    break;
                }
            }
        }
        
        if (!placed)
        {
            Debug.Log("[Pot] Not placed in any zone. Returning to original position.");
            // Return to original position if not placed
            if (originalZone != null)
            {
                originalZone.AlignPotToZone(this);
            }
        }
        
        // Hide drop zones
        if (DropZoneManager.Instance != null)
        {
            DropZoneManager.Instance.SetZonesVisibility(false);
        }

        // Restore flower visuals/colliders after drag placement is resolved.
        FlowerDragPresentation.End();
        
        // Restore action menu if it was active before dragging
        if (_wasMenuActiveBeforeDrag)
        {
            currentActionMenu = PotActionMenuPool.Instance.GetMenu();
            if (currentActionMenu != null)
            {
                currentActionMenu.SetTargetPot(this);
                Vector3 menuPosition = transform.position + new Vector3(1.5f, 0f, 0f);
                currentActionMenu.transform.position = menuPosition;
            }
        }
        _wasMenuActiveBeforeDrag = false;
    }

    private Vector3 ScreenToWorld(Vector2 screenPos)
    {
        Vector3 pos = new Vector3(screenPos.x, screenPos.y, -_mainCamera.transform.position.z);
        return _mainCamera.ScreenToWorldPoint(pos);
    }

    private PotActionMenu currentActionMenu;

    private void ToggleActionMenu()
    {
        if (PotActionMenuPool.Instance == null)
        {
            Debug.LogError("[Pot] PotActionMenuPool is not available!");
            return;
        }

        if (currentActionMenu != null && currentActionMenu.gameObject.activeSelf)
        {
            currentActionMenu.ReturnToPool();
            currentActionMenu = null;
        }
        else
        {
            PotActionMenuPool.Instance.ReturnAllMenus();
            currentActionMenu = PotActionMenuPool.Instance.GetMenu();
            if (currentActionMenu != null)
            {
                currentActionMenu.SetTargetPot(this);
                Vector3 menuPosition = transform.position + new Vector3(1.5f, 0f, 0f);
                currentActionMenu.transform.position = menuPosition;
            }
        }
    }

    // ===== Методы для работы с меню =====
    public void DeletePot()
    {
        HideActionMenu();
        
        if (currentZone != null)
        {
            currentZone.FreeZone();
        }
        
        if (currentFlower != null)
        {
            RemoveFlower();
        }
        
        if (GameSaveManager.Instance != null)
        {
            GameSaveManager.Instance.RemovePotAndContents(this);
        }
        
        Debug.Log($"[Pot] Горшок {gameObject.name} удален.");
        Destroy(gameObject);
    }

    public void ReplaceSprite(Sprite newSprite)
    {
        HideActionMenu();
        
        if (_mySpriteRenderer != null && newSprite != null)
        {
            _mySpriteRenderer.sprite = newSprite;
            Debug.Log($"[Pot] Спрайт горшка заменен на {newSprite.name}");
            
            if (currentZone != null)
            {
                currentZone.FreeZone();
                currentZone.OnPotDrop(gameObject);
            }

            SaveState();
        }
    }

    internal void OnActionMenuClosed(PotActionMenu menu)
    {
        if (currentActionMenu == menu) currentActionMenu = null;
    }

    public void HideActionMenu()
    {
        if (currentActionMenu != null)
        {
            currentActionMenu.ReturnToPool();
            currentActionMenu = null;
        }
    }
}
