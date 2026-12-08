using System;

namespace Prohect_DOD_Undergird.DOD.World
{
    /// <summary>
    /// 고정 크기 슬롯 배열을 소유하고 아이템 중첩 및 수량 변경을 처리합니다.
    /// 슬롯 상태의 유일한 런타임 원본이며 외부에는 읽기 전용 값만 전달합니다.
    /// </summary>
    public sealed class SlotInventory
    {
        private readonly InventorySlot[] slots;
        private readonly InventoryItemDefinition[] definitions;
        private readonly InventoryEquipmentSlot[] slotRequirements;
        private readonly int addableSlotCount;
        // 채굴 보상 공간을 예약한 동안 다른 슬롯 변경을 막습니다.
        private bool hasReservedAdd;
        private ItemId reservedItemId;
        private int reservedAmount;
        private bool hasReservedRemove;
        private int reservedRemoveSlotIndex;
        private ItemId reservedRemoveItemId;
        private int reservedRemoveAmount;

        private bool HasActiveReservation => hasReservedAdd || hasReservedRemove;

        /// <summary>생성 시 고정된 전체 슬롯 수입니다.</summary>
        public int Capacity => slots.Length;

        /// <summary>슬롯 값이 실제로 바뀐 뒤 변경된 인덱스와 새 값을 전달합니다.</summary>
        public event Action<int, InventorySlot> SlotChanged;
        /// <summary>검증된 슬롯 용량과 아이템 정의로 빈 인벤토리를 초기화합니다.</summary>

        public SlotInventory(
            int capacity,
            InventoryItemDefinition[] itemDefinitions,
            int addableSlotCount = -1,
            InventoryEquipmentSlot[] equipmentSlotRequirements = null)
        {
            if (capacity <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(capacity), "슬롯 수는 1 이상이어야 합니다.");
            }

            if (itemDefinitions == null)
            {
                throw new ArgumentNullException(nameof(itemDefinitions));
            }

            ValidateDefinitions(itemDefinitions);
            this.addableSlotCount = addableSlotCount < 0 ? capacity : addableSlotCount;
            if (this.addableSlotCount <= 0 || this.addableSlotCount > capacity)
            {
                throw new ArgumentOutOfRangeException(nameof(addableSlotCount));
            }

            if (equipmentSlotRequirements != null && equipmentSlotRequirements.Length != capacity)
            {
                throw new ArgumentException("장비 슬롯 규칙은 전체 슬롯과 같은 길이여야 합니다.", nameof(equipmentSlotRequirements));
            }

            slots = new InventorySlot[capacity];
            definitions = (InventoryItemDefinition[])itemDefinitions.Clone();
            slotRequirements = equipmentSlotRequirements != null
                ? (InventoryEquipmentSlot[])equipmentSlotRequirements.Clone()
                : new InventoryEquipmentSlot[capacity];
        }

        /// <summary>유효한 인덱스의 슬롯 내용을 읽기 전용으로 반환합니다.</summary>
        public bool TryGetSlot(int index, out InventorySlot slot)
        {
            slot = default;
            if (index < 0 || index >= slots.Length)
            {
                return false;
            }

            slot = slots[index];
            return true;
        }

