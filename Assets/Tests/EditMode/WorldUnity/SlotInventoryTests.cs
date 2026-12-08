using NUnit.Framework;
using Prohect_DOD_Undergird.DOD.World;
using Prohect_DOD_Undergird.World;

namespace Prohect_DOD_Undergird.World.Tests
{
    /// <summary>
    /// 고정 슬롯 배열의 중첩, 용량, 제거 및 자원 수량 조회를 검증합니다.
    /// </summary>
    public sealed class SlotInventoryTests
    {
        private static readonly ItemId Copper = new ItemId(1001);
        private static readonly ItemId Iron = new ItemId(1002);
        private static readonly ItemId Dirt = new ItemId(1003);
        private static readonly ItemId Stone = new ItemId(1004);
        private static readonly ItemId StoneWeapon = new ItemId(1005);
        private static readonly ItemId Helmet = new ItemId(1006);
        private static readonly ItemId ChestArmor = new ItemId(1007);
        private static readonly ItemId AccessoryItem = new ItemId(1008);

        /// <summary>재료와 소비 아이템은 분류 기본값을 사용하되 개별 재정의값은 적용합니다.</summary>
        [Test]
        public void ResolveMaxStack_UsesCategoryDefaultsAndConsumableOverride()
        {
            Assert.AreEqual(999, InventoryItemData.ResolveMaxStack(ItemCategory.Material, 0));
            Assert.AreEqual(1500, InventoryItemData.ResolveMaxStack(ItemCategory.Material, 1500));
            Assert.AreEqual(99, InventoryItemData.ResolveMaxStack(ItemCategory.Consumable, 0));
            Assert.AreEqual(24, InventoryItemData.ResolveMaxStack(ItemCategory.Consumable, 24));
        }

        /// <summary>장비 분류는 재정의값과 무관하게 한 칸당 하나로 고정됩니다.</summary>
        [Test]
        public void ResolveMaxStack_EquipmentCategoriesAreAlwaysNonStackable()
        {
            Assert.AreEqual(1, InventoryItemData.ResolveMaxStack(ItemCategory.Weapon, 500));
            Assert.AreEqual(1, InventoryItemData.ResolveMaxStack(ItemCategory.Armor, 500));
            Assert.AreEqual(1, InventoryItemData.ResolveMaxStack(ItemCategory.Accessory, 500));
        }

        /// <summary>장비 부위와 분류가 일치해야 하며 일반 아이템은 장비 칸을 사용하지 않습니다.</summary>
        [Test]
        public void IsEquipmentSlotCompatible_RejectsCategoryAndSlotMismatch()
        {
            Assert.IsTrue(InventoryItemData.IsEquipmentSlotCompatible(
                ItemCategory.Armor, InventoryEquipmentSlot.Chest));
            Assert.IsTrue(InventoryItemData.IsEquipmentSlotCompatible(
                ItemCategory.Accessory, InventoryEquipmentSlot.Accessory));
            Assert.IsFalse(InventoryItemData.IsEquipmentSlotCompatible(
                ItemCategory.Material, InventoryEquipmentSlot.Helmet));
            Assert.IsFalse(InventoryItemData.IsEquipmentSlotCompatible(
                ItemCategory.Armor, InventoryEquipmentSlot.Accessory));
            Assert.IsFalse(InventoryItemData.IsEquipmentSlotCompatible(
                ItemCategory.Accessory, InventoryEquipmentSlot.None));
        }

