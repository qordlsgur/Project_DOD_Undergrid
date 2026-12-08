using UnityEngine;

namespace Prohect_DOD_Undergird.World
{
    /// <summary>제작 설비 조건을 구분하는 레시피 유형입니다.</summary>
    public enum CraftingStationType
    {
        Basic,
        Workbench,
        Furnace,
        Anvil
    }

    /// <summary>레시피에 필요한 아이템과 수량을 에셋에 직렬화하는 설정입니다.</summary>
    [System.Serializable]
    public struct CraftingIngredientData
    {
        [SerializeField] private InventoryItemData itemData;
        [SerializeField, Min(1)] private int amount;

        /// <summary>요구하는 아이템의 ScriptableObject 정의입니다.</summary>
        public InventoryItemData ItemData => itemData;
        /// <summary>한 번 제작할 때 소비할 아이템 수량입니다.</summary>
        public int Amount => amount;
        /// <summary>아이템 정의와 소비 수량이 유효하면 true입니다.</summary>
        public bool IsValid => itemData != null && itemData.IsValid && amount > 0;

        /// <summary>필요한 아이템과 수량을 설정합니다.</summary>
        public CraftingIngredientData(InventoryItemData itemData, int amount)
        {
            this.itemData = itemData;
            this.amount = amount;
        }
    }

    /// <summary>제작 결과, 재료 및 제작 설비 조건을 보관하는 레시피 에셋입니다.</summary>
    [CreateAssetMenu(fileName = "CraftingRecipe", menuName = "Game/Inventory/Crafting Recipe")]
    public sealed class CraftingRecipeData : ScriptableObject
    {
        [SerializeField] private InventoryItemData resultItem;
        [SerializeField, Min(1)] private int resultAmount = 1;
        [SerializeField, TextArea] private string description;
        [SerializeField] private CraftingStationType stationType;
        [SerializeField] private CraftingIngredientData[] ingredients = System.Array.Empty<CraftingIngredientData>();

        /// <summary>제작 완료 후 인벤토리에 들어갈 아이템 정의입니다.</summary>
        public InventoryItemData ResultItem => resultItem;
        /// <summary>한 번의 제작으로 지급할 결과 수량입니다.</summary>
        public int ResultAmount => resultAmount;
        /// <summary>선택한 레시피 상세 영역에 표시할 설명입니다.</summary>
        public string Description => description;
        /// <summary>레시피에 요구되는 제작 설비 유형입니다.</summary>
        public CraftingStationType StationType => stationType;
        /// <summary>레시피에 등록된 재료 항목 수입니다.</summary>
        public int IngredientCount => ingredients != null ? ingredients.Length : 0;
        /// <summary>결과와 모든 재료 설정이 유효한 레시피인지 나타냅니다.</summary>
        public bool IsValid => Validate();

        /// <summary>유효한 인덱스의 레시피 재료 설정을 반환합니다.</summary>
        public bool TryGetIngredient(int index, out CraftingIngredientData ingredient)
        {
            if (ingredients == null || index < 0 || index >= ingredients.Length)
            {
                ingredient = default;
                return false;
            }

            ingredient = ingredients[index];
            return true;
        }

        /// <summary>결과 아이템과 모든 재료 및 설비 값이 유효한지 확인합니다.</summary>
        private bool Validate()
        {
            if (resultItem == null || !resultItem.IsValid || resultAmount <= 0 ||
                !System.Enum.IsDefined(typeof(CraftingStationType), stationType) ||
                ingredients == null || ingredients.Length == 0)
            {
                return false;
            }

            for (int i = 0; i < ingredients.Length; i++)
            {
                if (!ingredients[i].IsValid)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