        /// <summary>지정한 아이템의 모든 슬롯 수량을 합산해 반환합니다.</summary>
        public int GetTotalCount(ItemId itemId)
        {
            if (!TryGetDefinition(itemId, out _))
            {
                return 0;
            }

            long total = 0;
            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i].ItemId == itemId)
                {
                    total += slots[i].Amount;
                }
            }

            return total > int.MaxValue ? int.MaxValue : (int)total;
        }

        /// <summary>기존 스택과 빈 슬롯을 합쳐 요청 수량 전체를 담을 수 있는지 변경 없이 확인합니다.</summary>
        public bool CanAdd(ItemId itemId, int amount)
        {
            if (HasActiveReservation || amount <= 0 || !TryGetDefinition(itemId, out InventoryItemDefinition definition))
            {
                return false;
            }

            long available = 0;
            for (int i = 0; i < addableSlotCount; i++)
            {
                InventorySlot slot = slots[i];
                if (slot.IsEmpty)
                {
                    available += definition.MaxStack;
                }
                else if (slot.ItemId == itemId)
                {
                    available += definition.MaxStack - slot.Amount;
                }

                if (available >= amount)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>용량을 확인한 뒤 아이템을 기존 스택과 빈 슬롯에 추가합니다.</summary>
        public bool TryAdd(ItemId itemId, int amount)
        {
            if (HasActiveReservation || !CanAdd(itemId, amount) ||
                !TryGetDefinition(itemId, out InventoryItemDefinition definition))
            {
                return false;
            }

            AddUnchecked(itemId, amount, definition.MaxStack);
            return true;
        }

        /// <summary>
        /// 외부 월드 변경을 처리하는 동안 다른 슬롯 변경이 예약 공간을 차지하지 못하게 합니다.
        /// 예약은 슬롯 수량을 바꾸지 않으며 Commit 또는 Cancel에서 반드시 종료해야 합니다.
        /// </summary>
        public bool TryReserveAdd(ItemId itemId, int amount)
        {
            if (HasActiveReservation || !CanAdd(itemId, amount))
            {
                return false;
            }

            hasReservedAdd = true;
            reservedItemId = itemId;
            reservedAmount = amount;
            return true;
        }

        /// <summary>예약된 수량을 슬롯에 확정하고 예약 상태를 해제합니다.</summary>
        public bool CommitReservedAdd(ItemId itemId, int amount)
        {
            if (!hasReservedAdd || reservedItemId != itemId || reservedAmount != amount ||
                !TryGetDefinition(itemId, out InventoryItemDefinition definition))
            {
                return false;
            }

            try
            {
                AddUnchecked(itemId, amount, definition.MaxStack);
                return true;
            }
            finally
            {
                ClearReservation();
            }
        }

        /// <summary>월드 변경이 실패했을 때 예약 공간을 되돌려 다른 인벤토리 작업을 허용합니다.</summary>
        public bool CancelReservedAdd(ItemId itemId, int amount)
        {
            if (!hasReservedAdd || reservedItemId != itemId || reservedAmount != amount)
            {
                return false;
            }

            ClearReservation();
            return true;
        }

        /// <summary>지정한 가방 슬롯의 수량을 고정해 월드 배치 완료 전 다른 변경을 막습니다.</summary>
        public bool TryReserveRemoveFromSlot(int slotIndex, ItemId itemId, int amount)
        {
            if (HasActiveReservation || slotIndex < 0 || slotIndex >= addableSlotCount || amount <= 0 ||
                !TryGetDefinition(itemId, out _) || slots[slotIndex].ItemId != itemId ||
                slots[slotIndex].Amount < amount)
            {
                return false;
            }

            hasReservedRemove = true;
            reservedRemoveSlotIndex = slotIndex;
            reservedRemoveItemId = itemId;
            reservedRemoveAmount = amount;
            return true;
        }

        /// <summary>예약된 선택 슬롯에서만 수량을 차감하고 변경 이벤트를 보냅니다.</summary>
        public bool CommitReservedRemoveFromSlot(int slotIndex, ItemId itemId, int amount)
        {
            if (!hasReservedRemove || reservedRemoveSlotIndex != slotIndex ||
                reservedRemoveItemId != itemId || reservedRemoveAmount != amount ||
                slotIndex < 0 || slotIndex >= addableSlotCount || slots[slotIndex].ItemId != itemId ||
                slots[slotIndex].Amount < amount)
            {
                return false;
            }

            InventorySlot current = slots[slotIndex];
            InventorySlot updated = current.Amount == amount
                ? default
                : new InventorySlot(itemId, current.Amount - amount);
            slots[slotIndex] = updated;
            try
            {
                SlotChanged?.Invoke(slotIndex, updated);
                return true;
            }
            finally
            {
                ClearRemoveReservation();
            }
        }

        /// <summary>월드 배치가 거부되면 슬롯 값을 건드리지 않고 제거 예약만 해제합니다.</summary>
        public bool CancelReservedRemoveFromSlot(int slotIndex, ItemId itemId, int amount)
        {
            if (!hasReservedRemove || reservedRemoveSlotIndex != slotIndex ||
                reservedRemoveItemId != itemId || reservedRemoveAmount != amount)
            {
                return false;
            }

            ClearRemoveReservation();
            return true;
        }
        /// <summary>기존 스택을 먼저 채운 뒤 남은 수량을 빈 슬롯에 분배합니다.</summary>

        private void AddUnchecked(ItemId itemId, int amount, int maxStack)
        {
            int remaining = amount;
            for (int i = 0; i < addableSlotCount && remaining > 0; i++)
            {
                InventorySlot slot = slots[i];
                if (slot.ItemId != itemId)
                {
                    continue;
                }

                int added = Math.Min(remaining, maxStack - slot.Amount);
                if (added > 0)
                {
                    SetSlot(i, new InventorySlot(itemId, slot.Amount + added));
                    remaining -= added;
                }
            }

            for (int i = 0; i < addableSlotCount && remaining > 0; i++)
            {
                if (!slots[i].IsEmpty)
                {
                    continue;
                }

                int added = Math.Min(remaining, maxStack);
                SetSlot(i, new InventorySlot(itemId, added));
                remaining -= added;
            }

        }
        /// <summary>비우기 런타임 상태를 정리합니다.</summary>

        private void ClearReservation()
        {
            hasReservedAdd = false;
            reservedItemId = default;
            reservedAmount = 0;
        }

        /// <summary>슬롯 제거 예약의 검증 정보를 정리합니다.</summary>
        private void ClearRemoveReservation()
        {
            hasReservedRemove = false;
            reservedRemoveSlotIndex = 0;
            reservedRemoveItemId = default;
            reservedRemoveAmount = 0;
        }

        /// <summary>요청 수량의 보유 여부를 확인하고 슬롯에서 제거합니다.</summary>
        public bool TryRemove(ItemId itemId, int amount)
        {
            if (HasActiveReservation || amount <= 0 || !TryGetDefinition(itemId, out _))
            {
                return false;
            }

            long availableAmount = 0;
            for (int i = 0; i < addableSlotCount; i++)
            {
                if (slots[i].ItemId == itemId)
                {
                    availableAmount += slots[i].Amount;
                }
            }

            if (availableAmount < amount)
            {
                return false;
            }

            int remaining = amount;
            for (int i = 0; i < addableSlotCount && remaining > 0; i++)
            {
                InventorySlot slot = slots[i];
                if (slot.ItemId != itemId)
                {
                    continue;
                }

                int removed = Math.Min(remaining, slot.Amount);
                int newAmount = slot.Amount - removed;
                SetSlot(i, newAmount == 0 ? default : new InventorySlot(itemId, newAmount));
                remaining -= removed;
            }

            return remaining == 0;
        }

        /// <summary>재료 소비와 결과물 수용을 모두 할 수 있는지 슬롯을 변경하지 않고 확인합니다.</summary>
        public bool CanCraft(ItemId[] ingredientIds, int[] ingredientAmounts, ItemId resultId, int resultAmount)
        {
            return TryBuildCraftResult(ingredientIds, ingredientAmounts, resultId, resultAmount, out _);
        }

        /// <summary>재료를 소비하고 결과물을 지급할 수 있을 때만 모든 슬롯을 한 번에 반영합니다.</summary>
        public bool TryCraft(ItemId[] ingredientIds, int[] ingredientAmounts, ItemId resultId, int resultAmount)
        {
            if (!TryBuildCraftResult(ingredientIds, ingredientAmounts, resultId, resultAmount, out InventorySlot[] updatedSlots))
            {
                return false;
            }

            InventorySlot[] previousSlots = (InventorySlot[])slots.Clone();
            // 이벤트 구독자가 중간 상태를 읽지 않도록 모든 슬롯 값을 먼저 확정합니다.
            for (int i = 0; i < slots.Length; i++)
            {
                slots[i] = updatedSlots[i];
            }

            for (int i = 0; i < slots.Length; i++)
            {
                if (previousSlots[i].ItemId == slots[i].ItemId &&
                    previousSlots[i].Amount == slots[i].Amount)
                {
                    continue;
                }

                SlotChanged?.Invoke(i, slots[i]);
            }

            return true;
        }

        /// <summary>임시 슬롯 복사본으로 재료 소비와 결과물 추가가 모두 가능한지 계산합니다.</summary>
        private bool TryBuildCraftResult(
            ItemId[] ingredientIds,
            int[] ingredientAmounts,
            ItemId resultId,
            int resultAmount,
            out InventorySlot[] updatedSlots)
        {
            updatedSlots = null;
            if (HasActiveReservation || ingredientIds == null || ingredientAmounts == null ||
                ingredientIds.Length == 0 || ingredientIds.Length != ingredientAmounts.Length ||
                resultAmount <= 0 || !TryGetDefinition(resultId, out InventoryItemDefinition resultDefinition))
            {
                return false;
            }

            // 실패한 제작은 원본 슬롯을 건드리지 않도록 복사본에서 재료 소비 계획을 계산합니다.
            InventorySlot[] candidateSlots = (InventorySlot[])slots.Clone();
            for (int i = 0; i < ingredientIds.Length; i++)
            {
                ItemId ingredientId = ingredientIds[i];
                int ingredientAmount = ingredientAmounts[i];
                // 같은 재료가 레시피에 여러 번 있어도 앞선 소비분이 복사본에 반영되어 누적 검증됩니다.
                if (!TryGetDefinition(ingredientId, out _) || ingredientAmount <= 0 ||
                    !RemoveFromSlots(candidateSlots, ingredientId, ingredientAmount, addableSlotCount))
                {
                    return false;
                }
            }

            // 재료를 뺀 뒤의 실제 슬롯 배치에 결과물이 들어갈 수 있어야 제작을 확정합니다.
            if (!CanAddToSlots(candidateSlots, resultId, resultAmount, resultDefinition.MaxStack, addableSlotCount))
            {
                return false;
            }

            AddToSlots(candidateSlots, resultId, resultAmount, resultDefinition.MaxStack, addableSlotCount);
            updatedSlots = candidateSlots;
            return true;
        }

        /// <summary>임시 슬롯 배열에서 요청 수량을 여러 스택에 걸쳐 제거합니다.</summary>
        private static bool RemoveFromSlots(InventorySlot[] source, ItemId itemId, int amount, int accessibleCount)
        {
            long total = 0;
            for (int i = 0; i < accessibleCount; i++)
            {
                if (source[i].ItemId == itemId)
                {
                    total += source[i].Amount;
                }
            }

            if (total < amount)
            {
                return false;
            }

            int remaining = amount;
            for (int i = 0; i < accessibleCount && remaining > 0; i++)
            {
                InventorySlot slot = source[i];
                if (slot.ItemId != itemId)
                {
                    continue;
                }

                int removed = Math.Min(remaining, slot.Amount);
                int newAmount = slot.Amount - removed;
                source[i] = newAmount == 0 ? default : new InventorySlot(itemId, newAmount);
                remaining -= removed;
            }

            return remaining == 0;
        }

        /// <summary>임시 슬롯 배열의 기존 스택과 빈 칸으로 결과물 전체를 담을 수 있는지 확인합니다.</summary>
        private static bool CanAddToSlots(
            InventorySlot[] target,
            ItemId itemId,
            int amount,
            int maxStack,
            int addableCount)
        {
            long available = 0;
            for (int i = 0; i < addableCount; i++)
            {
                InventorySlot slot = target[i];
                if (slot.IsEmpty)
                {
                    available += maxStack;
                }
                else if (slot.ItemId == itemId)
                {
                    available += maxStack - slot.Amount;
                }

                if (available >= amount)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>검증이 끝난 임시 슬롯 배열에 결과물을 기존 스택부터 채웁니다.</summary>
        private static void AddToSlots(
            InventorySlot[] target,
            ItemId itemId,
            int amount,
            int maxStack,
            int addableCount)
        {
            int remaining = amount;
            for (int i = 0; i < addableCount && remaining > 0; i++)
            {
                InventorySlot slot = target[i];
                if (slot.ItemId != itemId)
                {
                    continue;
                }

                int added = Math.Min(remaining, maxStack - slot.Amount);
                if (added > 0)
                {
                    target[i] = new InventorySlot(itemId, slot.Amount + added);
                    remaining -= added;
                }
            }

            for (int i = 0; i < addableCount && remaining > 0; i++)
            {
                if (!target[i].IsEmpty)
                {
                    continue;
                }

                int added = Math.Min(remaining, maxStack);
                target[i] = new InventorySlot(itemId, added);
                remaining -= added;
            }
        }

        /// <summary>
        /// 두 슬롯의 아이템을 이동·교환·중첩합니다. 이동 가능한 수량만 양쪽 슬롯에 반영하고,
        /// 예약 보상 처리 중에는 슬롯 상태가 달라지지 않도록 작업을 거부합니다.
        /// </summary>
        public bool TryMove(int sourceIndex, int targetIndex)
        {
            if (HasActiveReservation || sourceIndex < 0 || sourceIndex >= slots.Length ||
                targetIndex < 0 || targetIndex >= slots.Length || sourceIndex == targetIndex)
            {
                return false;
            }

            InventorySlot source = slots[sourceIndex];
            InventorySlot target = slots[targetIndex];
            if (source.IsEmpty)
            {
                return false;
            }

            if (!CanPlaceInSlot(sourceIndex, source) || !CanPlaceInSlot(targetIndex, source))
            {
                return false;
            }

            if (target.IsEmpty || source.ItemId != target.ItemId)
            {
                if (!target.IsEmpty && !CanPlaceInSlot(sourceIndex, target))
                {
                    return false;
                }

                (slots[sourceIndex], slots[targetIndex]) = (target, source);
                NotifySlotsChanged(sourceIndex, targetIndex);
                return true;
            }

            if (!TryGetDefinition(source.ItemId, out InventoryItemDefinition definition))
            {
                return false;
            }

            if (slotRequirements[targetIndex] != InventoryEquipmentSlot.None)
            {
                return false;
            }

            int available = definition.MaxStack - target.Amount;
            int movedAmount = Math.Min(source.Amount, available);
            if (movedAmount <= 0)
            {
                return false;
            }

            slots[sourceIndex] = source.Amount == movedAmount
                ? default
                : new InventorySlot(source.ItemId, source.Amount - movedAmount);
            slots[targetIndex] = new InventorySlot(target.ItemId, target.Amount + movedAmount);
            NotifySlotsChanged(sourceIndex, targetIndex);
            return true;
        }

        /// <summary>가방에는 모든 아이템을, 장비 칸에는 지정 부위의 단일 아이템만 허용합니다.</summary>
        private bool CanPlaceInSlot(int index, InventorySlot slot)
        {
            if (index < addableSlotCount || slot.IsEmpty)
            {
                return true;
            }

            InventoryEquipmentSlot requiredSlot = slotRequirements[index];
            return requiredSlot != InventoryEquipmentSlot.None &&
                   slot.Amount == 1 &&
                   TryGetDefinition(slot.ItemId, out InventoryItemDefinition definition) &&
                   definition.EquipmentSlot == requiredSlot;
        }
        /// <summary>아이템 ID에 대응하는 등록 정의를 조회합니다.</summary>

        private bool TryGetDefinition(ItemId itemId, out InventoryItemDefinition definition)
        {
            for (int i = 0; i < definitions.Length; i++)
            {
                if (definitions[i].Id == itemId)
                {
                    definition = definitions[i];
                    return true;
                }
            }

            definition = default;
            return false;
        }
        /// <summary> 설정의 유효성을 확인합니다.</summary>

        private static void ValidateDefinitions(InventoryItemDefinition[] itemDefinitions)
        {
            for (int i = 0; i < itemDefinitions.Length; i++)
            {
                if (!itemDefinitions[i].IsValid)
                {
                    throw new ArgumentException("아이템 ID와 최대 중첩 수량은 유효한 양수여야 합니다.", nameof(itemDefinitions));
                }

                if (!Enum.IsDefined(typeof(InventoryEquipmentSlot), itemDefinitions[i].EquipmentSlot))
                {
                    throw new ArgumentException("장비 슬롯 분류 값이 유효하지 않습니다.", nameof(itemDefinitions));
                }

                for (int j = 0; j < i; j++)
                {
                    if (itemDefinitions[i].Id == itemDefinitions[j].Id)
                    {
                        throw new ArgumentException("아이템 ID는 중복될 수 없습니다.", nameof(itemDefinitions));
                    }
                }
            }
        }
        /// <summary>슬롯 값을 저장한 뒤 해당 인덱스의 변경 이벤트를 전달합니다.</summary>

        private void SetSlot(int index, InventorySlot value)
        {
            slots[index] = value;
            SlotChanged?.Invoke(index, value);
        }

        /// <summary>두 슬롯 값을 모두 기록한 다음 최종 상태를 각 구독자에게 전달합니다.</summary>
        private void NotifySlotsChanged(int firstIndex, int secondIndex)
        {
            SlotChanged?.Invoke(firstIndex, slots[firstIndex]);
            SlotChanged?.Invoke(secondIndex, slots[secondIndex]);
        }
    }
}