        /// <summary>각 분류의 공통 중첩 한도가 획득 경로에서 별도 슬롯 배치를 결정합니다.</summary>
        [Test]
        public void TryAdd_UsesResolvedStackRulesForMaterialsConsumablesAndEquipment()
        {
            ItemId consumable = new ItemId(1009);
            ItemId armor = new ItemId(1010);
            ItemId accessory = new ItemId(1011);
            var inventory = new SlotInventory(10, new[]
            {
                new InventoryItemDefinition(
                    Stone, InventoryItemData.ResolveMaxStack(ItemCategory.Material, 0)),
                new InventoryItemDefinition(
                    consumable, InventoryItemData.ResolveMaxStack(ItemCategory.Consumable, 12)),
                new InventoryItemDefinition(
                    StoneWeapon, InventoryItemData.ResolveMaxStack(ItemCategory.Weapon, 0)),
                new InventoryItemDefinition(
                    armor, InventoryItemData.ResolveMaxStack(ItemCategory.Armor, 0), InventoryEquipmentSlot.Helmet),
                new InventoryItemDefinition(
                    accessory, InventoryItemData.ResolveMaxStack(ItemCategory.Accessory, 0), InventoryEquipmentSlot.Accessory)
            });

            Assert.IsTrue(inventory.TryAdd(Stone, 1000));
            Assert.IsTrue(inventory.TryAdd(consumable, 13));
            Assert.IsTrue(inventory.TryAdd(StoneWeapon, 2));
            Assert.IsTrue(inventory.TryAdd(armor, 2));
            Assert.IsTrue(inventory.TryAdd(accessory, 2));

            AssertSlot(inventory, 0, Stone, 999);
            AssertSlot(inventory, 1, Stone, 1);
            AssertSlot(inventory, 2, consumable, 12);
            AssertSlot(inventory, 3, consumable, 1);
            AssertSlot(inventory, 4, StoneWeapon, 1);
            AssertSlot(inventory, 5, StoneWeapon, 1);
            AssertSlot(inventory, 6, armor, 1);
            AssertSlot(inventory, 7, armor, 1);
            AssertSlot(inventory, 8, accessory, 1);
            AssertSlot(inventory, 9, accessory, 1);
            Assert.AreEqual(2, inventory.GetTotalCount(StoneWeapon));
            Assert.AreEqual(2, inventory.GetTotalCount(armor));
            Assert.AreEqual(2, inventory.GetTotalCount(accessory));
        }
        /// <summary>이 테스트는 <c>TryAdd_FillsExistingStackBeforeUsingNextSlot</c> 시나리오의 기대 동작을 검증합니다.</summary>

        [Test]
        public void TryAdd_FillsExistingStackBeforeUsingNextSlot()
        {
            SlotInventory inventory = CreateInventory(3, 5);

            Assert.IsTrue(inventory.TryAdd(Copper, 4));
            Assert.IsTrue(inventory.TryAdd(Copper, 3));

            AssertSlot(inventory, 0, Copper, 5);
            AssertSlot(inventory, 1, Copper, 2);
            AssertSlot(inventory, 2, default, 0);
        }
        /// <summary>이 테스트는 <c>TryAdd_UsesFollowingSlotWhenMaximumStackIsExceeded</c> 시나리오의 기대 동작을 검증합니다.</summary>

        [Test]
        public void TryAdd_UsesFollowingSlotWhenMaximumStackIsExceeded()
        {
            SlotInventory inventory = CreateInventory(2, 999);

            Assert.IsTrue(inventory.TryAdd(Copper, 1000));

            AssertSlot(inventory, 0, Copper, 999);
            AssertSlot(inventory, 1, Copper, 1);
        }

        /// <summary>Stone 재료는 설정된 최대 수량까지 같은 슬롯에 중첩됩니다.</summary>
        [Test]
        public void TryAdd_StoneMaterialKeepsConfiguredStacking()
        {
            var inventory = new SlotInventory(2, new[]
            {
                new InventoryItemDefinition(Stone, 999),
                new InventoryItemDefinition(StoneWeapon, 1)
            });

            Assert.IsTrue(inventory.TryAdd(Stone, 20));

            AssertSlot(inventory, 0, Stone, 20);
            AssertSlot(inventory, 1, default, 0);
        }

