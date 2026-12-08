using Prohect_DOD_Undergird.DOD.World;
using Prohect_DOD_Undergird.World;
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Prohect_DOD_Undergird.Player
{
    /// <summary>
    /// PlayerInventory의 실제 슬롯을 인벤토리와 퀵슬롯 UI에 표시하며 화면 표시 데이터만 갱신합니다.
    /// 아이템 수량과 종류는 별도 복사본 없이 SlotInventory에서 읽습니다.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerInventory))]
    [RequireComponent(typeof(PlayerInputHandler))]
    public sealed class PlayerInventoryUI : MonoBehaviour
    {
        private const int GridColumnCount = 10;
        private const int CopperOreItemId = 1001;
        private const int IronOreItemId = 1002;
        private const int DirtItemId = 1003;
        private const int StoneItemId = 1004;
        private const int StoneWeaponItemId = 1005;
        private const int QuickSlotCount = 10;
        private const int StorageRows = 4;
        private const float SlotSize = 48f;
        private const float SlotSpacing = 6f;
        private const float PanelWidth = 1060f;
        private const float PanelHeight = 390f;
        private static readonly Color EmptySlotBackgroundColor = new Color(0.12f, 0.13f, 0.16f, 1f);
        private static readonly Color OccupiedSlotBackgroundColor = new Color(0.2f, 0.22f, 0.26f, 1f);
        private static readonly Color32 CopperOreIconColor = new Color32(0xE8, 0x75, 0x32, 0xFF);
        private static readonly Color32 IronOreIconColor = new Color32(0xC0, 0xC0, 0xC0, 0xFF);
        private static readonly Color DirtIconColor = new Color(0.42f, 0.22f, 0.12f, 1f);
        private static readonly Color StoneIconColor = new Color(0.28f, 0.3f, 0.34f, 1f);
        /// <summary>인벤토리 슬롯의 배경, 아이콘, TMP 수량 표시 참조를 묶습니다.</summary>

        private sealed class SlotView
        {
            public int inventoryIndex;
            public RectTransform rectTransform;
            public Image background;
            public RectTransform iconTransform;
            public Image icon;
            public TextMeshProUGUI amount;
            public Color emptyColor;
            public Color occupiedColor;
            public Sprite iconPlaceholder;
        }

        /// <summary>퀵슬롯 한 칸의 실제 인벤토리 표시 요소를 묶습니다.</summary>
        private sealed class QuickSlotView
        {
            public RectTransform rectTransform;
            public Image background;
            public Outline selectionOutline;
            public Image icon;
            public TMP_Text amount;
            public Color emptyColor;
            public Color occupiedColor;
            public Sprite iconPlaceholder;
        }

        /// <summary>레시피 목록 행과 제작 검증용 고정 재료 ID를 묶습니다.</summary>
        private sealed class RecipeButtonView
        {
            public RectTransform rectTransform;
            public Image background;
            public TextMeshProUGUI label;
            public CraftingRecipeData recipe;
            public ItemId[] ingredientIds;
            public int[] ingredientAmounts;
            public Color selectedColor;
            public Color normalColor;
        }

        [SerializeField] private CraftingRecipeData[] craftingRecipes = Array.Empty<CraftingRecipeData>();
        [SerializeField] private InventoryCanvasView sceneView;

        private PlayerInventory playerInventory;
        private PlayerInputHandler inputHandler;
        private Canvas inventoryCanvas;
        private GameObject inventoryPanel;
        private RectTransform quickbarTransform;
        private RectTransform gridTransform;
        private RectTransform equipmentTransform;
        private GridLayoutGroup slotGrid;
        private RectTransform tooltipTransform;
        private TextMeshProUGUI tooltipText;
        private RectTransform carriedItemTransform;
        private Image carriedItemIcon;
        private TextMeshProUGUI carriedItemAmount;
        private RectTransform craftingPanelTransform;
        private ScrollRect recipeScrollRect;
        private RecipeButtonView[] recipeButtonViews;
        private RectTransform materialSearchSlotTransform;
        private Image materialSearchIcon;
        private TextMeshProUGUI materialSearchLabel;
        private Image craftingResultIcon;
        private TextMeshProUGUI craftingResultName;
        private TextMeshProUGUI craftingMaterialsText;
        private TextMeshProUGUI craftingDescriptionText;
        private RectTransform craftButtonTransform;
        private Image craftButtonBackground;
        private TextMeshProUGUI craftButtonLabel;
        private SlotView[] slotViews;
        private SlotView[] equipmentSlotViews;
        private QuickSlotView[] quickSlotViews;
        private Sprite slotBackgroundSprite;
        private Texture2D generatedBackgroundTexture;
        private TMP_FontAsset quickbarFont;
        private bool ownsCanvas;
        private bool usesSceneView;
        private bool isOpen;
        private int hoveredSlotIndex = -1;
        // 선택 중인 원본 슬롯이며 실제 아이템 데이터는 SlotInventory에 유지됩니다.
        private int selectedSlotIndex = -1;
        private int selectedQuickSlotIndex;
        private int selectedCraftingRecipeIndex = -1;
        private bool hasCraftingMaterialFilter;
        private ItemId craftingMaterialFilterId;
        private bool draggingCraftingFilter;
        private int lastScreenWidth;
        private int lastScreenHeight;

        public bool IsOpen => isOpen;
        public int SelectedSlotIndex => selectedSlotIndex;
        public int SelectedQuickSlotIndex => selectedQuickSlotIndex;
        public bool CanCraftSelectedRecipe => IsSelectedRecipeCraftable();
        /// <summary>플레이어 인벤토리와 입력을 연결하고 슬롯 UI를 구성합니다.</summary>

        private void Awake()
        {
            playerInventory = GetComponent<PlayerInventory>();
            inputHandler = GetComponent<PlayerInputHandler>();
            if (inputHandler != null)
            {
                inputHandler.RegisterInventoryUI(this);
            }

            if (!playerInventory.IsInitialized)
            {
                playerInventory.Initialize();
            }

            if (playerInventory.Inventory == null)
            {
                return;
            }

            usesSceneView = sceneView != null && sceneView.IsConfigured;
            if (usesSceneView)
            {
                // Scene 경로는 에디터에 저장된 슬롯만 사용해 Play Mode에서 UI 계층을 늘리지 않습니다.
                try
                {
                    BindSceneView();
                }
                catch (InvalidOperationException exception)
                {
                    sceneView.InventoryPanel.SetActive(false);
                    sceneView.QuickbarContainer.gameObject.SetActive(false);
                    Debug.LogError(exception.Message, this);
                    enabled = false;
                    return;
                }
            }
            else
            {
                // 기존 테스트와 아직 Canvas를 구성하지 않은 씬을 위한 호환 경로입니다.
                quickbarFont = ResolveTmpFont();
                generatedBackgroundTexture = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                generatedBackgroundTexture.SetPixel(0, 0, Color.white);
                generatedBackgroundTexture.Apply();
                slotBackgroundSprite = Sprite.Create(
                    generatedBackgroundTexture,
                    new Rect(0f, 0f, 1f, 1f),
                    new Vector2(0.5f, 0.5f));

                CreateCanvas();
                CreateInventoryPanel();
                CreateSlotViews();
                CreateQuickbar();
                CreateEquipmentSlots();
                CreateTooltip();
                CreateCarriedItemView();
                CreateCraftingPanel();
            }
            RefreshAllSlots();
            Canvas.ForceUpdateCanvases();
            RefreshResponsiveLayout();
            RefreshQuickbarLayout();
            CacheScreenSize();
            SetOpen(false);
        }
        /// <summary>해상도 변경에 맞춰 레이아웃을 갱신하고 열린 UI의 커서 상태를 처리합니다.</summary>

        private void LateUpdate()
        {
            if (Screen.width != lastScreenWidth || Screen.height != lastScreenHeight)
            {
                // 해상도가 바뀐 경우에만 Canvas의 새 크기를 반영해 슬롯 크기를 다시 계산합니다.
                Canvas.ForceUpdateCanvases();
                RefreshResponsiveLayout();
                RefreshQuickbarLayout();
                CacheScreenSize();
            }

            if (isOpen)
            {
                UpdateHoveredSlot();
            }
        }
        /// <summary>활성화 시 이벤트를 구독하고 최신 상태를 반영합니다.</summary>

        private void OnEnable()
        {
            if (inputHandler == null)
            {
                inputHandler = GetComponent<PlayerInputHandler>();
            }

            if (inputHandler != null)
            {
                inputHandler.InventoryToggleRequested += ToggleInventory;
            }

            if (playerInventory != null && playerInventory.Inventory != null)
            {
                playerInventory.Inventory.SlotChanged += OnSlotChanged;
                RefreshAllQuickSlots();
            }
        }
        /// <summary>비활성화 시 이벤트 구독을 해제해 불필요한 호출을 막습니다.</summary>

        private void OnDisable()
        {
            if (inputHandler != null)
            {
                inputHandler.InventoryToggleRequested -= ToggleInventory;
            }

            if (playerInventory != null && playerInventory.Inventory != null)
            {
                playerInventory.Inventory.SlotChanged -= OnSlotChanged;
            }

            SetOpen(false);
        }
        /// <summary>오브젝트 종료 전에 외부 이벤트 구독을 정리합니다.</summary>

        private void OnDestroy()
        {
            if (ownsCanvas && inventoryCanvas != null)
            {
                Destroy(inventoryCanvas.gameObject);
            }

            if (generatedBackgroundTexture != null)
            {
                Destroy(generatedBackgroundTexture);
            }

            if (slotBackgroundSprite != null)
            {
                Destroy(slotBackgroundSprite);
            }

            if (usesSceneView)
            {
                DestroySceneRecipeRows();
            }

        }

        /// <summary>런타임에 생성한 제작 행만 정리하고 Scene에 저장된 슬롯은 보존합니다.</summary>
        private void DestroySceneRecipeRows()
        {
            if (recipeButtonViews != null)
            {
                for (int i = 0; i < recipeButtonViews.Length; i++)
                {
                    RecipeButtonView recipeView = recipeButtonViews[i];
                    if (recipeView == null)
                    {
                        continue;
                    }

                    // Unity가 먼저 파괴한 행은 오브젝트 참조를 더 따라가지 않습니다.
                    RectTransform rowTransform = recipeView.rectTransform;
                    if (rowTransform != null)
                    {
                        Destroy(rowTransform.gameObject);
                    }
                }

                recipeButtonViews = Array.Empty<RecipeButtonView>();
            }
        }

        /// <summary>PlayerInputHandler의 Tab 이벤트와 테스트에서 공통으로 사용하는 토글 동작입니다.</summary>
        public void ToggleInventory()
        {
            if (inventoryPanel != null)
            {
                SetOpen(!isOpen);
            }
        }

        /// <summary>숫자키에 해당하는 인벤토리 슬롯을 선택하고 테두리를 갱신합니다.</summary>
        public bool SelectQuickSlotByNumber(int keyNumber)
        {
            if (keyNumber < 0 || keyNumber > 9)
            {
                return false;
            }

            int slotIndex = keyNumber == 0 ? 9 : keyNumber - 1;
            return SelectQuickSlot(slotIndex);
        }

        /// <summary>유효한 퀵슬롯 인덱스를 선택합니다. 빈 슬롯도 선택할 수 있습니다.</summary>
        public bool SelectQuickSlot(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= QuickSlotCount ||
                playerInventory == null || !playerInventory.TryGetSlot(slotIndex, out _))
            {
                return false;
            }

            int previousIndex = selectedQuickSlotIndex;
            selectedQuickSlotIndex = slotIndex;
            RefreshQuickSlot(previousIndex);
            RefreshQuickSlot(selectedQuickSlotIndex);
            return true;
        }

        /// <summary>유효한 레시피를 선택하고 결과 및 재료 정보를 갱신합니다.</summary>
        public bool SelectCraftingRecipe(int recipeIndex)
        {
            if (!isOpen || recipeButtonViews == null || recipeIndex < 0 ||
                recipeIndex >= recipeButtonViews.Length || recipeButtonViews[recipeIndex] == null ||
                !recipeButtonViews[recipeIndex].rectTransform.gameObject.activeInHierarchy)
            {
                return false;
            }

            selectedCraftingRecipeIndex = recipeIndex;
            RefreshCraftingPanel();
            return true;
        }

        /// <summary>선택한 기본 제작 레시피를 인벤토리에서 원자적으로 실행합니다.</summary>
        public bool CraftSelectedRecipe()
        {
            if (!isOpen || !IsSelectedRecipeCraftable())
            {
                return false;
            }

            RecipeButtonView recipeView = recipeButtonViews[selectedCraftingRecipeIndex];
            bool crafted = playerInventory.TryCraft(
                recipeView.ingredientIds,
                recipeView.ingredientAmounts,
                recipeView.recipe.ResultItem.Id,
                recipeView.recipe.ResultAmount);
            RefreshCraftingPanel();
            return crafted;
        }
        /// <summary>인벤토리를 열거나 닫고 닫을 때 선택 상태를 취소합니다.</summary>

        private void SetOpen(bool open)
        {
            isOpen = open;
            if (!open)
            {
                if (hasCraftingMaterialFilter || draggingCraftingFilter)
                {
                    ClearCraftingMaterialFilter();
                }
            }

            if (inventoryPanel != null)
            {
                inventoryPanel.SetActive(open);
            }

            PositionQuickbar(open);

            if (!open)
            {
                CancelItemSelection();
            }

            if (open)
            {
                RefreshAllSlots();
                RefreshCraftingPanel();
            }
        }
        /// <summary>인벤토리 UI를 담을 Canvas와 EventSystem 의존 요소를 준비합니다.</summary>

        private void CreateCanvas()
        {
            var canvasObject = new GameObject(
                "Player Inventory Canvas",
                typeof(RectTransform),
                typeof(Canvas),
                typeof(CanvasScaler));
            inventoryCanvas = canvasObject.GetComponent<Canvas>();
            inventoryCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            inventoryCanvas.sortingOrder = 100;
            ownsCanvas = true;

            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
        }

        /// <summary>Scene에서 편집한 Canvas와 공통 Prefab으로 슬롯 및 제작 행을 구성합니다.</summary>
        private void BindSceneView()
        {
            InventorySlotView[] quickbarSlots = GetAuthoredSceneSlots(
                sceneView.QuickbarContainer,
                PlayerInventory.QuickSlotCount,
                "퀵슬롯");
            InventorySlotView[] storageSlots = GetAuthoredSceneSlots(
                sceneView.StorageGridRoot,
                PlayerInventory.StorageSlotCount,
                "보관함");
            InventorySlotView[] armorSlotViews = GetAuthoredSceneSlots(
                sceneView.ArmorSlotsRoot,
                3,
                "방어구");
            InventorySlotView[] accessorySlots = GetAuthoredSceneSlots(
                sceneView.AccessorySlotsRoot,
                3,
                "장신구");

            inventoryCanvas = sceneView.Canvas;
            inventoryPanel = sceneView.InventoryPanel;
            quickbarTransform = sceneView.QuickbarContainer;
            gridTransform = sceneView.StorageGridRoot;
            equipmentTransform = sceneView.EquipmentPanel;
            tooltipTransform = sceneView.TooltipRoot;
            tooltipText = sceneView.TooltipText;
            carriedItemTransform = sceneView.CarriedItemRoot;
            carriedItemIcon = sceneView.CarriedItemIcon;
            carriedItemAmount = sceneView.CarriedItemAmount;
            craftingPanelTransform = sceneView.CraftingPanel;
            recipeScrollRect = sceneView.RecipeScrollRect;
            materialSearchSlotTransform = sceneView.MaterialSearchSlot;
            materialSearchIcon = sceneView.MaterialSearchIcon;
            materialSearchLabel = sceneView.MaterialSearchLabel;
            craftingResultIcon = sceneView.CraftingResultIcon;
            craftingResultName = sceneView.CraftingResultName;
            craftingMaterialsText = sceneView.CraftingMaterialsText;
            craftingDescriptionText = sceneView.CraftingDescriptionText;
            craftButtonTransform = sceneView.CraftButtonRect;
            craftButtonBackground = sceneView.CraftButtonBackground;
            craftButtonLabel = sceneView.CraftButtonLabel;
            tooltipTransform.gameObject.SetActive(false);
            carriedItemTransform.gameObject.SetActive(false);
            quickbarTransform.gameObject.SetActive(true);

            quickSlotViews = new QuickSlotView[QuickSlotCount];
            for (int i = 0; i < quickSlotViews.Length; i++)
            {
                InventorySlotView slot = quickbarSlots[i];
                if (slot.KeyLabel != null)
                {
                    slot.KeyLabel.text = i == 9 ? "0" : (i + 1).ToString();
                }

                quickSlotViews[i] = new QuickSlotView
                {
                    rectTransform = slot.SlotRect,
                    background = slot.Background,
                    selectionOutline = slot.SelectionOutline,
                    icon = slot.Icon,
                    amount = slot.QuickAmount,
                    emptyColor = slot.EmptyColor,
                    occupiedColor = slot.OccupiedColor,
                    iconPlaceholder = slot.IconPlaceholderSprite
                };
            }

            int storageCount = storageSlots.Length;
            slotViews = new SlotView[storageCount];
            for (int i = 0; i < storageCount; i++)
            {
                InventorySlotView slot = storageSlots[i];
                slotViews[i] = ToSlotView(slot, QuickSlotCount + i);
            }

            equipmentSlotViews = new SlotView[PlayerInventory.EquipmentSlotCount];
            InventoryEquipmentSlot[] armorSlots =
            {
                InventoryEquipmentSlot.Helmet,
                InventoryEquipmentSlot.Chest,
                InventoryEquipmentSlot.Legs
            };
            for (int i = 0; i < armorSlots.Length; i++)
            {
                playerInventory.TryGetEquipmentSlotIndex(armorSlots[i], 0, out int inventoryIndex);
                InventorySlotView slot = armorSlotViews[i];
                equipmentSlotViews[i] = ToSlotView(slot, inventoryIndex);
            }

            for (int i = 0; i < 3; i++)
            {
                playerInventory.TryGetEquipmentSlotIndex(InventoryEquipmentSlot.Accessory, i, out int inventoryIndex);
                InventorySlotView slot = accessorySlots[i];
                equipmentSlotViews[3 + i] = ToSlotView(slot, inventoryIndex);
            }

            CreateSceneRecipeRows();
            if (materialSearchIcon != null)
            {
                materialSearchIcon.enabled = false;
            }

            if (materialSearchLabel != null)
            {
                materialSearchLabel.text = "재료 검색";
            }

            RefreshCraftingPanel();
            PositionQuickbar(false);
        }

        /// <summary>Scene에 저장된 직계 슬롯만 확인해 런타임 슬롯 생성을 막습니다.</summary>
        private static InventorySlotView[] GetAuthoredSceneSlots(RectTransform root, int expectedCount, string containerName)
        {
            InventorySlotView[] slots = root.GetComponentsInChildren<InventorySlotView>(true);
            if (root.childCount != expectedCount || slots.Length != expectedCount)
            {
                throw new InvalidOperationException(
                    $"{containerName}의 직계 자식은 {root.childCount}개, 슬롯은 {slots.Length}개입니다. {expectedCount}개 슬롯을 저장한 뒤 Tools/Undergrid/Populate Inventory Slots를 실행해 주세요.");
            }

            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i].transform.parent != root || !slots[i].IsConfigured)
                {
                    throw new InvalidOperationException(
                        $"{containerName} 슬롯 계층 또는 Prefab 참조가 올바르지 않습니다. Scene 슬롯 구성을 확인해 주세요.");
                }
            }

            return slots;
        }

        /// <summary>공통 Prefab 참조를 기존 슬롯 표시 처리기가 사용할 내부 참조로 변환합니다.</summary>
        private SlotView ToSlotView(InventorySlotView slot, int inventoryIndex)
        {
            // 보관함과 장비 칸은 숫자키 라벨을 숨기고 퀵슬롯 강조 테두리도 표시하지 않습니다.
            slot.KeyLabel.text = string.Empty;
            slot.QuickAmount.text = string.Empty;
            slot.SelectionOutline.enabled = false;
            return new SlotView
            {
                inventoryIndex = inventoryIndex,
                rectTransform = slot.SlotRect,
                background = slot.Background,
                iconTransform = slot.Icon.transform as RectTransform,
                icon = slot.Icon,
                amount = slot.Amount,
                emptyColor = slot.EmptyColor,
                occupiedColor = slot.OccupiedColor,
                iconPlaceholder = slot.IconPlaceholderSprite
            };
        }

        /// <summary>유효한 레시피 데이터만 행 Prefab으로 만들어 기존 제작 선택 흐름에 연결합니다.</summary>
        private void CreateSceneRecipeRows()
        {
            int recipeCount = craftingRecipes != null ? craftingRecipes.Length : 0;
            recipeButtonViews = new RecipeButtonView[recipeCount];
            int firstValidIndex = -1;
            for (int i = 0; i < recipeCount; i++)
            {
                CraftingRecipeData recipe = craftingRecipes[i];
                if (recipe == null || !recipe.IsValid)
                {
                    continue;
                }

                ItemId[] ingredientIds = new ItemId[recipe.IngredientCount];
                int[] ingredientAmounts = new int[recipe.IngredientCount];
                bool ingredientsValid = true;
                for (int ingredientIndex = 0; ingredientIndex < recipe.IngredientCount; ingredientIndex++)
                {
                    if (!recipe.TryGetIngredient(ingredientIndex, out CraftingIngredientData ingredient))
                    {
                        ingredientsValid = false;
                        break;
                    }

                    ingredientIds[ingredientIndex] = ingredient.ItemData.Id;
                    ingredientAmounts[ingredientIndex] = ingredient.Amount;
                }

                if (!ingredientsValid)
                {
                    continue;
                }

                InventoryRecipeRowView row = Instantiate(sceneView.RecipeRowPrefab, sceneView.RecipeListRoot);
                row.name = $"Recipe {i + 1}";
                row.Title.text = $"{recipe.ResultItem.DisplayName} x{recipe.ResultAmount}";
                if (row.RecipeIcon != null)
                {
                    SetCraftingItemIcon(row.RecipeIcon, recipe.ResultItem);
                    row.RecipeIcon.preserveAspect = true;
                }
                recipeButtonViews[i] = new RecipeButtonView
                {
                    rectTransform = row.RowRect,
                    background = row.Background,
                    label = row.Title,
                    recipe = recipe,
                    ingredientIds = ingredientIds,
                    ingredientAmounts = ingredientAmounts,
                    selectedColor = row.SelectedColor,
                    normalColor = row.NormalColor
                };
                if (firstValidIndex < 0)
                {
                    firstValidIndex = i;
                }
            }

            selectedCraftingRecipeIndex = firstValidIndex;
        }
        /// <summary>퀵슬롯·보관함·장비·제작 영역을 담을 화면 중앙 패널을 생성합니다.</summary>

        private void CreateInventoryPanel()
        {
            RectTransform panelTransform = CreateRectTransform(
                "Inventory Panel",
                inventoryCanvas.transform,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f));
            panelTransform.pivot = new Vector2(0.5f, 0.5f);
            panelTransform.sizeDelta = new Vector2(PanelWidth, PanelHeight);
            Image panelImage = panelTransform.gameObject.AddComponent<Image>();
            panelImage.color = new Color(0.055f, 0.065f, 0.085f, 0.96f);
            inventoryPanel = panelTransform.gameObject;

            RectTransform titleTransform = CreateRectTransform(
                "Title",
                panelTransform,
                new Vector2(0f, 1f),
                new Vector2(1f, 1f));
            titleTransform.pivot = new Vector2(0.5f, 1f);
            titleTransform.sizeDelta = new Vector2(-48f, 38f);
            titleTransform.anchoredPosition = new Vector2(0f, -10f);
            TextMeshProUGUI title = titleTransform.gameObject.AddComponent<TextMeshProUGUI>();
            ConfigureText(title, 36, TextAlignmentOptions.MidlineLeft);
            title.text = "Inventory";

            gridTransform = CreateRectTransform(
                "Slot Grid",
                panelTransform,
                new Vector2(0f, 1f),
                new Vector2(0f, 1f));
            gridTransform.pivot = new Vector2(0f, 1f);
            gridTransform.sizeDelta = new Vector2(
                PlayerInventory.StorageSlotCount * 0f + QuickSlotCount * SlotSize + (QuickSlotCount - 1) * SlotSpacing,
                StorageRows * SlotSize + (StorageRows - 1) * SlotSpacing);
            gridTransform.anchoredPosition = new Vector2(24f, -124f);
            slotGrid = gridTransform.gameObject.AddComponent<GridLayoutGroup>();
            slotGrid.startCorner = GridLayoutGroup.Corner.UpperLeft;
            slotGrid.startAxis = GridLayoutGroup.Axis.Horizontal;
            slotGrid.childAlignment = TextAnchor.UpperLeft;
            slotGrid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            slotGrid.constraintCount = GridColumnCount;
            slotGrid.cellSize = new Vector2(SlotSize, SlotSize);
            slotGrid.spacing = new Vector2(SlotSpacing, SlotSpacing);
        }
        /// <summary>PlayerInventory 용량만큼 슬롯 배경, 아이콘과 수량 표시를 생성합니다.</summary>

        private void CreateSlotViews()
        {
            int storageCount = Mathf.Min(
                PlayerInventory.StorageSlotCount,
                Mathf.Max(0, playerInventory.InventorySlotCount - QuickSlotCount));
            slotViews = new SlotView[storageCount];
            for (int i = 0; i < slotViews.Length; i++)
            {
                int inventoryIndex = QuickSlotCount + i;
                slotViews[i] = CreateSlotView($"Storage Slot {i + 1}", gridTransform, inventoryIndex);
            }
        }

        /// <summary>기존 인벤토리 첫 10개 슬롯을 참조하는 화면 하단 퀵슬롯을 생성합니다.</summary>
        private void CreateQuickbar()
        {
            if (playerInventory.InventorySlotCount < QuickSlotCount)
            {
                return;
            }

            quickbarTransform = CreateRectTransform(
                "Quickbar",
                inventoryCanvas.transform,
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f));
            quickbarTransform.pivot = new Vector2(0.5f, 0f);
            quickbarTransform.sizeDelta = new Vector2(
                QuickSlotCount * SlotSize + (QuickSlotCount - 1) * SlotSpacing,
                SlotSize);
            quickbarTransform.anchoredPosition = new Vector2(0f, 18f);

            // 호환 UI도 슬롯별 위치 계산 대신 같은 Grid 규칙으로 배치합니다.
            GridLayoutGroup quickbarGrid = quickbarTransform.gameObject.AddComponent<GridLayoutGroup>();
            quickbarGrid.startCorner = GridLayoutGroup.Corner.UpperLeft;
            quickbarGrid.startAxis = GridLayoutGroup.Axis.Horizontal;
            quickbarGrid.childAlignment = TextAnchor.UpperLeft;
            quickbarGrid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            quickbarGrid.constraintCount = QuickSlotCount;
            quickbarGrid.cellSize = new Vector2(SlotSize, SlotSize);
            quickbarGrid.spacing = new Vector2(SlotSpacing, SlotSpacing);

            quickbarFont = ResolveTmpFont();

            quickSlotViews = new QuickSlotView[QuickSlotCount];
            for (int i = 0; i < quickSlotViews.Length; i++)
            {
                RectTransform slotTransform = CreateRectTransform(
                    $"Hotbar Slot {i + 1}",
                    quickbarTransform,
                    new Vector2(0.5f, 0.5f),
                    new Vector2(0.5f, 0.5f));
                slotTransform.pivot = new Vector2(0.5f, 0.5f);

                Image background = slotTransform.gameObject.AddComponent<Image>();
                background.sprite = slotBackgroundSprite;
                background.color = EmptySlotBackgroundColor;
                background.raycastTarget = true;
                Outline selectionOutline = slotTransform.gameObject.AddComponent<Outline>();
                selectionOutline.effectColor = new Color(1f, 0.78f, 0.24f, 1f);
                selectionOutline.effectDistance = new Vector2(3f, 3f);
                selectionOutline.enabled = i == selectedQuickSlotIndex;

                RectTransform iconTransform = CreateRectTransform(
                    "Icon",
                    slotTransform,
                    new Vector2(0.5f, 0.5f),
                    new Vector2(0.5f, 0.5f));
                iconTransform.sizeDelta = new Vector2(SlotSize * 0.72f, SlotSize * 0.72f);
                Image icon = iconTransform.gameObject.AddComponent<Image>();
                icon.preserveAspect = true;
                icon.raycastTarget = false;
                icon.enabled = false;

                CreateQuickbarText(
                    "Key Label",
                    slotTransform,
                    new Vector2(0.04f, 0.72f),
                    new Vector2(0.42f, 0.98f),
                    i == 9 ? "0" : (i + 1).ToString(),
                    19f,
                    TextAlignmentOptions.TopLeft);
                TextMeshProUGUI amount = CreateQuickbarText(
                    "Amount",
                    slotTransform,
                    new Vector2(0.16f, 0.01f),
                    new Vector2(0.98f, 0.38f),
                    string.Empty,
                    20f,
                    TextAlignmentOptions.BottomRight);
                amount.color = new Color(1f, 0.9f, 0.55f, 1f);
                amount.fontStyle = FontStyles.Bold;

                quickSlotViews[i] = new QuickSlotView
                {
                    rectTransform = slotTransform,
                    background = background,
                    selectionOutline = selectionOutline,
                    icon = icon,
                    amount = amount,
                    emptyColor = EmptySlotBackgroundColor,
                    occupiedColor = OccupiedSlotBackgroundColor,
                    iconPlaceholder = slotBackgroundSprite
                };
            }

            RefreshAllQuickSlots();
            quickbarTransform.gameObject.SetActive(true);
            RefreshQuickbarLayout();
        }

        /// <summary>보관함과 장비 슬롯이 같은 공통 규격을 사용하도록 화면 요소를 생성합니다.</summary>
        private SlotView CreateSlotView(string objectName, Transform parent, int inventoryIndex)
        {
            RectTransform slotTransform = CreateRectTransform(objectName, parent, Vector2.zero, Vector2.one);
            slotTransform.anchorMin = new Vector2(0.5f, 0.5f);
            slotTransform.anchorMax = new Vector2(0.5f, 0.5f);
            slotTransform.pivot = new Vector2(0.5f, 0.5f);
            slotTransform.sizeDelta = new Vector2(SlotSize, SlotSize);
            Image background = slotTransform.gameObject.AddComponent<Image>();
            background.sprite = slotBackgroundSprite;
            background.color = EmptySlotBackgroundColor;
            background.raycastTarget = true;

            RectTransform iconTransform = CreateRectTransform(
                "Icon", slotTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            iconTransform.pivot = new Vector2(0.5f, 0.5f);
            iconTransform.sizeDelta = new Vector2(SlotSize * 0.72f, SlotSize * 0.72f);
            Image icon = iconTransform.gameObject.AddComponent<Image>();
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            icon.enabled = false;

            RectTransform amountTransform = CreateRectTransform(
                "Amount", slotTransform, new Vector2(0.16f, 0.01f), new Vector2(0.98f, 0.38f));
            TextMeshProUGUI amount = amountTransform.gameObject.AddComponent<TextMeshProUGUI>();
            ConfigureText(amount, 20, TextAlignmentOptions.MidlineRight);
            amount.enableAutoSizing = true;
            amount.fontSizeMin = 15f;
            amount.fontSizeMax = 20f;
            amount.color = new Color(1f, 0.9f, 0.55f, 1f);
            amount.fontStyle = FontStyles.Bold;
            Outline amountOutline = amount.gameObject.AddComponent<Outline>();
            amountOutline.effectColor = new Color(0f, 0f, 0f, 0.95f);
            amountOutline.effectDistance = new Vector2(1f, -1f);
            amountTransform.SetAsLastSibling();

            return new SlotView
            {
                inventoryIndex = inventoryIndex,
                rectTransform = slotTransform,
                background = background,
                iconTransform = iconTransform,
                icon = icon,
                amount = amount,
                emptyColor = EmptySlotBackgroundColor,
                occupiedColor = OccupiedSlotBackgroundColor,
                iconPlaceholder = slotBackgroundSprite
            };
        }

        /// <summary>가방과 분리된 방어구 세 칸 및 장신구 세 칸을 데이터 인덱스에 연결합니다.</summary>
        private void CreateEquipmentSlots()
        {
            equipmentSlotViews = new SlotView[PlayerInventory.EquipmentSlotCount];
            equipmentTransform = CreateRectTransform(
                "Equipment Slots",
                inventoryPanel.transform,
                new Vector2(0f, 1f),
                new Vector2(0f, 1f));
            equipmentTransform.pivot = new Vector2(0f, 1f);
            equipmentTransform.sizeDelta = new Vector2(3f * SlotSize + 2f * SlotSpacing, 272f);
            equipmentTransform.anchoredPosition = new Vector2(590f, -62f);

            CreateSectionLabel("Armor", equipmentTransform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, -2f), new Vector2(equipmentTransform.sizeDelta.x, 22f));
            InventoryEquipmentSlot[] armorSlots =
            {
                InventoryEquipmentSlot.Helmet,
                InventoryEquipmentSlot.Chest,
                InventoryEquipmentSlot.Legs
            };
            for (int i = 0; i < armorSlots.Length; i++)
            {
                CreateSectionLabel(
                    armorSlots[i].ToString(),
                    equipmentTransform,
                    new Vector2(0f, 1f),
                    new Vector2(0f, 1f),
                    new Vector2(0f, -25f - i * (SlotSize + SlotSpacing)),
                    new Vector2(74f, SlotSize));
                playerInventory.TryGetEquipmentSlotIndex(armorSlots[i], 0, out int inventoryIndex);
                equipmentSlotViews[i] = CreateSlotView(
                    $"{armorSlots[i]} Equipment Slot", equipmentTransform, inventoryIndex);
                equipmentSlotViews[i].rectTransform.anchorMin = new Vector2(0f, 1f);
                equipmentSlotViews[i].rectTransform.anchorMax = new Vector2(0f, 1f);
                equipmentSlotViews[i].rectTransform.pivot = new Vector2(0f, 1f);
                equipmentSlotViews[i].rectTransform.sizeDelta = new Vector2(SlotSize, SlotSize);
                equipmentSlotViews[i].rectTransform.anchoredPosition = new Vector2(80f, -25f - i * (SlotSize + SlotSpacing));
            }

            CreateSectionLabel("Accessories", equipmentTransform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, -188f), new Vector2(equipmentTransform.sizeDelta.x, 22f));
            for (int i = 0; i < 3; i++)
            {
                playerInventory.TryGetEquipmentSlotIndex(InventoryEquipmentSlot.Accessory, i, out int inventoryIndex);
                equipmentSlotViews[3 + i] = CreateSlotView(
                    $"Accessory Slot {i + 1}", equipmentTransform, inventoryIndex);
                equipmentSlotViews[3 + i].rectTransform.anchorMin = new Vector2(0f, 1f);
                equipmentSlotViews[3 + i].rectTransform.anchorMax = new Vector2(0f, 1f);
                equipmentSlotViews[3 + i].rectTransform.pivot = new Vector2(0f, 1f);
                equipmentSlotViews[3 + i].rectTransform.sizeDelta = new Vector2(SlotSize, SlotSize);
                equipmentSlotViews[3 + i].rectTransform.anchoredPosition = new Vector2(
                    i * (SlotSize + SlotSpacing), -215f);
            }
        }

        /// <summary>장비 부위 이름을 공통 영역 위에 표시합니다.</summary>
        private void CreateSectionLabel(
            string label,
            Transform parent,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 position,
            Vector2 size)
        {
            RectTransform labelTransform = CreateRectTransform(label, parent, anchorMin, anchorMax);
            labelTransform.pivot = new Vector2(0f, 1f);
            labelTransform.sizeDelta = size;
            labelTransform.anchoredPosition = position;
            TextMeshProUGUI text = labelTransform.gameObject.AddComponent<TextMeshProUGUI>();
            ConfigureText(text, 19, TextAlignmentOptions.Midline);
            text.text = label;
            text.color = new Color(0.9f, 0.9f, 0.92f, 1f);
            text.fontStyle = FontStyles.Bold;
        }

        /// <summary>인벤토리 상태에 맞는 Scene Dock으로 퀵슬롯을 옮겨 Inspector 배치를 따릅니다.</summary>
        private void PositionQuickbar(bool insideInventory)
        {
            if (quickbarTransform == null || inventoryPanel == null)
            {
                return;
            }

            if (usesSceneView)
            {
                RectTransform targetDock = insideInventory
                    ? sceneView.OpenQuickbarDock
                    : sceneView.ClosedQuickbarDock;

                // Scene 경로에서는 Dock이 배치를 담당하므로 컨테이너의 Inspector RectTransform을 보존합니다.
                if (quickbarTransform.parent != targetDock)
                {
                    quickbarTransform.SetParent(targetDock, false);
                }
                return;
            }

            quickbarTransform.SetParent(insideInventory ? inventoryPanel.transform : inventoryCanvas.transform, false);
            if (insideInventory)
            {
                quickbarTransform.anchorMin = new Vector2(0f, 1f);
                quickbarTransform.anchorMax = new Vector2(0f, 1f);
                quickbarTransform.pivot = new Vector2(0f, 1f);
                quickbarTransform.anchoredPosition = new Vector2(24f, -62f);
                quickbarTransform.localScale = Vector3.one;
            }
            else
            {
                quickbarTransform.anchorMin = new Vector2(0.5f, 0f);
                quickbarTransform.anchorMax = new Vector2(0.5f, 0f);
                quickbarTransform.pivot = new Vector2(0.5f, 0f);
                quickbarTransform.anchoredPosition = new Vector2(0f, 18f);
                RefreshQuickbarLayout();
            }
        }

        /// <summary>퀵슬롯의 키와 수량 텍스트를 공통 스타일로 구성합니다.</summary>
        private TextMeshProUGUI CreateQuickbarText(
            string objectName,
            Transform parent,
            Vector2 anchorMin,
            Vector2 anchorMax,
            string initialText,
            float fontSize,
            TextAlignmentOptions alignment)
        {
            RectTransform textTransform = CreateRectTransform(objectName, parent, anchorMin, anchorMax);
            TextMeshProUGUI text = textTransform.gameObject.AddComponent<TextMeshProUGUI>();
            text.font = quickbarFont;
            if (quickbarFont != null && quickbarFont.material != null)
            {
                // 비활성 부모 아래에서 생성되는 텍스트도 기본 SDF 머티리얼을 명시적으로 연결합니다.
                text.fontSharedMaterial = quickbarFont.material;
            }

            text.fontSize = fontSize;
            text.text = initialText;
            text.alignment = alignment;
            text.color = Color.white;
            text.raycastTarget = false;
            text.enableAutoSizing = true;
            text.fontSizeMin = Mathf.Max(15f, fontSize - 3f);
            text.fontSizeMax = fontSize;
            return text;
        }

        /// <summary>화면 크기에 맞춰 퀵슬롯이 Canvas 범위 안에 표시되도록 축소합니다.</summary>
        private void RefreshQuickbarLayout()
        {
            if (usesSceneView)
            {
                return;
            }

            if (quickbarTransform == null || inventoryCanvas == null)
            {
                return;
            }

            if (isOpen)
            {
                quickbarTransform.localScale = Vector3.one;
                return;
            }

            RectTransform canvasTransform = inventoryCanvas.transform as RectTransform;
            if (canvasTransform == null || canvasTransform.rect.width <= 0f)
            {
                return;
            }

            float availableWidth = Mathf.Max(1f, canvasTransform.rect.width - 24f);
            float availableHeight = Mathf.Max(1f, canvasTransform.rect.height - 24f);
            float scale = Mathf.Min(1f, availableWidth / quickbarTransform.sizeDelta.x);
            scale = Mathf.Min(scale, availableHeight / quickbarTransform.sizeDelta.y);
            quickbarTransform.localScale = Vector3.one * scale;
        }

        /// <summary>인벤토리의 현재 첫 10개 슬롯 값을 퀵슬롯에 반영합니다.</summary>
        private void RefreshAllQuickSlots()
        {
            if (quickSlotViews == null)
            {
                return;
            }

            for (int i = 0; i < quickSlotViews.Length; i++)
            {
                RefreshQuickSlot(i);
            }
        }

        /// <summary>한 퀵슬롯을 동일 인덱스의 실제 인벤토리 데이터로 갱신합니다.</summary>
        private void RefreshQuickSlot(int index)
        {
            if (quickSlotViews == null || index < 0 || index >= quickSlotViews.Length)
            {
                return;
            }

            QuickSlotView view = quickSlotViews[index];
            if (view.selectionOutline != null)
            {
                view.selectionOutline.enabled = index == selectedQuickSlotIndex;
            }

            if (!playerInventory.TryGetSlot(index, out InventorySlot slot) || slot.IsEmpty)
            {
                view.icon.gameObject.SetActive(false);
                view.icon.sprite = null;
                view.icon.enabled = false;
                view.amount.text = string.Empty;
                view.background.color = view.emptyColor;
                return;
            }

            bool isBeingCarried = selectedSlotIndex == index;

            if (playerInventory.TryGetItemData(slot.ItemId, out InventoryItemData itemData))
            {
                view.icon.sprite = itemData.Icon != null ? itemData.Icon : view.iconPlaceholder;
                bool showItemIcon = view.icon.sprite != null && !isBeingCarried;
                view.icon.gameObject.SetActive(showItemIcon);
                view.icon.enabled = showItemIcon;
                view.icon.color = GetItemIconColor(itemData);
            }
            else
            {
                view.icon.gameObject.SetActive(false);
                view.icon.sprite = null;
                view.icon.enabled = false;
                view.icon.color = Color.white;
            }

            view.amount.text = isBeingCarried ? string.Empty : slot.Amount.ToString();
            view.background.color = isBeingCarried ? view.emptyColor : view.occupiedColor;
        }
        /// <summary>커서 옆에 표시할 아이템 이름과 수량 Tooltip을 생성합니다.</summary>

        private void CreateTooltip()
        {
            tooltipTransform = CreateRectTransform(
                "Inventory Tooltip",
                inventoryCanvas.transform,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f));
            tooltipTransform.pivot = new Vector2(0f, 1f);
            tooltipTransform.sizeDelta = new Vector2(300f, 48f);

            tooltipText = tooltipTransform.gameObject.AddComponent<TextMeshProUGUI>();
            ConfigureText(tooltipText, 22, TextAlignmentOptions.MidlineLeft);
            tooltipText.overflowMode = TextOverflowModes.Overflow;
            tooltipText.color = new Color(1f, 0.94f, 0.76f, 1f);

            Outline tooltipOutline = tooltipText.gameObject.AddComponent<Outline>();
            tooltipOutline.effectColor = new Color(0f, 0f, 0f, 0.95f);
            tooltipOutline.effectDistance = new Vector2(1.5f, -1.5f);
            tooltipTransform.gameObject.SetActive(false);
        }

        /// <summary>선택한 아이템을 보여주는 비상호작용 커서 표시를 생성합니다.</summary>
        private void CreateCarriedItemView()
        {
            carriedItemTransform = CreateRectTransform(
                "Carried Inventory Item",
                inventoryCanvas.transform,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f));
            carriedItemTransform.pivot = new Vector2(0.5f, 0.5f);
            carriedItemTransform.sizeDelta = new Vector2(88f, 88f);
            carriedItemTransform.gameObject.AddComponent<CanvasGroup>().blocksRaycasts = false;

            RectTransform iconTransform = CreateRectTransform(
                "Icon",
                carriedItemTransform,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f));
            iconTransform.sizeDelta = new Vector2(64f, 64f);
            carriedItemIcon = iconTransform.gameObject.AddComponent<Image>();
            carriedItemIcon.preserveAspect = true;
            carriedItemIcon.raycastTarget = false;

            RectTransform amountTransform = CreateRectTransform(
                "Amount",
                carriedItemTransform,
                new Vector2(0.42f, 0.02f),
                new Vector2(1f, 0.34f));
            carriedItemAmount = amountTransform.gameObject.AddComponent<TextMeshProUGUI>();
            ConfigureText(carriedItemAmount, 22, TextAlignmentOptions.MidlineRight);
            carriedItemAmount.color = new Color(1f, 0.9f, 0.55f, 1f);
            carriedItemAmount.fontStyle = FontStyles.Bold;
            Outline amountOutline = carriedItemAmount.gameObject.AddComponent<Outline>();
            amountOutline.effectColor = new Color(0f, 0f, 0f, 0.95f);
            amountOutline.effectDistance = new Vector2(1.5f, -1.5f);
            carriedItemTransform.gameObject.SetActive(false);
        }

        /// <summary>기존 슬롯 인벤토리 옆에 레시피 목록, 결과 정보와 제작 입력을 구성합니다.</summary>
        private void CreateCraftingPanel()
        {
            craftingPanelTransform = CreateRectTransform(
                "Crafting Panel",
                inventoryPanel.transform,
                new Vector2(0f, 1f),
                new Vector2(0f, 1f));
            craftingPanelTransform.pivot = new Vector2(0f, 1f);
            craftingPanelTransform.sizeDelta = new Vector2(270f, 330f);
            craftingPanelTransform.anchoredPosition = new Vector2(770f, -42f);
            Image panelBackground = craftingPanelTransform.gameObject.AddComponent<Image>();
            panelBackground.color = new Color(0.09f, 0.105f, 0.13f, 1f);

            RectTransform titleTransform = CreateRectTransform(
                "Crafting Title",
                craftingPanelTransform,
                new Vector2(0.06f, 0.87f),
                new Vector2(0.94f, 0.98f));
            TextMeshProUGUI title = titleTransform.gameObject.AddComponent<TextMeshProUGUI>();
            ConfigureText(title, 30, TextAlignmentOptions.MidlineLeft);
            title.text = "Crafting";

            CreateCraftingRecipeButtons();

            RectTransform resultIconTransform = CreateRectTransform(
                "Crafting Result Icon",
                craftingPanelTransform,
                new Vector2(0.06f, 0.38f),
                new Vector2(0.25f, 0.53f));
            craftingResultIcon = resultIconTransform.gameObject.AddComponent<Image>();
            craftingResultIcon.preserveAspect = true;
            craftingResultIcon.raycastTarget = false;

            RectTransform resultNameTransform = CreateRectTransform(
                "Crafting Result Name",
                craftingPanelTransform,
                new Vector2(0.29f, 0.39f),
                new Vector2(0.94f, 0.52f));
            craftingResultName = resultNameTransform.gameObject.AddComponent<TextMeshProUGUI>();
            ConfigureText(craftingResultName, 24, TextAlignmentOptions.MidlineLeft);

            RectTransform materialsTransform = CreateRectTransform(
                "Crafting Materials",
                craftingPanelTransform,
                new Vector2(0.06f, 0.16f),
                new Vector2(0.94f, 0.35f));
            craftingMaterialsText = materialsTransform.gameObject.AddComponent<TextMeshProUGUI>();
            ConfigureText(craftingMaterialsText, 19, TextAlignmentOptions.TopLeft);

            craftButtonTransform = CreateRectTransform(
                "Craft Button",
                craftingPanelTransform,
                new Vector2(0.52f, 0.04f),
                new Vector2(0.94f, 0.13f));
            craftButtonBackground = craftButtonTransform.gameObject.AddComponent<Image>();
            craftButtonBackground.raycastTarget = false;
            RectTransform craftButtonLabelTransform = CreateRectTransform(
                "Label",
                craftButtonTransform,
                Vector2.zero,
                Vector2.one);
            craftButtonLabel = craftButtonLabelTransform.gameObject.AddComponent<TextMeshProUGUI>();
            ConfigureText(craftButtonLabel, 22, TextAlignmentOptions.Midline);
            craftButtonLabel.text = "Craft";
        }

        /// <summary>Inspector 레시피마다 선택 가능한 행을 만들고 UI에서 사용할 재료 ID를 캐시합니다.</summary>
        private void CreateCraftingRecipeButtons()
        {
            int recipeCount = craftingRecipes != null ? craftingRecipes.Length : 0;
            recipeButtonViews = new RecipeButtonView[recipeCount];
            RectTransform listTransform = CreateRectTransform(
                "Crafting Recipe List",
                craftingPanelTransform,
                new Vector2(0.06f, 0.56f),
                new Vector2(0.94f, 0.82f));

            int firstValidIndex = -1;
            for (int i = 0; i < recipeCount; i++)
            {
                CraftingRecipeData recipe = craftingRecipes[i];
                if (recipe == null || !recipe.IsValid)
                {
                    continue;
                }

                // ScriptableObject 참조를 DOD API가 받는 ID·수량 배열로 한 번 변환해 이후 갱신에서 재사용합니다.
                var ingredientIds = new ItemId[recipe.IngredientCount];
                var ingredientAmounts = new int[recipe.IngredientCount];
                bool ingredientsValid = true;
                for (int ingredientIndex = 0; ingredientIndex < recipe.IngredientCount; ingredientIndex++)
                {
                    if (!recipe.TryGetIngredient(ingredientIndex, out CraftingIngredientData ingredient))
                    {
                        ingredientsValid = false;
                        break;
                    }

                    ingredientIds[ingredientIndex] = ingredient.ItemData.Id;
                    ingredientAmounts[ingredientIndex] = ingredient.Amount;
                }

                if (!ingredientsValid)
                {
                    continue;
                }

                RectTransform rowTransform = CreateRectTransform(
                    $"Recipe {i + 1}",
                    listTransform,
                    new Vector2(0f, 1f),
                    new Vector2(1f, 1f));
                rowTransform.pivot = new Vector2(0.5f, 1f);
                rowTransform.sizeDelta = new Vector2(0f, 52f);
                rowTransform.anchoredPosition = new Vector2(0f, -i * 56f);
                Image rowBackground = rowTransform.gameObject.AddComponent<Image>();
                rowBackground.raycastTarget = false;

                RectTransform labelTransform = CreateRectTransform(
                    "Name",
                    rowTransform,
                    new Vector2(0.05f, 0f),
                    new Vector2(0.95f, 1f));
                TextMeshProUGUI label = labelTransform.gameObject.AddComponent<TextMeshProUGUI>();
                ConfigureText(label, 22, TextAlignmentOptions.MidlineLeft);
                label.text = $"{recipe.ResultItem.DisplayName} x{recipe.ResultAmount}";

                recipeButtonViews[i] = new RecipeButtonView
                {
                    rectTransform = rowTransform,
                    background = rowBackground,
                    label = label,
                    recipe = recipe,
                    ingredientIds = ingredientIds,
                    ingredientAmounts = ingredientAmounts,
                    selectedColor = new Color(0.28f, 0.34f, 0.4f, 1f),
                    normalColor = new Color(0.15f, 0.17f, 0.2f, 1f)
                };

                if (firstValidIndex < 0)
                {
                    firstValidIndex = i;
                }
            }

            selectedCraftingRecipeIndex = firstValidIndex;
        }
        /// <summary>제작 UI 클릭을 먼저 처리해 같은 입력이 인벤토리 슬롯 조작으로 전달되지 않게 합니다.</summary>
        private bool HandleCraftingPointerClick(Vector2 screenPosition)
        {
            if (craftingPanelTransform == null || !craftingPanelTransform.gameObject.activeInHierarchy)
            {
                return false;
            }

            if (IsPointerOverMaterialSearchSlot(screenPosition))
            {
                ApplySelectedSlotAsCraftingFilter();
                if (selectedSlotIndex >= 0)
                {
                    CancelItemSelection();
                }

                return true;
            }

            if (recipeButtonViews != null)
            {
                for (int i = 0; i < recipeButtonViews.Length; i++)
                {
                    RecipeButtonView view = recipeButtonViews[i];
                    if (view != null && view.rectTransform.gameObject.activeInHierarchy &&
                        RectTransformUtility.RectangleContainsScreenPoint(
                            view.rectTransform,
                            screenPosition,
                            null))
                    {
                        SelectCraftingRecipe(i);
                        return true;
                    }
                }
            }

            if (craftButtonTransform != null && RectTransformUtility.RectangleContainsScreenPoint(
                    craftButtonTransform,
                    screenPosition,
                    null))
            {
                CraftSelectedRecipe();
                return true;
            }

            return RectTransformUtility.RectangleContainsScreenPoint(
                craftingPanelTransform,
                screenPosition,
                null);
        }

        /// <summary>현재 선택 레시피의 재료와 결과물 수용 가능 여부를 확인합니다.</summary>
        private bool IsSelectedRecipeCraftable()
        {
            if (playerInventory == null || recipeButtonViews == null || selectedCraftingRecipeIndex < 0 ||
                selectedCraftingRecipeIndex >= recipeButtonViews.Length)
            {
                return false;
            }

            RecipeButtonView view = recipeButtonViews[selectedCraftingRecipeIndex];
            return view != null && view.recipe.StationType == CraftingStationType.Basic &&
                   playerInventory.CanCraft(
                       view.ingredientIds,
                       view.ingredientAmounts,
                       view.recipe.ResultItem.Id,
                       view.recipe.ResultAmount);
        }

        /// <summary>인벤토리 수량을 기준으로 레시피 강조, 재료 현황과 제작 버튼 상태를 갱신합니다.</summary>
        private void RefreshCraftingPanel()
        {
            if (recipeButtonViews == null)
            {
                return;
            }

            for (int i = 0; i < recipeButtonViews.Length; i++)
            {
                RecipeButtonView view = recipeButtonViews[i];
                if (view != null)
                {
                    bool visible = !hasCraftingMaterialFilter || RecipeContainsIngredient(view, craftingMaterialFilterId);
                    if (view.rectTransform.gameObject.activeSelf != visible)
                    {
                        view.rectTransform.gameObject.SetActive(visible);
                    }

                    view.background.color = i == selectedCraftingRecipeIndex
                        ? view.selectedColor
                        : view.normalColor;
                }
            }

            if (selectedCraftingRecipeIndex < 0 || selectedCraftingRecipeIndex >= recipeButtonViews.Length ||
                recipeButtonViews[selectedCraftingRecipeIndex] == null)
            {
                craftingResultIcon.sprite = null;
                craftingResultIcon.enabled = false;
                craftingResultName.text = "레시피를 선택하세요";
                craftingMaterialsText.text = string.Empty;
                if (craftingDescriptionText != null)
                {
                    craftingDescriptionText.text = string.Empty;
                }
                craftButtonBackground.color = GetCraftUnavailableColor();
                craftButtonLabel.color = GetCraftDisabledTextColor();
                return;
            }

            RecipeButtonView selected = recipeButtonViews[selectedCraftingRecipeIndex];
            CraftingRecipeData recipe = selected.recipe;
            SetCraftingItemIcon(craftingResultIcon, recipe.ResultItem);
            craftingResultName.text = $"{recipe.ResultItem.DisplayName} x{recipe.ResultAmount}";
            if (craftingDescriptionText != null)
            {
                craftingDescriptionText.text = string.IsNullOrWhiteSpace(recipe.Description)
                    ? "설명이 등록되지 않았습니다."
                    : recipe.Description;
            }

            craftingMaterialsText.text = $"설비: {GetStationDisplayName(recipe.StationType)}\n필요 재료";
            for (int i = 0; i < selected.ingredientIds.Length; i++)
            {
                int ownedAmount = playerInventory.GetItemCount(selected.ingredientIds[i]);
                playerInventory.TryGetItemData(selected.ingredientIds[i], out InventoryItemData itemData);
                string itemName = itemData != null
                    ? itemData.DisplayName
                    : $"Item {selected.ingredientIds[i].Value}";
                craftingMaterialsText.text +=
                    $"\n{itemName}: {selected.ingredientAmounts[i]} / 보유 {ownedAmount}";
            }

            bool canCraft = IsSelectedRecipeCraftable();
            craftButtonBackground.color = canCraft ? GetCraftAvailableColor() : GetCraftUnavailableColor();
            craftButtonLabel.color = canCraft ? Color.white : GetCraftDisabledTextColor();
        }

        /// <summary>제작 가능 상태의 버튼 배경색을 Scene 설정 또는 호환 경로에서 반환합니다.</summary>
        private Color GetCraftAvailableColor() => usesSceneView
            ? sceneView.CraftAvailableColor
            : new Color(0.18f, 0.42f, 0.25f, 1f);

        /// <summary>제작 불가 상태의 버튼 배경색을 Scene 설정 또는 호환 경로에서 반환합니다.</summary>
        private Color GetCraftUnavailableColor() => usesSceneView
            ? sceneView.CraftUnavailableColor
            : new Color(0.24f, 0.25f, 0.28f, 1f);

        /// <summary>제작 불가 상태의 글자색을 Scene 설정 또는 호환 경로에서 반환합니다.</summary>
        private Color GetCraftDisabledTextColor() => usesSceneView
            ? sceneView.CraftDisabledTextColor
            : new Color(0.68f, 0.68f, 0.68f, 1f);

        /// <summary>설비 유형을 UI에서 읽기 쉬운 한국어 이름으로 바꿉니다.</summary>
        private static string GetStationDisplayName(CraftingStationType stationType)
        {
            switch (stationType)
            {
                case CraftingStationType.Basic:
                    return "기본 제작";
                case CraftingStationType.Workbench:
                    return "작업대";
                case CraftingStationType.Furnace:
                    return "용광로";
                case CraftingStationType.Anvil:
                    return "모루";
                default:
                    return "알 수 없음";
            }
        }

        /// <summary>커서 입력과 호버 슬롯을 확인하고 Tooltip 및 선택 표시를 갱신합니다.</summary>

        private void UpdateHoveredSlot()
        {
            Vector2 mousePosition = Input.mousePosition;
            if (Input.GetMouseButtonDown(1) && IsPointerOverMaterialSearchSlot(mousePosition))
            {
                ClearCraftingMaterialFilter();
                draggingCraftingFilter = false;
                return;
            }

            if (Input.GetMouseButtonDown(0))
            {
                if (draggingCraftingFilter)
                {
                    // 들고 있는 검색 아이콘을 다시 슬롯에 놓거나 슬롯 밖에서 버립니다.
                    if (IsPointerOverMaterialSearchSlot(mousePosition))
                    {
                        EndCraftingFilterDrag();
                    }
                    else
                    {
                        ClearCraftingMaterialFilter();
                    }

                    return;
                }

                bool clickedSearchSlot = IsPointerOverMaterialSearchSlot(mousePosition);
                if (selectedSlotIndex < 0 && clickedSearchSlot && hasCraftingMaterialFilter)
                {
                    // 검색 아이콘은 클릭으로 집은 뒤 다음 클릭까지 커서에 유지합니다.
                    draggingCraftingFilter = true;
                    BeginCraftingFilterDrag(mousePosition);
                }
                else if (!HandleCraftingPointerClick(mousePosition))
                {
                    HandleInventoryPointerClick(mousePosition);
                }
            }

            if (Input.GetMouseButtonUp(0))
            {
                if (!draggingCraftingFilter && selectedSlotIndex >= 0 &&
                    IsPointerOverMaterialSearchSlot(mousePosition))
                {
                    ApplySelectedSlotAsCraftingFilter();
                    CancelItemSelection();
                }
            }

            if (draggingCraftingFilter)
            {
                if (tooltipTransform != null)
                {
                    tooltipTransform.gameObject.SetActive(false);
                }

                UpdateCarriedItemPosition(mousePosition);
                return;
            }

            if (selectedSlotIndex >= 0)
            {
                if (tooltipTransform != null)
                {
                    tooltipTransform.gameObject.SetActive(false);
                }

                UpdateCarriedItemPosition(mousePosition);
                return;
            }

            int hoveredIndex = FindHoveredSlotIndex(mousePosition);
            if (hoveredIndex != hoveredSlotIndex)
            {
                hoveredSlotIndex = hoveredIndex;
                if (hoveredSlotIndex >= 0)
                {
                    RefreshTooltipContent(hoveredSlotIndex);
                }
                else
                {
                    tooltipTransform.gameObject.SetActive(false);
                }
            }

            if (hoveredSlotIndex >= 0 && tooltipTransform.gameObject.activeSelf)
            {
                PositionTooltip(mousePosition);
            }
        }

        /// <summary>화면 좌표가 재료 검색 슬롯 안에 있는지 판정합니다.</summary>
        private bool IsPointerOverMaterialSearchSlot(Vector2 screenPosition)
        {
            return materialSearchSlotTransform != null && materialSearchSlotTransform.gameObject.activeInHierarchy &&
                   RectTransformUtility.RectangleContainsScreenPoint(materialSearchSlotTransform, screenPosition, null);
        }

        /// <summary>선택 중인 실제 아이템을 검색 조건으로 복사하며 슬롯 데이터는 그대로 둡니다.</summary>
        private void ApplySelectedSlotAsCraftingFilter()
        {
            if (selectedSlotIndex < 0 || playerInventory == null ||
                !playerInventory.TryGetSlot(selectedSlotIndex, out InventorySlot slot) || slot.IsEmpty ||
                !playerInventory.TryGetItemData(slot.ItemId, out InventoryItemData itemData))
            {
                return;
            }

            hasCraftingMaterialFilter = true;
            craftingMaterialFilterId = itemData.Id;
            RefreshCraftingMaterialSearchIcon();

            if (materialSearchLabel != null)
            {
                materialSearchLabel.text = itemData.DisplayName;
            }

            SelectFirstVisibleRecipe();
            RefreshCraftingPanel();
        }

        /// <summary>검색 조건을 해제하고 모든 레시피를 다시 표시합니다.</summary>
        private void ClearCraftingMaterialFilter()
        {
            hasCraftingMaterialFilter = false;
            craftingMaterialFilterId = default;
            draggingCraftingFilter = false;
            if (materialSearchIcon != null)
            {
                materialSearchIcon.sprite = null;
                materialSearchIcon.enabled = false;
                materialSearchIcon.color = Color.white;
            }

            if (carriedItemTransform != null)
            {
                if (selectedSlotIndex < 0)
                {
                    carriedItemTransform.gameObject.SetActive(false);
                }
            }

            if (materialSearchLabel != null)
            {
                materialSearchLabel.text = "재료 검색";
            }

            SelectFirstVisibleRecipe();
            RefreshCraftingPanel();
        }

        /// <summary>검색 슬롯의 현재 조건 아이콘을 실제 아이템 Sprite와 동일한 색 규칙으로 표시합니다.</summary>
        private void RefreshCraftingMaterialSearchIcon()
        {
            if (materialSearchIcon == null)
            {
                return;
            }

            if (hasCraftingMaterialFilter && playerInventory != null &&
                playerInventory.TryGetItemData(craftingMaterialFilterId, out InventoryItemData itemData))
            {
                SetCraftingItemIcon(materialSearchIcon, itemData);
                return;
            }

            materialSearchIcon.sprite = null;
            materialSearchIcon.enabled = false;
            materialSearchIcon.color = Color.white;
        }

        /// <summary>검색 조건을 복제해 커서에 표시하고 실제 인벤토리 슬롯은 변경하지 않습니다.</summary>
        private void BeginCraftingFilterDrag(Vector2 mousePosition)
        {
            if (playerInventory == null || carriedItemTransform == null || carriedItemIcon == null ||
                carriedItemAmount == null || materialSearchIcon == null ||
                !playerInventory.TryGetItemData(craftingMaterialFilterId, out InventoryItemData itemData))
            {
                return;
            }

            carriedItemIcon.sprite = itemData.Icon;
            carriedItemIcon.color = GetItemIconColor(itemData);
            carriedItemIcon.enabled = itemData.Icon != null;
            carriedItemAmount.text = string.Empty;
            carriedItemTransform.gameObject.SetActive(carriedItemIcon.enabled);
            materialSearchIcon.enabled = false;
            carriedItemTransform.SetAsLastSibling();
            UpdateCarriedItemPosition(mousePosition);
        }

        /// <summary>검색 슬롯 안에 놓인 드래그 표시를 닫고 원래 검색 아이콘을 복원합니다.</summary>
        private void EndCraftingFilterDrag()
        {
            draggingCraftingFilter = false;
            if (carriedItemTransform != null)
            {
                carriedItemTransform.gameObject.SetActive(false);
            }

            RefreshCraftingMaterialSearchIcon();
        }

        /// <summary>제작 UI 아이콘은 실제 Sprite가 있을 때만 표시하고 인벤토리와 같은 색 규칙을 적용합니다.</summary>
        private void SetCraftingItemIcon(Image target, InventoryItemData itemData)
        {
            if (target == null)
            {
                return;
            }

            Sprite icon = itemData != null ? itemData.Icon : null;
            target.sprite = icon;
            target.color = GetItemIconColor(itemData);
            target.preserveAspect = true;
            target.enabled = icon != null;
        }

        /// <summary>현재 조건에 맞는 첫 레시피를 선택하고 스크롤 목록을 위로 되돌립니다.</summary>
        private void SelectFirstVisibleRecipe()
        {
            selectedCraftingRecipeIndex = -1;
            if (recipeScrollRect != null)
            {
                recipeScrollRect.verticalNormalizedPosition = 1f;
            }

            for (int i = 0; recipeButtonViews != null && i < recipeButtonViews.Length; i++)
            {
                RecipeButtonView view = recipeButtonViews[i];
                if (view == null || (hasCraftingMaterialFilter &&
                                     !RecipeContainsIngredient(view, craftingMaterialFilterId)))
                {
                    continue;
                }

                selectedCraftingRecipeIndex = i;
                break;
            }
        }

        /// <summary>레시피 재료 목록에 검색 아이템 ID가 포함되는지 확인합니다.</summary>
        private static bool RecipeContainsIngredient(RecipeButtonView view, ItemId itemId)
        {
            for (int i = 0; i < view.ingredientIds.Length; i++)
            {
                if (view.ingredientIds[i] == itemId)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// 슬롯 클릭을 선택 또는 이동 확정으로 해석합니다. 선택 중에는 원본 데이터를 유지하고,
        /// 두 번째 슬롯 클릭에서만 PlayerInventory를 통해 DOD 슬롯 배열을 변경합니다.
        /// </summary>
        public bool HandleSlotClick(int slotIndex)
        {
            if (!isOpen || playerInventory == null ||
                !playerInventory.TryGetSlot(slotIndex, out InventorySlot clickedSlot))
            {
                return false;
            }

            if (selectedSlotIndex < 0)
            {
                if (clickedSlot.IsEmpty)
                {
                    return false;
                }

                selectedSlotIndex = slotIndex;
                hoveredSlotIndex = -1;
                if (tooltipTransform != null)
                {
                    tooltipTransform.gameObject.SetActive(false);
                }

                RefreshSlot(slotIndex);
                UpdateCarriedItemView();
                UpdateCarriedItemPosition(Input.mousePosition);
                return true;
            }

            if (slotIndex == selectedSlotIndex)
            {
                CancelItemSelection();
                return true;
            }

            if (!playerInventory.TryGetSlot(selectedSlotIndex, out InventorySlot sourceSlot) || sourceSlot.IsEmpty)
            {
                CancelItemSelection();
                return false;
            }

            if (!playerInventory.TryMoveSlots(selectedSlotIndex, slotIndex))
            {
                return false;
            }

            CancelItemSelection();
            RefreshSlot(slotIndex);
            return true;
        }

        /// <summary>선택 표시만 해제하며, 실제 슬롯 데이터는 변경하지 않습니다.</summary>
        public void CancelItemSelection()
        {
            int previousSelectedIndex = selectedSlotIndex;
            selectedSlotIndex = -1;
            hoveredSlotIndex = -1;

            if (carriedItemTransform != null)
            {
                carriedItemTransform.gameObject.SetActive(false);
            }

            if (tooltipTransform != null)
            {
                tooltipTransform.gameObject.SetActive(false);
            }

            RefreshSlot(previousSelectedIndex);
        }

        /// <summary>슬롯 밖 클릭은 패널 경계를 확인하고 인벤토리 밖이면 선택을 취소합니다.</summary>
        private void HandleInventoryPointerClick(Vector2 screenPosition)
        {
            int clickedSlot = FindHoveredSlotIndex(screenPosition);
            if (clickedSlot >= 0)
            {
                HandleSlotClick(clickedSlot);
                return;
            }

            RectTransform panelTransform = inventoryPanel != null
                ? inventoryPanel.transform as RectTransform
                : null;
            bool isOutsideInventory = panelTransform == null ||
                                      !RectTransformUtility.RectangleContainsScreenPoint(
                                          panelTransform,
                                          screenPosition,
                                          null);
            if (isOutsideInventory)
            {
                CancelItemSelection();
            }
        }
        /// <summary>화면 좌표가 포함된 슬롯의 인덱스를 반환합니다.</summary>

        private int FindHoveredSlotIndex(Vector2 screenPosition)
        {
            for (int i = 0; quickSlotViews != null && i < quickSlotViews.Length; i++)
            {
                if (RectTransformUtility.RectangleContainsScreenPoint(
                        quickSlotViews[i].rectTransform,
                        screenPosition,
                        null))
                {
                    return i;
                }
            }

            for (int i = 0; slotViews != null && i < slotViews.Length; i++)
            {
                // Screen Space Overlay는 카메라 없이 화면 좌표와 슬롯 RectTransform을 비교할 수 있습니다.
                if (RectTransformUtility.RectangleContainsScreenPoint(
                        slotViews[i].rectTransform,
                        screenPosition,
                        null))
                {
                    return slotViews[i].inventoryIndex;
                }
            }

            for (int i = 0; equipmentSlotViews != null && i < equipmentSlotViews.Length; i++)
            {
                if (RectTransformUtility.RectangleContainsScreenPoint(
                        equipmentSlotViews[i].rectTransform,
                        screenPosition,
                        null))
                {
                    return equipmentSlotViews[i].inventoryIndex;
                }
            }

            return -1;
        }
        /// <summary>도움말 상태를 최신 데이터에 맞게 갱신합니다.</summary>

        private void RefreshTooltipContent(int slotIndex)
        {
            if (!playerInventory.TryGetSlot(slotIndex, out InventorySlot slot) || slot.IsEmpty)
            {
                tooltipTransform.gameObject.SetActive(false);
                return;
            }

            string itemName = playerInventory.TryGetItemData(slot.ItemId, out InventoryItemData itemData)
                ? itemData.DisplayName
                : $"Item {slot.ItemId.Value}";
            tooltipText.text = $"{itemName} ({slot.Amount})";
            tooltipTransform.gameObject.SetActive(true);
            PositionTooltip(Input.mousePosition);
        }
        /// <summary>화면 바깥으로 벗어나지 않도록 Tooltip 위치를 계산합니다.</summary>

        private void PositionTooltip(Vector2 screenPosition)
        {
            RectTransform canvasTransform = inventoryCanvas.transform as RectTransform;
            // 화면 좌표를 Canvas 로컬 좌표로 바꿔 해상도 배율과 무관하게 커서 옆에 배치합니다.
            if (canvasTransform == null ||
                !RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    canvasTransform,
                    screenPosition,
                    null,
                    out Vector2 localPosition))
            {
                return;
            }

            Rect canvasBounds = canvasTransform.rect;
            Rect tooltipBounds = tooltipTransform.rect;
            float x = Mathf.Clamp(
                localPosition.x + 18f,
                canvasBounds.xMin + 8f,
                canvasBounds.xMax - tooltipBounds.width - 8f);
            float y = Mathf.Clamp(
                localPosition.y - 22f,
                canvasBounds.yMin + tooltipBounds.height + 8f,
                canvasBounds.yMax - 8f);
            tooltipTransform.anchoredPosition = new Vector2(x, y);
        }
        /// <summary>현재 화면 크기에 맞춰 인벤토리 UI 배치를 갱신합니다.</summary>

        private void RefreshResponsiveLayout()
        {
            if (usesSceneView)
            {
                return;
            }

            if (inventoryPanel == null || inventoryCanvas == null)
            {
                return;
            }

            RectTransform canvasTransform = inventoryCanvas.transform as RectTransform;
            if (canvasTransform == null || canvasTransform.rect.width <= 0f || canvasTransform.rect.height <= 0f)
            {
                return;
            }

            float scale = Mathf.Min(
                1f,
                Mathf.Min(
                    Mathf.Max(1f, canvasTransform.rect.width - 24f) / PanelWidth,
                    Mathf.Max(1f, canvasTransform.rect.height - 24f) / PanelHeight));
            inventoryPanel.transform.localScale = Vector3.one * scale;
            if (isOpen)
            {
                quickbarTransform.localScale = Vector3.one;
            }
        }
        /// <summary>반응형 레이아웃 비교에 사용할 화면 크기를 기억합니다.</summary>

        private void CacheScreenSize()
        {
            lastScreenWidth = Screen.width;
            lastScreenHeight = Screen.height;
        }
        /// <summary>모든 슬롯 표시를 인벤토리의 현재 데이터와 동기화합니다.</summary>

        private void RefreshAllSlots()
        {
            if (slotViews == null)
            {
                return;
            }

            RefreshAllQuickSlots();

            for (int i = 0; i < slotViews.Length; i++)
            {
                RefreshSlot(slotViews[i].inventoryIndex);
            }

            for (int i = 0; i < equipmentSlotViews.Length; i++)
            {
                RefreshSlot(equipmentSlotViews[i].inventoryIndex);
            }
        }
        /// <summary>지정 슬롯의 아이콘, 배경 및 수량 표시를 최신 값으로 갱신합니다.</summary>

        private void RefreshSlot(int index)
        {
            if (!playerInventory.TryGetSlot(index, out InventorySlot slot))
            {
                return;
            }

            if (index < QuickSlotCount)
            {
                RefreshQuickSlot(index);
                return;
            }

            SlotView view = FindSlotView(index);
            if (view == null)
            {
                return;
            }

            RefreshSlotView(view, slot, index);
        }

        /// <summary>저장 인덱스에 대응하는 보관함 또는 장비 표시 참조를 찾습니다.</summary>
        private SlotView FindSlotView(int inventoryIndex)
        {
            for (int i = 0; i < slotViews.Length; i++)
            {
                if (slotViews[i].inventoryIndex == inventoryIndex)
                {
                    return slotViews[i];
                }
            }

            for (int i = 0; i < equipmentSlotViews.Length; i++)
            {
                if (equipmentSlotViews[i].inventoryIndex == inventoryIndex)
                {
                    return equipmentSlotViews[i];
                }
            }

            return null;
        }

        /// <summary>한 슬롯의 공통 배경·아이콘·수량 표현을 실제 인벤토리 상태와 맞춥니다.</summary>
        private void RefreshSlotView(SlotView view, InventorySlot slot, int index)
        {
            if (slot.IsEmpty)
            {
                view.iconTransform.gameObject.SetActive(false);
                view.icon.sprite = null;
                view.icon.enabled = false;
                view.icon.color = Color.white;
                view.amount.text = string.Empty;
                view.background.color = view.emptyColor;
                return;
            }

            if (playerInventory.TryGetItemData(slot.ItemId, out InventoryItemData itemData))
            {
                view.icon.sprite = itemData.Icon != null ? itemData.Icon : view.iconPlaceholder;
                bool showItemIcon = view.icon.sprite != null && selectedSlotIndex != index;
                view.iconTransform.gameObject.SetActive(showItemIcon);
                view.icon.enabled = showItemIcon;
                view.icon.color = GetItemIconColor(itemData);
            }
            else
            {
                view.iconTransform.gameObject.SetActive(false);
                view.icon.sprite = null;
                view.icon.enabled = false;
                view.icon.color = Color.white;
            }

            view.amount.text = selectedSlotIndex == index ? string.Empty : slot.Amount.ToString();
            // 선택 중에는 점유 강조색만 감춰 슬롯 공통 배경을 유지하고 아이템 표시만 분리합니다.
            view.background.color = selectedSlotIndex == index
                ? view.emptyColor
                : view.occupiedColor;
        }
        /// <summary>선택된 원본 슬롯의 아이템 데이터로 커서 표시를 갱신합니다.</summary>

        private void UpdateCarriedItemView()
        {
            if (selectedSlotIndex < 0 || carriedItemTransform == null ||
                !playerInventory.TryGetSlot(selectedSlotIndex, out InventorySlot slot) || slot.IsEmpty)
            {
                if (carriedItemTransform != null)
                {
                    carriedItemTransform.gameObject.SetActive(false);
                }

                return;
            }

            if (playerInventory.TryGetItemData(slot.ItemId, out InventoryItemData itemData))
            {
                carriedItemIcon.sprite = itemData.Icon != null
                    ? itemData.Icon
                    : GetIconPlaceholder();
                carriedItemIcon.enabled = carriedItemIcon.sprite != null;
                carriedItemIcon.color = GetItemIconColor(itemData);
            }
            else
            {
                carriedItemIcon.sprite = null;
                carriedItemIcon.enabled = false;
                carriedItemIcon.color = Color.white;
            }

            carriedItemAmount.text = slot.Amount.ToString();
            carriedItemTransform.gameObject.SetActive(true);
        }
        /// <summary>커서 표시 UI를 화면 좌표에 맞춰 이동합니다.</summary>

        private void UpdateCarriedItemPosition(Vector2 screenPosition)
        {
            if (carriedItemTransform == null || !carriedItemTransform.gameObject.activeSelf)
            {
                return;
            }

            RectTransform canvasTransform = inventoryCanvas.transform as RectTransform;
            if (canvasTransform != null && RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    canvasTransform,
                    screenPosition,
                    null,
                    out Vector2 localPosition))
            {
                // 커서 중심에서 살짝 비켜 표시해 마우스 위치를 가리지 않고 화면 좌표를 따릅니다.
                carriedItemTransform.anchoredPosition = localPosition + new Vector2(30f, -30f);
            }
        }
        /// <summary>실제 아이콘은 원본 색을 유지하고 임시 Sprite만 종류별 색으로 구분합니다.</summary>

        private Color GetItemIconColor(InventoryItemData itemData)
        {
            if (itemData == null || itemData.Icon != null)
            {
                return Color.white;
            }

            ItemId itemId = itemData.Id;
            if (usesSceneView)
            {
                if (itemId.Value == CopperOreItemId)
                {
                    return sceneView.CopperIconColor;
                }

                if (itemId.Value == IronOreItemId)
                {
                    return sceneView.IronIconColor;
                }

                if (itemId.Value == DirtItemId)
                {
                    return sceneView.DirtIconColor;
                }

                if (itemId.Value == StoneItemId)
                {
                    return sceneView.StoneIconColor;
                }

                if (itemId.Value == StoneWeaponItemId)
                {
                    return sceneView.StoneIconColor;
                }

                return Color.white;
            }

            // 광물 타일과 같은 색상 규칙을 사용해 공통 임시 Sprite만으로 종류를 구분합니다.
            if (itemId.Value == CopperOreItemId)
            {
                return CopperOreIconColor;
            }

            if (itemId.Value == IronOreItemId)
            {
                return IronOreIconColor;
            }

            if (itemId.Value == DirtItemId)
            {
                return DirtIconColor;
            }

            if (itemId.Value == StoneItemId)
            {
                return StoneIconColor;
            }

            if (itemId.Value == StoneWeaponItemId)
            {
                return StoneIconColor;
            }

            return Color.white;
        }

        /// <summary>Sprite가 비어 있는 아이템을 표시할 공통 임시 Sprite를 반환합니다.</summary>
        private Sprite GetIconPlaceholder()
        {
            if (usesSceneView)
            {
                return sceneView.SlotPrefab.IconPlaceholderSprite;
            }

            return slotBackgroundSprite;
        }
        /// <summary>변경된 슬롯 값으로 해당 슬롯의 화면 표시를 갱신합니다.</summary>

        private void OnSlotChanged(int index, InventorySlot slot)
        {
            // 퀵슬롯은 인벤토리 패널이 닫혀 있어도 같은 슬롯 변경을 즉시 표시합니다.
            if (index < QuickSlotCount)
            {
                RefreshQuickSlot(index);
            }

            if (isOpen)
            {
                RefreshSlot(index);
                if (index == selectedSlotIndex)
                {
                    if (slot.IsEmpty)
                    {
                        CancelItemSelection();
                    }
                    else
                    {
                        UpdateCarriedItemView();
                        UpdateCarriedItemPosition(Input.mousePosition);
                    }
                }

                if (index == hoveredSlotIndex)
                {
                    RefreshTooltipContent(index);
                }

                RefreshCraftingPanel();
            }
        }
        /// <summary>지정 부모 아래에 RectTransform 기반 UI 오브젝트를 생성하고 Anchor를 설정합니다.</summary>

        private RectTransform CreateRectTransform(
            string objectName,
            Transform parent,
            Vector2 anchorMin,
            Vector2 anchorMax)
        {
            var uiObject = new GameObject(objectName, typeof(RectTransform));
            RectTransform rectTransform = uiObject.GetComponent<RectTransform>();
            rectTransform.SetParent(parent, false);
            rectTransform.anchorMin = anchorMin;
            rectTransform.anchorMax = anchorMax;
            rectTransform.offsetMin = Vector2.zero;
            rectTransform.offsetMax = Vector2.zero;
            return rectTransform;
        }
        /// <summary>TMP 표시 요소의 글꼴, 자동 크기 조정과 넘침 처리를 공통 설정합니다.</summary>
        private void ConfigureText(TextMeshProUGUI text, int fontSize, TextAlignmentOptions alignment)
        {
            text.font = quickbarFont;
            if (quickbarFont != null && quickbarFont.material != null)
            {
                text.fontSharedMaterial = quickbarFont.material;
            }

            text.fontSize = fontSize;
            text.color = Color.white;
            text.alignment = alignment;
            text.raycastTarget = false;
            text.enableAutoSizing = true;
            text.fontSizeMin = Mathf.Max(15f, fontSize - 3f);
            text.fontSizeMax = fontSize;
            text.enableWordWrapping = true;
            text.overflowMode = TextOverflowModes.Truncate;
        }

        /// <summary>프로젝트 기본 TMP Font Asset을 우선 사용하고 포함된 Liberation Sans를 대체로 찾습니다.</summary>
        private static TMP_FontAsset ResolveTmpFont()
        {
            TMP_FontAsset font = Resources.Load<TMP_Settings>("TMP Settings") != null
                ? TMP_Settings.defaultFontAsset
                : null;
            if (font != null && font.material != null)
            {
                return font;
            }

            return Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
        }
    }
}
