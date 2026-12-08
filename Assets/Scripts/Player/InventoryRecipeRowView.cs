using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Prohect_DOD_Undergird.Player
{
    /// <summary>제작 목록 Prefab의 표시 요소를 제공하며 레시피 데이터는 보유하지 않습니다.</summary>
    public sealed class InventoryRecipeRowView : MonoBehaviour
    {
        [SerializeField] private RectTransform rowRect;
        [SerializeField] private Image backgroundImage;
        [SerializeField] private Image recipeIcon;
        [SerializeField] private TextMeshProUGUI titleText;
        [SerializeField] private Color selectedColor = new Color(0.28f, 0.34f, 0.4f, 1f);
        [SerializeField] private Color normalColor = new Color(0.15f, 0.17f, 0.2f, 1f);

        public RectTransform RowRect => rowRect != null ? rowRect : transform as RectTransform;
        public Image Background => backgroundImage;
        public Image RecipeIcon => recipeIcon;
        public TextMeshProUGUI Title => titleText;
        public Color SelectedColor => selectedColor;
        public Color NormalColor => normalColor;

        /// <summary>행 Prefab에 필요한 UI 참조가 연결되었는지 확인합니다.</summary>
        public bool IsConfigured => RowRect != null && backgroundImage != null && titleText != null;
    }
}