        /// <summary>비중첩 무기는 획득 시 슬롯마다 하나씩 들어가며 같은 슬롯으로 합쳐지지 않습니다.</summary>
        [Test]
        public void TryAdd_AndTryMove_NonStackableWeaponUsesSeparateSlots()
        {
            var inventory = new SlotInventory(3, new[]
            {
                new InventoryItemDefinition(
                    StoneWeapon, InventoryItemData.ResolveMaxStack(ItemCategory.Weapon, 0))
            });
            Assert.IsTrue(inventory.TryAdd(StoneWeapon, 2));

            Assert.IsFalse(inventory.TryMove(1, 0));

            AssertSlot(inventory, 0, StoneWeapon, 1);
            AssertSlot(inventory, 1, StoneWeapon, 1);
            Assert.AreEqual(2, inventory.GetTotalCount(StoneWeapon));
        }

        /// <summary>장착 부위가 지정된 아이템은 중첩 수량을 1보다 크게 설정할 수 없습니다.</summary>
        [Test]
        public void Constructor_RejectsStackableEquipmentDefinition()
        {
            Assert.Throws<System.ArgumentException>(() => new SlotInventory(1, new[]
            {
                new InventoryItemDefinition(Helmet, 2, InventoryEquipmentSlot.Helmet)
            }));
            Assert.Throws<System.ArgumentException>(() => new SlotInventory(1, new[]
            {
                new InventoryItemDefinition(AccessoryItem, 2, InventoryEquipmentSlot.Accessory)
            }));
        }

        /// <summary>가방 뒤쪽에 있는 기존 스택을 빈 퀵슬롯보다 먼저 채웁니다.</summary>
        [Test]
        public void TryAdd_FillsExistingStorageStackBeforeEmptyQuickSlot()
        {
            SlotInventory inventory = CreateInventory(4, 5);
            Assert.IsTrue(inventory.TryAdd(Copper, 4));
            Assert.IsTrue(inventory.TryMove(0, 2));

            Assert.IsTrue(inventory.TryAdd(Copper, 2));

            AssertSlot(inventory, 0, Copper, 1);
            AssertSlot(inventory, 2, Copper, 5);
            Assert.AreEqual(6, inventory.GetTotalCount(Copper));
        }
        /// <summary>이 테스트는 <c>TryAdd_RejectsCapacityOverflowWithoutPartialChange</c> 시나리오의 기대 동작을 검증합니다.</summary>

        [Test]
        public void TryAdd_RejectsCapacityOverflowWithoutPartialChange()
        {
            SlotInventory inventory = CreateInventory(1, 5);
            Assert.IsTrue(inventory.TryAdd(Copper, 4));

            Assert.IsFalse(inventory.TryAdd(Copper, 2));

            AssertSlot(inventory, 0, Copper, 4);
            Assert.AreEqual(4, inventory.GetTotalCount(Copper));
        }
        /// <summary>이 테스트는 <c>TryRemove_ClearsEmptySlotAndAllowsItToBeReused</c> 시나리오의 기대 동작을 검증합니다.</summary>

        [Test]
        public void TryRemove_ClearsEmptySlotAndAllowsItToBeReused()
        {
            SlotInventory inventory = CreateInventory(1, 5);
            Assert.IsTrue(inventory.TryAdd(Copper, 5));

            Assert.IsTrue(inventory.TryRemove(Copper, 5));
            AssertSlot(inventory, 0, default, 0);
            Assert.IsTrue(inventory.TryAdd(Iron, 2));
            AssertSlot(inventory, 0, Iron, 2);
        }
        /// <summary>테스트에서 확인할 전체 개수 및 아이템 독립 값을 조회합니다.</summary>

        [Test]
        public void GetTotalCount_SumsStacksAndKeepsItemIdsIndependent()
        {
            SlotInventory inventory = CreateInventory(3, 5);
            Assert.IsTrue(inventory.TryAdd(Copper, 8));
            Assert.IsTrue(inventory.TryAdd(Iron, 3));

            Assert.AreEqual(8, inventory.GetTotalCount(Copper));
            Assert.AreEqual(3, inventory.GetTotalCount(Iron));
            Assert.AreEqual(0, inventory.GetTotalCount(new ItemId(9000)));
        }
        /// <summary>이 테스트는 <c>ReservedReward_BlocksCompetingChangesUntilCommittedOrCancelled</c> 시나리오의 기대 동작을 검증합니다.</summary>

