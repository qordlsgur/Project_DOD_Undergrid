using System;
using Prohect_DOD_Undergird.DOD.World;
using UnityEngine;

namespace Prohect_DOD_Undergird.World
{
    /// <summary>
    /// Unity의 아이템 설정 에셋을 DOD 슬롯 데이터로 초기화하고 플레이어에 연결합니다.
    /// 실제 슬롯 수량은 내부 SlotInventory 한 곳에서만 관리합니다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerInventory : MonoBehaviour
    {
        public const int QuickSlotCount = 10;
        public const int StorageSlotCount = 40;
        public const int EquipmentSlotCount = 6;

        [Serializable]
        private struct StartingInventoryItem
        {
            [SerializeField] private InventoryItemData itemData;
            [SerializeField, Min(1)] private int amount;

            public InventoryItemData ItemData => itemData;
            public int Amount => amount;
        }

        [Header("인벤토리 설정")]
        [SerializeField, Min(1)] private int slotCapacity = QuickSlotCount + StorageSlotCount;
        [SerializeField] private InventoryItemData[] itemDefinitions = Array.Empty<InventoryItemData>();
        [SerializeField] private InventoryResourceBinding[] resourceBindings = Array.Empty<InventoryResourceBinding>();
        [SerializeField] private StartingInventoryItem[] startingItems = Array.Empty<StartingInventoryItem>();

        private SlotInventory inventory;
        private WorldResourceInventory resourceInventory;

        public SlotInventory Inventory => inventory;
        public WorldResourceInventory ResourceInventory => resourceInventory;
        /// <summary>아이템 획득과 제작 결과를 저장하는 가방 슬롯 수입니다.</summary>
        public int InventorySlotCount => slotCapacity;
        /// <summary>장비 전용 칸이 시작되는 배열 인덱스입니다.</summary>
        public int EquipmentSlotStartIndex => slotCapacity;
        /// <summary>현재 가방 용량에서 장비 칸이 배치되는 실제 인덱스를 계산합니다.</summary>
        public bool TryGetEquipmentSlotIndex(InventoryEquipmentSlot equipmentSlot, int accessoryIndex, out int slotIndex)
        {
            slotIndex = -1;
            switch (equipmentSlot)
            {
                case InventoryEquipmentSlot.Helmet:
                    slotIndex = EquipmentSlotStartIndex;
                    return true;
                case InventoryEquipmentSlot.Chest:
                    slotIndex = EquipmentSlotStartIndex + 1;
                    return true;
                case InventoryEquipmentSlot.Legs:
                    slotIndex = EquipmentSlotStartIndex + 2;
                    return true;
                case InventoryEquipmentSlot.Accessory:
                    if (accessoryIndex < 0 || accessoryIndex >= 3)
                    {
                        return false;
                    }

                    slotIndex = EquipmentSlotStartIndex + 3 + accessoryIndex;
                    return true;
                default:
                    return false;
            }
        }
        public bool IsInitialized => inventory != null;
        /// <summary>필요한 컴포넌트 참조를 가져오고 초기 상태를 준비합니다.</summary>

        private void Awake()
        {
            Initialize();
        }

        /// <summary>
        /// Inspector의 고정 에셋 정의를 검증한 뒤 슬롯 데이터와 자원 조회 계층을 만듭니다.
        /// 이미 초기화되었다면 재호출로 런타임 슬롯 상태를 초기화하지 않습니다.
        /// </summary>
        public bool Initialize()
        {
            if (IsInitialized)
            {
                return true;
            }

            if (slotCapacity <= 0 || itemDefinitions == null || resourceBindings == null || startingItems == null)
            {
                return false;
            }

            var definitions = new InventoryItemDefinition[itemDefinitions.Length];
            for (int i = 0; i < itemDefinitions.Length; i++)
            {
                InventoryItemData item = itemDefinitions[i];
                if (item == null || !item.IsValid)
                {
                    return false;
                }

                definitions[i] = new InventoryItemDefinition(item.Id, item.MaxStack, item.EquipmentSlot);
            }

            var mappings = new WorldResourceItemDefinition[resourceBindings.Length];
            for (int i = 0; i < resourceBindings.Length; i++)
            {
                InventoryResourceBinding binding = resourceBindings[i];
                if (binding.ResourceType == WorldResourceType.None ||
                    !Enum.IsDefined(typeof(WorldResourceType), binding.ResourceType) ||
                    binding.ItemData == null || !ContainsItem(binding.ItemData))
                {
                    return false;
                }

                for (int j = 0; j < i; j++)
                {
                    if (resourceBindings[j].ResourceType == binding.ResourceType)
                    {
                        return false;
                    }
                }

                mappings[i] = new WorldResourceItemDefinition(binding.ResourceType, binding.ItemData.Id);
            }

            try
            {
                var slotRequirements = new InventoryEquipmentSlot[slotCapacity + EquipmentSlotCount];
                slotRequirements[slotCapacity] = InventoryEquipmentSlot.Helmet;
                slotRequirements[slotCapacity + 1] = InventoryEquipmentSlot.Chest;
                slotRequirements[slotCapacity + 2] = InventoryEquipmentSlot.Legs;
                slotRequirements[slotCapacity + 3] = InventoryEquipmentSlot.Accessory;
                slotRequirements[slotCapacity + 4] = InventoryEquipmentSlot.Accessory;
                slotRequirements[slotCapacity + 5] = InventoryEquipmentSlot.Accessory;
                var initializedInventory = new SlotInventory(
                    slotCapacity + EquipmentSlotCount,
                    definitions,
                    slotCapacity,
                    slotRequirements);
                for (int i = 0; i < startingItems.Length; i++)
                {
                    StartingInventoryItem startingItem = startingItems[i];
                    if (startingItem.ItemData == null || !ContainsItem(startingItem.ItemData) ||
                        startingItem.Amount <= 0 ||
                        !initializedInventory.TryAdd(startingItem.ItemData.Id, startingItem.Amount))
                    {
                        return false;
                    }
                }

                // 시작 지급이 전부 성공한 뒤 공개 참조를 설정해 부분 초기화 상태가 노출되지 않게 합니다.
                inventory = initializedInventory;
                resourceInventory = new WorldResourceInventory(initializedInventory, mappings);
                return true;
            }
            catch (ArgumentException)
            {
                return false;
            }
        }
        /// <summary>유효한 인덱스의 슬롯 내용을 읽기 전용으로 반환합니다.</summary>

        public bool TryGetSlot(int index, out InventorySlot slot)
        {
            slot = default;
            return inventory != null && inventory.TryGetSlot(index, out slot);
        }
        /// <summary>용량을 확인한 뒤 아이템을 기존 스택과 빈 슬롯에 추가합니다.</summary>

        public bool TryAdd(ItemId itemId, int amount)
        {
            return inventory != null && inventory.TryAdd(itemId, amount);
        }
        /// <summary>요청 수량의 보유 여부를 확인하고 슬롯에서 제거합니다.</summary>

        public bool TryRemove(ItemId itemId, int amount)
        {
            return inventory != null && inventory.TryRemove(itemId, amount);
        }

        /// <summary>설치 중 선택한 가방 슬롯 하나의 아이템을 변경 없이 예약합니다.</summary>
        public bool TryReserveRemoveFromSlot(int slotIndex, ItemId itemId, int amount)
        {
            return inventory != null && inventory.TryReserveRemoveFromSlot(slotIndex, itemId, amount);
        }

        /// <summary>월드 배치가 성공한 뒤 예약했던 슬롯에서만 아이템을 차감합니다.</summary>
        public bool CommitReservedRemoveFromSlot(int slotIndex, ItemId itemId, int amount)
        {
            return inventory != null && inventory.CommitReservedRemoveFromSlot(slotIndex, itemId, amount);
        }

        /// <summary>월드 배치가 실패하면 선택 슬롯의 수량을 유지하고 예약을 해제합니다.</summary>
        public bool CancelReservedRemoveFromSlot(int slotIndex, ItemId itemId, int amount)
        {
            return inventory != null && inventory.CancelReservedRemoveFromSlot(slotIndex, itemId, amount);
        }

        /// <summary>현재 재료 수량과 결과물 공간으로 레시피를 처리할 수 있는지 확인합니다.</summary>
        public bool CanCraft(ItemId[] ingredientIds, int[] ingredientAmounts, ItemId resultId, int resultAmount)
        {
            return inventory != null &&
                   inventory.CanCraft(ingredientIds, ingredientAmounts, resultId, resultAmount);
        }

        /// <summary>SlotInventory에 제작을 위임해 재료 소비와 결과물 지급을 원자적으로 수행합니다.</summary>
        public bool TryCraft(ItemId[] ingredientIds, int[] ingredientAmounts, ItemId resultId, int resultAmount)
        {
            return inventory != null &&
                   inventory.TryCraft(ingredientIds, ingredientAmounts, resultId, resultAmount);
        }

        /// <summary>UI가 전달한 슬롯 인덱스로 실제 슬롯 이동을 요청합니다.</summary>
        public bool TryMoveSlots(int sourceIndex, int targetIndex)
        {
            return inventory != null && inventory.TryMove(sourceIndex, targetIndex);
        }
        /// <summary>아이템 ID의 전체 인벤토리 수량을 반환합니다.</summary>

        public int GetItemCount(ItemId itemId)
        {
            return inventory != null ? inventory.GetTotalCount(itemId) : 0;
        }

        /// <summary>슬롯 UI가 같은 콘텐츠 정의의 이름과 아이콘을 표시하도록 아이템 ID를 조회합니다.</summary>
        public bool TryGetItemData(ItemId itemId, out InventoryItemData itemData)
        {
            for (int i = 0; i < itemDefinitions.Length; i++)
            {
                InventoryItemData candidate = itemDefinitions[i];
                if (candidate != null && candidate.Id == itemId)
                {
                    itemData = candidate;
                    return true;
                }
            }

            itemData = null;
            return false;
        }
        /// <summary>아이템 정의가 PlayerInventory에 등록되어 있는지 확인합니다.</summary>

        private bool ContainsItem(InventoryItemData itemData)
        {
            for (int i = 0; i < itemDefinitions.Length; i++)
            {
                if (itemDefinitions[i] == itemData)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
