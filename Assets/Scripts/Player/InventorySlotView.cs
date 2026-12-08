using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Prohect_DOD_Undergird.Player
{
    /// <summary>공통 슬롯 Prefab의 시각 요소를 보유하고 인벤토리 값만 화면에 반영합니다.</summary>
    public sealed class InventorySlotView : MonoBehaviour
    {
        [SerializeField] private RectTransform slotRect;
        [SerializeField] private Image backgroundImage;
        [SerializeField] private Image iconImage;
        [SerializeField] private Sprite iconPlaceholderSprite;
        [SerializeField] private TextMeshProUGUI amountText;
        [SerializeField] private TextMeshProUGUI quickAmountText;
        [SerializeField] private TextMeshProUGUI keyText;
        [SerializeField] private Outline selectionOutline;
        [SerializeField] private Color emptyColor = new Color(0.12f, 0.13f, 0.16f, 1f);
        [SerializeField] private Color occupiedColor = new Color(0.2f, 0.22f, 0.26f, 1f);

        public RectTransform SlotRect => slotRect != null ? slotRect : transform as RectTransform;
        public Image Background => backgroundImage;
        public Image Icon => iconImage;
        public Sprite IconPlaceholderSprite => iconPlaceholderSprite;
        public TextMeshProUGUI Amount => amountText;
        public TextMeshProUGUI QuickAmount => quickAmountText;
        public TextMeshProUGUI KeyLabel => keyText;
        public Outline SelectionOutline => selectionOutline;
        public Color EmptyColor => emptyColor;
        public Color OccupiedColor => occupiedColor;

        /// <summary>Inspector 참조 누락을 생성 시점에 확인할 수 있도록 필수 표시 요소를 검증합니다.</summary>
        public bool IsConfigured => SlotRect != null && backgroundImage != null && iconImage != null &&
            amountText != null && quickAmountText != null && keyText != null && selectionOutline != null;
    }
}