        [Test]
        public void ReservedReward_BlocksCompetingChangesUntilCommittedOrCancelled()
        {
            SlotInventory inventory = CreateInventory(1, 2);

            Assert.IsTrue(inventory.TryReserveAdd(Copper, 2));
            Assert.IsFalse(inventory.TryAdd(Copper, 1));
            Assert.IsFalse(inventory.TryRemove(Copper, 1));
            Assert.IsTrue(inventory.CommitReservedAdd(Copper, 2));
            Assert.AreEqual(2, inventory.GetTotalCount(Copper));
            Assert.IsTrue(inventory.TryRemove(Copper, 2));

            Assert.IsTrue(inventory.TryReserveAdd(Iron, 1));
            Assert.IsTrue(inventory.CancelReservedAdd(Iron, 1));
            Assert.IsTrue(inventory.TryAdd(Copper, 1));
        }

        /// <summary>선택한 퀵슬롯만 예약·차감하며 배치 실패 취소는 수량을 바꾸지 않습니다.</summary>
        [Test]
        public void ReservedRemoval_ConsumesOnlySelectedSlotAndCancelPreservesItems()
        {
            SlotInventory inventory = CreateInventory(3, 5);
            Assert.IsTrue(inventory.TryAdd(Dirt, 8));
            AssertSlot(inventory, 0, Dirt, 5);
            AssertSlot(inventory, 1, Dirt, 3);

            int changedCount = 0;
            int changedIndex = -1;
            InventorySlot changedSlot = default;
            inventory.SlotChanged += (index, slot) =>
            {
                changedCount++;
                changedIndex = index;
                changedSlot = slot;
            };

            Assert.IsTrue(inventory.TryReserveRemoveFromSlot(1, Dirt, 1));
            Assert.IsFalse(inventory.TryAdd(Stone, 1));
            Assert.IsFalse(inventory.TryRemove(Dirt, 1));
            Assert.IsFalse(inventory.TryMove(0, 2));
            Assert.IsFalse(inventory.TryCraft(new[] { Dirt }, new[] { 1 }, Stone, 1));
            AssertSlot(inventory, 1, Dirt, 3);
            Assert.AreEqual(0, changedCount);

            Assert.IsFalse(inventory.CommitReservedRemoveFromSlot(0, Dirt, 1));
            Assert.IsTrue(inventory.CancelReservedRemoveFromSlot(1, Dirt, 1));
            AssertSlot(inventory, 1, Dirt, 3);
            Assert.AreEqual(0, changedCount);

            Assert.IsTrue(inventory.TryReserveRemoveFromSlot(1, Dirt, 1));
            Assert.IsTrue(inventory.CommitReservedRemoveFromSlot(1, Dirt, 1));

            AssertSlot(inventory, 0, Dirt, 5);
            AssertSlot(inventory, 1, Dirt, 2);
            Assert.AreEqual(7, inventory.GetTotalCount(Dirt));
            Assert.AreEqual(1, changedCount);
            Assert.AreEqual(1, changedIndex);
            Assert.AreEqual(Dirt, changedSlot.ItemId);
            Assert.AreEqual(2, changedSlot.Amount);
            Assert.IsTrue(inventory.TryAdd(Stone, 1), "예약 종료 후 다른 슬롯 작업을 다시 허용해야 합니다.");
        }

