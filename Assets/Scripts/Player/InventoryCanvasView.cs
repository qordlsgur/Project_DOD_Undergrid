using UnityEngine;
using TMPro;
using UnityEngine.UI;

namespace Prohect_DOD_Undergird.Player
{
    /// <summary>Scene Canvas의 편집 가능한 레이아웃 참조와 공통 슬롯 Prefab을 PlayerInventoryUI에 제공합니다.</summary>
    public sealed class InventoryCanvasView : MonoBehaviour
    {
        [Header("Panels")]
        [SerializeField] private Canvas canvas;
        [SerializeField] private GameObject inventoryPanel;
        [SerializeField] private RectTransform quickbarContainer;
        [SerializeField] private RectTransform closedQuickbarDock;
        [SerializeField] private RectTransform openQuickbarDock;
        [SerializeField] private RectTransform storageGridRoot;
        [SerializeField] private RectTransform armorSlotsRoot;
        [SerializeField] private RectTransform accessorySlotsRoot;
        [SerializeField] private RectTransform equipmentPanel;
        [SerializeField] private RectTransform craftingPanel;
        [SerializeField] private ScrollRect recipeScrollRect;
        [SerializeField] private RectTransform recipeListRoot;
        [SerializeField] private RectTransform materialSearchSlot;
        [SerializeField] private Image materialSearchIcon;
        [SerializeField] private TextMeshProUGUI materialSearchLabel;

        [Header("Prefabs and layout")]
        [SerializeField] private InventorySlotView slotPrefab;
        [SerializeField] private InventoryRecipeRowView recipeRowPrefab;
        [Tooltip("Quickbar Container의 Cell Size와 Spacing에서 퀵슬롯 크기와 간격을 조절합니다.")]
        [SerializeField] private GridLayoutGroup quickbarLayout;
        [SerializeField] private GridLayoutGroup storageLayout;
        [SerializeField] private GridLayoutGroup armorLayout;
        [SerializeField] private GridLayoutGroup accessoryLayout;
        [SerializeField] private Color copperIconColor = new Color32(0xE8, 0x75, 0x32, 0xFF);
        [SerializeField] private Color ironIconColor = new Color32(0xC0, 0xC0, 0xC0, 0xFF);
        [SerializeField] private Color dirtIconColor = new Color(0.42f, 0.22f, 0.12f, 1f);
        [SerializeField] private Color stoneIconColor = new Color(0.28f, 0.3f, 0.34f, 1f);

        [Header("Tooltip and carried item")]
        [SerializeField] private RectTransform tooltipRoot;
        [SerializeField] private TextMeshProUGUI tooltipText;
        [SerializeField] private RectTransform carriedItemRoot;
        [SerializeField] private Image carriedItemIcon;
        [SerializeField] private TextMeshProUGUI carriedItemAmount;

        [Header("Crafting display")]
        [SerializeField] private Image craftingResultIcon;
        [SerializeField] private TextMeshProUGUI craftingResultName;
        [SerializeField] private TextMeshProUGUI craftingMaterialsText;
        [SerializeField] private TextMeshProUGUI craftingDescriptionText;
        [SerializeField] private RectTransform craftButtonRect;
        [SerializeField] private Image craftButtonBackground;
        [SerializeField] private TextMeshProUGUI craftButtonLabel;
        [SerializeField] private Color craftAvailableColor = new Color(0.18f, 0.42f, 0.25f, 1f);
        [SerializeField] private Color craftUnavailableColor = new Color(0.24f, 0.25f, 0.28f, 1f);
        [SerializeField] private Color craftDisabledTextColor = new Color(0.68f, 0.68f, 0.68f, 1f);

        public Canvas Canvas => canvas;
        public GameObject InventoryPanel => inventoryPanel;
        public RectTransform QuickbarContainer => quickbarContainer;
        public RectTransform ClosedQuickbarDock => closedQuickbarDock;
        public RectTransform OpenQuickbarDock => openQuickbarDock;
        public RectTransform StorageGridRoot => storageGridRoot;
        public RectTransform ArmorSlotsRoot => armorSlotsRoot;
        public RectTransform AccessorySlotsRoot => accessorySlotsRoot;
        public RectTransform EquipmentPanel => equipmentPanel;
        public RectTransform CraftingPanel => craftingPanel;
        public ScrollRect RecipeScrollRect => recipeScrollRect;
        public RectTransform RecipeListRoot => recipeListRoot;
        public RectTransform MaterialSearchSlot => materialSearchSlot;
        public Image MaterialSearchIcon => materialSearchIcon;
        public TextMeshProUGUI MaterialSearchLabel => materialSearchLabel;
        public InventorySlotView SlotPrefab => slotPrefab;
        public InventoryRecipeRowView RecipeRowPrefab => recipeRowPrefab;
        public Color CopperIconColor => copperIconColor;
        public Color IronIconColor => ironIconColor;
        public Color DirtIconColor => dirtIconColor;
        public Color StoneIconColor => stoneIconColor;
        public RectTransform TooltipRoot => tooltipRoot;
        public TextMeshProUGUI TooltipText => tooltipText;
        public RectTransform CarriedItemRoot => carriedItemRoot;
        public Image CarriedItemIcon => carriedItemIcon;
        public TextMeshProUGUI CarriedItemAmount => carriedItemAmount;
        public Image CraftingResultIcon => craftingResultIcon;
        public TextMeshProUGUI CraftingResultName => craftingResultName;
        public TextMeshProUGUI CraftingMaterialsText => craftingMaterialsText;
        public TextMeshProUGUI CraftingDescriptionText => craftingDescriptionText;
        public RectTransform CraftButtonRect => craftButtonRect;
        public Image CraftButtonBackground => craftButtonBackground;
        public TextMeshProUGUI CraftButtonLabel => craftButtonLabel;
        public Color CraftAvailableColor => craftAvailableColor;
        public Color CraftUnavailableColor => craftUnavailableColor;
        public Color CraftDisabledTextColor => craftDisabledTextColor;

        /// <summary>Inspector에 필요한 Scene과 Prefab 참조가 모두 연결되었는지 검사합니다.</summary>
        public bool IsConfigured => canvas != null && canvas.GetComponent<CanvasScaler>() != null &&
            inventoryPanel != null && quickbarContainer != null &&
            closedQuickbarDock != null && openQuickbarDock != null && storageGridRoot != null &&
            armorSlotsRoot != null && accessorySlotsRoot != null && equipmentPanel != null &&
            craftingPanel != null && recipeListRoot != null && slotPrefab != null &&
            slotPrefab.IsConfigured && recipeRowPrefab != null && recipeRowPrefab.IsConfigured &&
            quickbarLayout != null && storageLayout != null && armorLayout != null && accessoryLayout != null &&
            tooltipRoot != null && tooltipText != null && carriedItemRoot != null &&
            carriedItemIcon != null && carriedItemAmount != null && craftingResultIcon != null &&
            craftingResultName != null && craftingMaterialsText != null && craftButtonRect != null &&
            craftButtonBackground != null && craftButtonLabel != null;

    }
}
