using System;
using Prohect_DOD_Undergird.DOD.World;
using UnityEngine;
using UnityEngine.Serialization;

namespace Prohect_DOD_Undergird.World
{
    /// <summary>인벤토리 아이템의 공통 분류입니다.</summary>
    public enum ItemCategory : byte
    {
        Material = 0,
        Consumable = 1,
        Weapon = 2,
        Armor = 3,
        Accessory = 4
    }

    /// <summary>
    /// 아이템 분류와 고정 콘텐츠 값을 보관하고 공통 중첩 규칙을 적용합니다.
    /// 슬롯의 현재 수량은 이 에셋에 저장하지 않습니다.
    /// </summary>
    [CreateAssetMenu(fileName = "InventoryItemData", menuName = "Game/Inventory/Item Data")]
    public sealed class InventoryItemData : ScriptableObject
    {
        private const int DefaultMaterialMaxStack = 999;
        private const int DefaultConsumableMaxStack = 99;

        [SerializeField, Min(1)] private int itemId = 1001;
        [SerializeField] private string displayName;
        [SerializeField] private Sprite icon;
        [SerializeField, Tooltip("분류가 재료·소비품이면 기본 중첩 수량을 결정하고, 장비는 한 칸당 하나로 고정합니다.")]
        private ItemCategory category = ItemCategory.Material;
        [FormerlySerializedAs("maxStack")]
        [SerializeField, Min(0), Tooltip("0이면 분류 기본값을 사용합니다. 장비 분류는 항상 1개입니다.")]
        private int maxStackOverride;
        [SerializeField] private InventoryEquipmentSlot equipmentSlot;
        [SerializeField, Tooltip("설치 가능한 기본 벽 종류입니다. None이면 월드에 설치할 수 없습니다.")]
        private WallType placeableWallType;

        public ItemId Id => new ItemId(itemId);
        public string DisplayName => displayName;
        public Sprite Icon => icon;
        public ItemCategory Category => category;
        public int MaxStack => ResolveMaxStack(category, maxStackOverride);
        public InventoryEquipmentSlot EquipmentSlot => equipmentSlot;
        public WallType PlaceableWallType => placeableWallType;
        public bool IsValid => itemId > 0 && maxStackOverride >= 0 &&
                               Enum.IsDefined(typeof(ItemCategory), category) &&
                               Enum.IsDefined(typeof(InventoryEquipmentSlot), equipmentSlot) &&
                               IsEquipmentSlotCompatible(category, equipmentSlot) &&
                               (placeableWallType == WallType.None ||
                                (category == ItemCategory.Material && IsPlaceableWallType(placeableWallType)));

        /// <summary>분류 기본값과 유효한 개별 재정의값으로 슬롯 최대 수량을 결정합니다.</summary>
        public static int ResolveMaxStack(ItemCategory category, int stackLimitOverride)
        {
            switch (category)
            {
                case ItemCategory.Material:
                    return stackLimitOverride > 0 ? stackLimitOverride : DefaultMaterialMaxStack;
                case ItemCategory.Consumable:
                    return stackLimitOverride > 0 ? stackLimitOverride : DefaultConsumableMaxStack;
                case ItemCategory.Weapon:
                case ItemCategory.Armor:
                case ItemCategory.Accessory:
                    return 1;
                default:
                    return 0;
            }
        }

        /// <summary>월드 설치 데이터가 보상 없는 기본 흙·돌 벽만 가리키는지 확인합니다.</summary>
        private static bool IsPlaceableWallType(WallType wallType)
        {
            return wallType == WallType.Soil || wallType == WallType.Stone;
        }

        /// <summary>아이템 분류와 기존 장착 부위 정보가 서로 일치하는지 확인합니다.</summary>
        public static bool IsEquipmentSlotCompatible(ItemCategory category, InventoryEquipmentSlot equipmentSlot)
        {
            switch (category)
            {
                case ItemCategory.Material:
                case ItemCategory.Consumable:
                case ItemCategory.Weapon:
                    return equipmentSlot == InventoryEquipmentSlot.None;
                case ItemCategory.Armor:
                    return equipmentSlot == InventoryEquipmentSlot.Helmet ||
                           equipmentSlot == InventoryEquipmentSlot.Chest ||
                           equipmentSlot == InventoryEquipmentSlot.Legs;
                case ItemCategory.Accessory:
                    return equipmentSlot == InventoryEquipmentSlot.Accessory;
                default:
                    return false;
            }
        }
    }
}