        /// <summary>가방 범위 밖, 잘못된 수량, 다른 아이템 슬롯은 제거 예약을 받을 수 없습니다.</summary>
        [Test]
        public void ReservedRemoval_RejectsInvalidSlotAndAmount()
        {
            InventoryEquipmentSlot[] requirements =
            {
                InventoryEquipmentSlot.None,
                InventoryEquipmentSlot.Helmet
            };
            var inventory = new SlotInventory(2, new[]
            {
                new InventoryItemDefinition(Dirt, 5),
                new InventoryItemDefinition(Helmet, 1, InventoryEquipmentSlot.Helmet)
            }, 1, requirements);
            Assert.IsTrue(inventory.TryAdd(Dirt, 1));

            Assert.IsFalse(inventory.TryReserveRemoveFromSlot(-1, Dirt, 1));
            Assert.IsFalse(inventory.TryReserveRemoveFromSlot(1, Dirt, 1));
            Assert.IsFalse(inventory.TryReserveRemoveFromSlot(0, Dirt, 0));
            Assert.IsFalse(inventory.TryReserveRemoveFromSlot(0, Dirt, 2));
            Assert.IsFalse(inventory.TryReserveRemoveFromSlot(0, Stone, 1));
            Assert.AreEqual(1, inventory.GetTotalCount(Dirt));
        }
        /// <summary>이 테스트는 <c>TryMove_ToEmptySlotMovesEntireStackAndNotifiesBothSlots</c> 시나리오의 기대 동작을 검증합니다.</summary>

        [Test]
        public void TryMove_ToEmptySlotMovesEntireStackAndNotifiesBothSlots()
        {
            SlotInventory inventory = CreateInventory(2, 10);
            Assert.IsTrue(inventory.TryAdd(Copper, 7));
            int changedSlotCount = 0;
            inventory.SlotChanged += (_, _) => changedSlotCount++;

            Assert.IsTrue(inventory.TryMove(0, 1));

            AssertSlot(inventory, 0, default, 0);
            AssertSlot(inventory, 1, Copper, 7);
            Assert.AreEqual(7, inventory.GetTotalCount(Copper));
            Assert.AreEqual(2, changedSlotCount);
        }
        /// <summary>이 테스트는 <c>TryMove_DifferentItemsSwapsCompleteSlotValues</c> 시나리오의 기대 동작을 검증합니다.</summary>

        [Test]
        public void TryMove_DifferentItemsSwapsCompleteSlotValues()
        {
            SlotInventory inventory = CreateInventory(2, 10);
            Assert.IsTrue(inventory.TryAdd(Copper, 3));
            Assert.IsTrue(inventory.TryAdd(Iron, 8));

            Assert.IsTrue(inventory.TryMove(0, 1));

            AssertSlot(inventory, 0, Iron, 8);
            AssertSlot(inventory, 1, Copper, 3);
            Assert.AreEqual(3, inventory.GetTotalCount(Copper));
            Assert.AreEqual(8, inventory.GetTotalCount(Iron));
        }
        /// <summary>이 테스트는 <c>TryMove_SameItemsMergeUpToMaximumAndPreservesRemainder</c> 시나리오의 기대 동작을 검증합니다.</summary>

        [Test]
        public void TryMove_SameItemsMergeUpToMaximumAndPreservesRemainder()
        {
            SlotInventory inventory = CreateInventory(3, 5);
            Assert.IsTrue(inventory.TryAdd(Copper, 3));
            Assert.IsTrue(inventory.TryAdd(Copper, 4));
            Assert.IsTrue(inventory.TryRemove(Copper, 1));

            AssertSlot(inventory, 0, Copper, 4);
            AssertSlot(inventory, 1, Copper, 2);
            int totalBeforeMove = inventory.GetTotalCount(Copper);
            int changedSlotCount = 0;
            int[] changedIndices = new int[2];
            InventorySlot[] changedValues = new InventorySlot[2];
            inventory.SlotChanged += (index, slot) =>
            {
                changedIndices[changedSlotCount] = index;
                changedValues[changedSlotCount] = slot;
                changedSlotCount++;
            };

            Assert.IsTrue(inventory.TryMove(1, 0));

            AssertSlot(inventory, 0, Copper, 5);
            AssertSlot(inventory, 1, Copper, 1);
            Assert.AreEqual(totalBeforeMove, inventory.GetTotalCount(Copper));
            Assert.AreEqual(6, inventory.GetTotalCount(Copper));
            Assert.AreEqual(2, changedSlotCount);
            Assert.AreEqual(1, changedIndices[0]);
            Assert.AreEqual(0, changedIndices[1]);
            Assert.AreEqual(Copper, changedValues[0].ItemId);
            Assert.AreEqual(1, changedValues[0].Amount);
            Assert.AreEqual(Copper, changedValues[1].ItemId);
            Assert.AreEqual(5, changedValues[1].Amount);
        }
        /// <summary>이 테스트는 <c>TryMove_SameSlotOrFullSameItemTargetDoesNotChangeInventory</c> 시나리오의 기대 동작을 검증합니다.</summary>

        [Test]
        public void TryMove_SameSlotOrFullSameItemTargetDoesNotChangeInventory()
        {
            SlotInventory inventory = CreateInventory(2, 5);
            Assert.IsTrue(inventory.TryAdd(Copper, 10));
            int changedSlotCount = 0;
            inventory.SlotChanged += (_, _) => changedSlotCount++;

            Assert.IsFalse(inventory.TryMove(0, 0));
            Assert.IsFalse(inventory.TryMove(1, 0));

            AssertSlot(inventory, 0, Copper, 5);
            AssertSlot(inventory, 1, Copper, 5);
            Assert.AreEqual(10, inventory.GetTotalCount(Copper));
            Assert.AreEqual(0, changedSlotCount);
        }
        /// <summary>이 테스트는 <c>TryMove_RejectsInvalidSlotsEmptySourceAndReservedInventory</c> 시나리오의 기대 동작을 검증합니다.</summary>

        [Test]
        public void TryMove_RejectsInvalidSlotsEmptySourceAndReservedInventory()
        {
            SlotInventory inventory = CreateInventory(2, 10);
            Assert.IsFalse(inventory.TryMove(-1, 0));
            Assert.IsFalse(inventory.TryMove(0, 2));
            Assert.IsFalse(inventory.TryMove(0, 1));
            Assert.IsTrue(inventory.TryAdd(Dirt, 2));
            Assert.IsTrue(inventory.TryReserveAdd(Stone, 1));

            Assert.IsFalse(inventory.TryMove(0, 1));

            AssertSlot(inventory, 0, Dirt, 2);
            AssertSlot(inventory, 1, default, 0);
        }

        /// <summary>가방이 가득 차면 비어 있는 장비 칸을 보상 저장 공간으로 사용하지 않습니다.</summary>
        [Test]
        public void TryAdd_UsesOnlyQuickAndStorageSlotsAndPreservesExistingStackPriority()
        {
            InventoryEquipmentSlot[] requirements =
            {
                InventoryEquipmentSlot.None,
                InventoryEquipmentSlot.None,
                InventoryEquipmentSlot.Helmet,
                InventoryEquipmentSlot.Accessory
            };
            var inventory = new SlotInventory(4, new[]
            {
                new InventoryItemDefinition(Copper, 2),
                new InventoryItemDefinition(Helmet, 1, InventoryEquipmentSlot.Helmet)
            }, 2, requirements);

            Assert.IsTrue(inventory.TryAdd(Copper, 2));
            Assert.IsTrue(inventory.CanAdd(Copper, 2));
            Assert.IsTrue(inventory.TryAdd(Copper, 2));
            AssertSlot(inventory, 0, Copper, 2);
            AssertSlot(inventory, 1, Copper, 2);
            Assert.IsFalse(inventory.TryAdd(Helmet, 1));
            Assert.IsFalse(inventory.CanAdd(Copper, 1));
            AssertSlot(inventory, 2, default, 0);
            AssertSlot(inventory, 3, default, 0);
        }

        /// <summary>장비 이동은 부위가 맞는 단일 아이템만 허용하고 가방으로 되돌릴 수 있습니다.</summary>
        [Test]
        public void TryMove_EnforcesEquipmentTypeAndAllowsUnequipToBag()
        {
            InventoryEquipmentSlot[] requirements = new InventoryEquipmentSlot[8];
            requirements[2] = InventoryEquipmentSlot.Helmet;
            requirements[3] = InventoryEquipmentSlot.Chest;
            requirements[4] = InventoryEquipmentSlot.Legs;
            requirements[5] = InventoryEquipmentSlot.Accessory;
            requirements[6] = InventoryEquipmentSlot.Accessory;
            requirements[7] = InventoryEquipmentSlot.Accessory;
            var inventory = new SlotInventory(8, new[]
            {
                new InventoryItemDefinition(Helmet, 1, InventoryEquipmentSlot.Helmet),
                new InventoryItemDefinition(ChestArmor, 1, InventoryEquipmentSlot.Chest),
                new InventoryItemDefinition(AccessoryItem, 1, InventoryEquipmentSlot.Accessory)
            }, 2, requirements);
            Assert.IsTrue(inventory.TryAdd(Helmet, 1));
            Assert.IsTrue(inventory.TryAdd(ChestArmor, 1));

            Assert.IsFalse(inventory.TryMove(1, 2));
            Assert.IsTrue(inventory.TryMove(0, 2));
            Assert.IsFalse(inventory.TryRemove(Helmet, 1));
            Assert.IsFalse(inventory.TryMove(2, 3));
            Assert.IsTrue(inventory.TryMove(2, 0));

            AssertSlot(inventory, 0, Helmet, 1);
            AssertSlot(inventory, 2, default, 0);
        }

        /// <summary>재료가 여러 슬롯에 나뉘어 있어도 한 번에 소비하고 결과물을 지급합니다.</summary>
        [Test]
        public void TryCraft_ConsumesMaterialsAcrossStacksAndAwardsResultAtomically()
        {
            var inventory = new SlotInventory(3, new[]
            {
                new InventoryItemDefinition(Stone, 6),
                new InventoryItemDefinition(Copper, 999)
            });
            Assert.IsTrue(inventory.TryAdd(Stone, 10));
            int changedSlotCount = 0;
            inventory.SlotChanged += (_, _) => changedSlotCount++;

            Assert.IsTrue(inventory.CanCraft(new[] { Stone }, new[] { 10 }, Copper, 1));
            Assert.IsTrue(inventory.TryCraft(new[] { Stone }, new[] { 10 }, Copper, 1));

            Assert.AreEqual(0, inventory.GetTotalCount(Stone));
            Assert.AreEqual(1, inventory.GetTotalCount(Copper));
            Assert.AreEqual(2, changedSlotCount);
            AssertSlot(inventory, 0, Copper, 1);
            AssertSlot(inventory, 1, default, 0);
        }

        /// <summary>재료 부족이나 결과물 공간 부족 시 인벤토리 전체를 변경하지 않습니다.</summary>
        [Test]
        public void TryCraft_RejectsMissingMaterialsOrResultSpaceWithoutItemLoss()
        {
            SlotInventory insufficientInventory = CreateInventory(2, 999);
            Assert.IsTrue(insufficientInventory.TryAdd(Stone, 9));
            Assert.IsFalse(insufficientInventory.CanCraft(new[] { Stone }, new[] { 10 }, Copper, 1));
            Assert.IsFalse(insufficientInventory.TryCraft(new[] { Stone }, new[] { 10 }, Copper, 1));
            Assert.AreEqual(9, insufficientInventory.GetTotalCount(Stone));
            Assert.AreEqual(0, insufficientInventory.GetTotalCount(Copper));

            SlotInventory fullInventory = CreateInventory(1, 999);
            Assert.IsTrue(fullInventory.TryAdd(Stone, 100));
            Assert.IsFalse(fullInventory.TryCraft(new[] { Stone }, new[] { 10 }, Copper, 1));
            Assert.AreEqual(100, fullInventory.GetTotalCount(Stone));
            Assert.AreEqual(0, fullInventory.GetTotalCount(Copper));
            AssertSlot(fullInventory, 0, Stone, 100);
        }

        /// <summary>여러 무기 제작은 각각 별도 슬롯을 사용하고 공간 부족 시 재료를 보존합니다.</summary>
        [Test]
        public void TryCraft_NonStackableWeaponUsesSeparateSlotsAndRejectsFullInventoryAtomically()
        {
            var inventory = new SlotInventory(2, new[]
            {
                new InventoryItemDefinition(Stone, 999),
                new InventoryItemDefinition(
                    StoneWeapon, InventoryItemData.ResolveMaxStack(ItemCategory.Weapon, 0))
            });
            Assert.IsTrue(inventory.TryAdd(Stone, 20));

            Assert.IsTrue(inventory.TryCraft(new[] { Stone }, new[] { 10 }, StoneWeapon, 1));
            Assert.IsTrue(inventory.TryCraft(new[] { Stone }, new[] { 10 }, StoneWeapon, 1));

            Assert.AreEqual(2, inventory.GetTotalCount(StoneWeapon));
            AssertSlot(inventory, 0, StoneWeapon, 1);
            AssertSlot(inventory, 1, StoneWeapon, 1);

            var fullInventory = new SlotInventory(1, new[]
            {
                new InventoryItemDefinition(Stone, 999),
                new InventoryItemDefinition(
                    StoneWeapon, InventoryItemData.ResolveMaxStack(ItemCategory.Weapon, 0))
            });
            Assert.IsTrue(fullInventory.TryAdd(Stone, 20));

            Assert.IsFalse(fullInventory.TryCraft(new[] { Stone }, new[] { 10 }, StoneWeapon, 1));

            Assert.AreEqual(20, fullInventory.GetTotalCount(Stone));
            Assert.AreEqual(0, fullInventory.GetTotalCount(StoneWeapon));
            AssertSlot(fullInventory, 0, Stone, 20);
        }

        /// <summary>결과 수량이 중첩 한도를 넘으면 여러 슬롯으로 나누어 지급합니다.</summary>
        [Test]
        public void TryCraft_SplitsResultAcrossMaximumStacks()
        {
            var inventory = new SlotInventory(3, new[]
            {
                new InventoryItemDefinition(Stone, 999),
                new InventoryItemDefinition(Copper, 2)
            });
            Assert.IsTrue(inventory.TryAdd(Stone, 1));

            Assert.IsTrue(inventory.TryCraft(new[] { Stone }, new[] { 1 }, Copper, 3));

            Assert.AreEqual(0, inventory.GetTotalCount(Stone));
            Assert.AreEqual(3, inventory.GetTotalCount(Copper));
            AssertSlot(inventory, 0, Copper, 2);
            AssertSlot(inventory, 1, Copper, 1);
        }

        /// <summary>예약된 채굴 보상 처리 중에는 슬롯 변경과 경쟁하지 않도록 제작을 거부합니다.</summary>
        [Test]
        public void TryCraft_RejectsWhileInventoryAddIsReserved()
        {
            SlotInventory inventory = CreateInventory(2, 999);
            Assert.IsTrue(inventory.TryAdd(Stone, 10));
            Assert.IsTrue(inventory.TryReserveAdd(Copper, 1));

            Assert.IsFalse(inventory.TryCraft(new[] { Stone }, new[] { 10 }, Iron, 1));

            Assert.AreEqual(10, inventory.GetTotalCount(Stone));
            Assert.AreEqual(0, inventory.GetTotalCount(Iron));
            Assert.IsTrue(inventory.CancelReservedAdd(Copper, 1));
        }
        /// <summary>테스트에서 사용할 인벤토리 객체를 만들고 설정합니다.</summary>

        private static SlotInventory CreateInventory(int capacity, int maxStack)
        {
            return new SlotInventory(capacity, new[]
            {
                new InventoryItemDefinition(Copper, maxStack),
                new InventoryItemDefinition(Iron, maxStack),
                new InventoryItemDefinition(Dirt, maxStack),
                new InventoryItemDefinition(Stone, maxStack),
                new InventoryItemDefinition(StoneWeapon, 1)
            });
        }
        /// <summary>지정한 슬롯의 아이템 ID와 수량이 기대값과 일치하는지 검증합니다.</summary>

        private static void AssertSlot(SlotInventory inventory, int index, ItemId itemId, int amount)
        {
            Assert.IsTrue(inventory.TryGetSlot(index, out InventorySlot slot));
            Assert.AreEqual(itemId, slot.ItemId);
            Assert.AreEqual(amount, slot.Amount);
        }
    }
}
