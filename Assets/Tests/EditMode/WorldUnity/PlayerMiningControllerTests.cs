using System.Reflection;
using NUnit.Framework;
using Prohect_DOD_Undergird.DOD.World;
using Prohect_DOD_Undergird.World;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Prohect_DOD_Undergird.World.Tests
{
    /// <summary>
    /// 장착 채굴 도구의 거리, 커서 대상 셀 선택 및 채굴력 적용을 검증합니다.
    /// </summary>
    public sealed class PlayerMiningControllerTests
    {
        private GameObject playerObject;
        private PlayerMiningController miningController;
        private WorldMiningToolData toolData;
        private WorldMiningToolData strongerTool;
        private InventoryItemData copperItem;
        private InventoryItemData ironItem;
        private InventoryItemData dirtItem;
        private InventoryItemData stoneItem;
        private PlayerInventory playerInventory;
        private WorldGrid grid;
        /// <summary>각 테스트가 독립적으로 실행되도록 필요한 데이터와 객체를 준비합니다.</summary>

        [SetUp]
        public void SetUp()
        {
            playerObject = new GameObject("Mining Test Player");
            playerObject.SetActive(false);
            playerObject.transform.position = new Vector3(0.5f, 0.5f, 0f);
            CreatePlayerInventory(playerObject, 50, 999);
            miningController = playerObject.AddComponent<PlayerMiningController>();
            toolData = ScriptableObject.CreateInstance<WorldMiningToolData>();
            SetToolField("miningPower", 2);
            SetToolField("miningInterval", 0.5f);
            SetToolField("miningRange", 1.5f);
            miningController.SetEquippedTool(toolData);

            grid = CreateGridWithFloors(4, 1);
            Assert.IsTrue(grid.TryPlaceWall(new WorldGridCoordinate(1, 0), WallType.Stone, 10));
            Assert.IsTrue(grid.TryPlaceWall(new WorldGridCoordinate(2, 0), WallType.Soil, 10));
            Assert.IsTrue(miningController.Initialize(grid));
            playerObject.SetActive(true);
        }
        /// <summary>테스트에서 생성한 객체와 임시 상태를 정리합니다.</summary>

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(playerObject);
            Object.DestroyImmediate(toolData);
            if (strongerTool != null)
            {
                Object.DestroyImmediate(strongerTool);
            }

            if (copperItem != null)
            {
                Object.DestroyImmediate(copperItem);
            }

            if (ironItem != null)
            {
                Object.DestroyImmediate(ironItem);
            }

            if (dirtItem != null)
            {
                Object.DestroyImmediate(dirtItem);
            }

            if (stoneItem != null)
            {
                Object.DestroyImmediate(stoneItem);
            }
        }
        /// <summary>이 테스트는 <c>TryMineAtWorldPosition_UsesCursorCellAndDamagesOnlyThatWall</c> 시나리오의 기대 동작을 검증합니다.</summary>

        [Test]
        public void TryMineAtWorldPosition_UsesCursorCellAndDamagesOnlyThatWall()
        {
            Assert.IsTrue(miningController.TryMineAtWorldPosition(new Vector2(1.2f, 0.4f)));

            Assert.IsTrue(grid.TryGetWall(new WorldGridCoordinate(1, 0), out WorldWallData selectedWall));
            Assert.AreEqual(8, selectedWall.CurrentDurability);
            Assert.IsTrue(grid.TryGetWall(new WorldGridCoordinate(2, 0), out WorldWallData otherWall));
            Assert.AreEqual(10, otherWall.CurrentDurability);
        }
        /// <summary>이 테스트는 <c>TryMineAtWorldPosition_RejectsWallOutsideEquippedToolRange</c> 시나리오의 기대 동작을 검증합니다.</summary>

        [Test]
        public void TryMineAtWorldPosition_RejectsWallOutsideEquippedToolRange()
        {
            Assert.IsFalse(miningController.TryMineAtWorldPosition(new Vector2(2.5f, 0.5f)));

            Assert.IsTrue(grid.TryGetWall(new WorldGridCoordinate(2, 0), out WorldWallData wall));
            Assert.AreEqual(10, wall.CurrentDurability);
        }
        /// <summary>테스트 대상에 필요한 설정값을 지정합니다.</summary>

        [Test]
        public void SetEquippedTool_ChangesMiningPowerAndRange()
        {
            strongerTool = ScriptableObject.CreateInstance<WorldMiningToolData>();
            SetToolField(strongerTool, "miningPower", 5);
            SetToolField(strongerTool, "miningInterval", 0.2f);
            SetToolField(strongerTool, "miningRange", 1.1f);
            miningController.SetEquippedTool(strongerTool);

            Assert.IsTrue(miningController.TryMineAtWorldPosition(new Vector2(1.2f, 0.4f)));
            Assert.IsTrue(grid.TryGetWall(new WorldGridCoordinate(1, 0), out WorldWallData wall));
            Assert.AreEqual(5, wall.CurrentDurability);

            Assert.IsFalse(miningController.TryMineAtWorldPosition(new Vector2(2.5f, 0.5f)));
            Assert.IsTrue(grid.TryGetWall(new WorldGridCoordinate(2, 0), out WorldWallData outOfRangeWall));
            Assert.AreEqual(10, outOfRangeWall.CurrentDurability);

        }
        /// <summary>이 테스트는 <c>TryMineAtWorldPosition_AwardsOreOnlyOnceWhenTheWallIsDestroyed</c> 시나리오의 기대 동작을 검증합니다.</summary>

        [Test]
        public void TryMineAtWorldPosition_AwardsOreOnlyOnceWhenTheWallIsDestroyed()
        {
            Assert.IsTrue(grid.TryDamageWall(new WorldGridCoordinate(1, 0), 10, out _, out bool copperRemoved));
            Assert.IsTrue(copperRemoved);
            Assert.IsTrue(grid.TryDamageWall(new WorldGridCoordinate(2, 0), 10, out _, out bool ironRemoved));
            Assert.IsTrue(ironRemoved);

            var copperOre = new WorldOreDefinition(
                WallType.CopperOre, WallType.Stone, WorldResourceType.Copper,
                11, 0.1f, 0.5f, 2, 3);
            var ironOre = new WorldOreDefinition(
                WallType.IronOre, WallType.Stone, WorldResourceType.Iron,
                12, 0.1f, 0.5f, 1, 2);
            Assert.IsTrue(grid.TryPlaceOreWall(new WorldGridCoordinate(1, 0), copperOre));
            Assert.IsTrue(grid.TryPlaceOreWall(new WorldGridCoordinate(2, 0), ironOre));
            SetToolField("miningPower", 1);
            SetToolField("miningRange", 3f);
            miningController.SetEquippedTool(toolData);

            Assert.IsTrue(miningController.TryMineAtWorldPosition(new Vector2(1.5f, 0.5f)));
            Assert.AreEqual(0, miningController.ResourceInventory.GetAmount(WorldResourceType.Copper));
            Assert.IsTrue(miningController.TryMineAtWorldPosition(new Vector2(1.5f, 0.5f)));
            Assert.AreEqual(3, miningController.ResourceInventory.GetAmount(WorldResourceType.Copper));
            Assert.IsFalse(miningController.TryMineAtWorldPosition(new Vector2(1.5f, 0.5f)));
            Assert.AreEqual(3, miningController.ResourceInventory.GetAmount(WorldResourceType.Copper));

            Assert.IsTrue(miningController.TryMineAtWorldPosition(new Vector2(2.5f, 0.5f)));
            Assert.AreEqual(2, miningController.ResourceInventory.GetAmount(WorldResourceType.Iron));
            Assert.IsFalse(miningController.TryMineAtWorldPosition(new Vector2(2.5f, 0.5f)));
            Assert.AreEqual(2, miningController.ResourceInventory.GetAmount(WorldResourceType.Iron));
        }
        /// <summary>이 테스트는 <c>WorldResourceInventory_RejectsInvalidAmountsAndKeepsResourceCountsIndependent</c> 시나리오의 기대 동작을 검증합니다.</summary>

        [Test]
        public void WorldResourceInventory_RejectsInvalidAmountsAndKeepsResourceCountsIndependent()
        {
            var inventory = new WorldResourceInventory();

            Assert.IsFalse(inventory.TryAdd(WorldResourceType.Copper, 0));
            Assert.IsFalse(inventory.TryAdd(WorldResourceType.Iron, -1));
            Assert.IsFalse(inventory.TryAdd(WorldResourceType.None, 5));
            Assert.IsTrue(inventory.TryAdd(WorldResourceType.Copper, 4));
            Assert.IsTrue(inventory.TryAdd(WorldResourceType.Iron, 2));
            Assert.IsTrue(inventory.TryAdd(WorldResourceType.Dirt, 1000));
            Assert.IsTrue(inventory.TryAdd(WorldResourceType.Stone, 999));

            Assert.AreEqual(4, inventory.GetAmount(WorldResourceType.Copper));
            Assert.AreEqual(2, inventory.GetAmount(WorldResourceType.Iron));
            Assert.AreEqual(1000, inventory.GetAmount(WorldResourceType.Dirt));
            Assert.AreEqual(999, inventory.GetAmount(WorldResourceType.Stone));
        }
        /// <summary>테스트 대상에 필요한 설정값을 지정합니다.</summary>

        [Test]
        public void Setup_DoesNotAwardResourcesForUnminedNaturalWalls()
        {
            Assert.AreEqual(0, miningController.ResourceInventory.GetAmount(WorldResourceType.Dirt));
            Assert.AreEqual(0, miningController.ResourceInventory.GetAmount(WorldResourceType.Stone));
            Assert.AreEqual(0, miningController.ResourceInventory.GetAmount(WorldResourceType.Copper));
            Assert.AreEqual(0, miningController.ResourceInventory.GetAmount(WorldResourceType.Iron));
        }
        /// <summary>이 테스트는 <c>TryMineAtWorldPosition_AwardsDirtAndStoneOnlyWhenEachWallIsDestroyed</c> 시나리오의 기대 동작을 검증합니다.</summary>

        [Test]
        public void TryMineAtWorldPosition_AwardsDirtAndStoneOnlyWhenEachWallIsDestroyed()
        {
            SetToolField("miningPower", 10);
            SetToolField("miningRange", 2.5f);
            miningController.SetEquippedTool(toolData);

            Assert.IsTrue(miningController.TryMineAtWorldPosition(new Vector2(1.5f, 0.5f)));
            Assert.IsTrue(miningController.TryMineAtWorldPosition(new Vector2(2.5f, 0.5f)));
            Assert.AreEqual(1, miningController.ResourceInventory.GetAmount(WorldResourceType.Stone));
            Assert.AreEqual(1, miningController.ResourceInventory.GetAmount(WorldResourceType.Dirt));
            Assert.AreEqual(0, miningController.ResourceInventory.GetAmount(WorldResourceType.Copper));
            Assert.AreEqual(0, miningController.ResourceInventory.GetAmount(WorldResourceType.Iron));
            Assert.IsFalse(grid.TryGetWall(new WorldGridCoordinate(1, 0), out _));
            Assert.IsFalse(grid.TryGetWall(new WorldGridCoordinate(2, 0), out _));
            Assert.IsFalse(miningController.TryMineAtWorldPosition(new Vector2(1.5f, 0.5f)));
            Assert.IsFalse(miningController.TryMineAtWorldPosition(new Vector2(2.5f, 0.5f)));
            Assert.AreEqual(1, miningController.ResourceInventory.GetAmount(WorldResourceType.Stone));
            Assert.AreEqual(1, miningController.ResourceInventory.GetAmount(WorldResourceType.Dirt));
        }
        /// <summary>이 테스트는 <c>TryMineAtWorldPosition_DoesNotAwardBaseWallBeforeDestruction</c> 시나리오의 기대 동작을 검증합니다.</summary>

        [Test]
        public void TryMineAtWorldPosition_DoesNotAwardBaseWallBeforeDestruction()
        {
            Assert.IsTrue(miningController.TryMineAtWorldPosition(new Vector2(1.5f, 0.5f)));

            Assert.AreEqual(0, miningController.ResourceInventory.GetAmount(WorldResourceType.Stone));
            Assert.IsTrue(grid.TryGetWall(new WorldGridCoordinate(1, 0), out WorldWallData wall));
            Assert.AreEqual(8, wall.CurrentDurability);
        }
        /// <summary>이 테스트는 <c>PlayerInventory_UsesConfiguredIdsAndMaximumStackFromItemData</c> 시나리오의 기대 동작을 검증합니다.</summary>

        [Test]
        public void PlayerInventory_UsesConfiguredIdsAndMaximumStackFromItemData()
        {
            Assert.AreEqual(50, playerInventory.InventorySlotCount);
            Assert.AreEqual(56, playerInventory.Inventory.Capacity);
            Assert.IsTrue(playerInventory.TryAdd(new ItemId(1001), 1000));
            Assert.IsTrue(playerInventory.TryGetSlot(0, out InventorySlot firstStack));
            Assert.IsTrue(playerInventory.TryGetSlot(1, out InventorySlot secondStack));

            Assert.AreEqual(new ItemId(1001), firstStack.ItemId);
            Assert.AreEqual(999, firstStack.Amount);
            Assert.AreEqual(new ItemId(1001), secondStack.ItemId);
            Assert.AreEqual(1, secondStack.Amount);
            Assert.AreEqual(1000, miningController.ResourceInventory.GetAmount(WorldResourceType.Copper));

            Assert.IsTrue(playerInventory.TryAdd(new ItemId(1003), 1000));
            Assert.IsTrue(playerInventory.TryGetSlot(2, out InventorySlot firstDirtStack));
            Assert.IsTrue(playerInventory.TryGetSlot(3, out InventorySlot secondDirtStack));
            Assert.AreEqual(new ItemId(1003), firstDirtStack.ItemId);
            Assert.AreEqual(999, firstDirtStack.Amount);
            Assert.AreEqual(new ItemId(1003), secondDirtStack.ItemId);
            Assert.AreEqual(1, secondDirtStack.Amount);
            Assert.AreEqual(1000, miningController.ResourceInventory.GetAmount(WorldResourceType.Dirt));
            Assert.IsTrue(playerInventory.TryAdd(new ItemId(1004), 1000));
            Assert.IsTrue(playerInventory.TryGetSlot(4, out InventorySlot firstStoneStack));
            Assert.IsTrue(playerInventory.TryGetSlot(5, out InventorySlot secondStoneStack));
            Assert.AreEqual(new ItemId(1004), firstStoneStack.ItemId);
            Assert.AreEqual(999, firstStoneStack.Amount);
            Assert.AreEqual(new ItemId(1004), secondStoneStack.ItemId);
            Assert.AreEqual(1, secondStoneStack.Amount);
            Assert.AreEqual(1000, miningController.ResourceInventory.GetAmount(WorldResourceType.Stone));
        }
        /// <summary>이 테스트는 <c>TryMineAtWorldPosition_FullInventoryRejectsFinalOreHitAndPreservesWall</c> 시나리오의 기대 동작을 검증합니다.</summary>

        [Test]
        public void TryMineAtWorldPosition_FullInventoryRejectsFinalOreHitAndPreservesWall()
        {
            Object.DestroyImmediate(playerObject);
            DestroyTestItems();
            playerObject = new GameObject("Full Mining Inventory Player");
            playerObject.SetActive(false);
            playerObject.transform.position = new Vector3(0.5f, 0.5f, 0f);
            CreatePlayerInventory(playerObject, 1, 1);
            miningController = playerObject.AddComponent<PlayerMiningController>();
            Assert.IsTrue(miningController.Initialize(grid));
            playerObject.SetActive(true);
            miningController.SetEquippedTool(toolData);

            Assert.IsTrue(playerInventory.TryAdd(new ItemId(1001), 1));
            Assert.IsTrue(grid.TryDamageWall(new WorldGridCoordinate(1, 0), 10, out _, out _));
            var copperOre = new WorldOreDefinition(
                WallType.CopperOre, WallType.Stone, WorldResourceType.Copper,
                11, 0.1f, 0.5f, 10, 1);
            Assert.IsTrue(grid.TryPlaceOreWall(new WorldGridCoordinate(1, 0), copperOre));
            SetToolField("miningPower", 10);
            miningController.SetEquippedTool(toolData);

            Assert.IsFalse(miningController.TryMineAtWorldPosition(new Vector2(1.5f, 0.5f)));
            Assert.IsTrue(grid.TryGetWall(new WorldGridCoordinate(1, 0), out WorldWallData wall));
            Assert.AreEqual(10, wall.CurrentDurability);
            Assert.AreEqual(1, miningController.ResourceInventory.GetAmount(WorldResourceType.Copper));
        }
        /// <summary>이 테스트는 <c>TryMineAtWorldPosition_FullInventoryRejectsFinalBaseWallHitAndPreservesWall</c> 시나리오의 기대 동작을 검증합니다.</summary>

        [Test]
        public void TryMineAtWorldPosition_FullInventoryRejectsFinalBaseWallHitAndPreservesWall()
        {
            Object.DestroyImmediate(playerObject);
            DestroyTestItems();
            playerObject = new GameObject("Full Base Mining Inventory Player");
            playerObject.SetActive(false);
            playerObject.transform.position = new Vector3(0.5f, 0.5f, 0f);
            CreatePlayerInventory(playerObject, 1, 1);
            miningController = playerObject.AddComponent<PlayerMiningController>();
            Assert.IsTrue(miningController.Initialize(grid));
            playerObject.SetActive(true);
            SetToolField("miningPower", 10);
            SetToolField("miningRange", 1.5f);
            miningController.SetEquippedTool(toolData);
            Assert.IsTrue(playerInventory.TryAdd(new ItemId(1001), 1));

            Assert.IsFalse(miningController.TryMineAtWorldPosition(new Vector2(1.5f, 0.5f)));

            Assert.IsTrue(grid.TryGetWall(new WorldGridCoordinate(1, 0), out WorldWallData wall));
            Assert.AreEqual(WallType.Stone, wall.Type);
            Assert.AreEqual(10, wall.CurrentDurability);
            Assert.AreEqual(0, miningController.ResourceInventory.GetAmount(WorldResourceType.Stone));
        }
        /// <summary>테스트에서 사용할 플레이어 인벤토리 객체를 만들고 설정합니다.</summary>

        private void CreatePlayerInventory(GameObject target, int capacity, int maxStack)
        {
            copperItem = ScriptableObject.CreateInstance<InventoryItemData>();
            ironItem = ScriptableObject.CreateInstance<InventoryItemData>();
            dirtItem = ScriptableObject.CreateInstance<InventoryItemData>();
            stoneItem = ScriptableObject.CreateInstance<InventoryItemData>();
            SetItemField(copperItem, "itemId", 1001);
            SetItemField(copperItem, "displayName", "Copper Ore");
            SetItemField(copperItem, "maxStackOverride", maxStack);
            SetItemField(ironItem, "itemId", 1002);
            SetItemField(ironItem, "displayName", "Iron Ore");
            SetItemField(ironItem, "maxStackOverride", 999);
            SetItemField(dirtItem, "itemId", 1003);
            SetItemField(dirtItem, "displayName", "Dirt");
            SetItemField(dirtItem, "maxStackOverride", 999);
            SetItemField(stoneItem, "itemId", 1004);
            SetItemField(stoneItem, "displayName", "Stone");
            SetItemField(stoneItem, "maxStackOverride", 999);

            playerInventory = target.AddComponent<PlayerInventory>();
            SetInventoryField("slotCapacity", capacity);
            SetInventoryField("itemDefinitions", new[] { copperItem, ironItem, dirtItem, stoneItem });
            SetInventoryField("resourceBindings", new[]
            {
                new InventoryResourceBinding(WorldResourceType.Copper, copperItem),
                new InventoryResourceBinding(WorldResourceType.Iron, ironItem),
                new InventoryResourceBinding(WorldResourceType.Dirt, dirtItem),
                new InventoryResourceBinding(WorldResourceType.Stone, stoneItem)
            });
            Assert.IsTrue(playerInventory.Initialize());
        }
        /// <summary>이 테스트는 <c>DestroyTestItems</c> 시나리오의 기대 동작을 검증합니다.</summary>

        private void DestroyTestItems()
        {
            if (copperItem != null) Object.DestroyImmediate(copperItem);
            if (ironItem != null) Object.DestroyImmediate(ironItem);
            if (dirtItem != null) Object.DestroyImmediate(dirtItem);
            if (stoneItem != null) Object.DestroyImmediate(stoneItem);
            copperItem = null;
            ironItem = null;
            dirtItem = null;
            stoneItem = null;
        }
        /// <summary>테스트 대상의 비공개 설정값을 Reflection으로 지정합니다.</summary>

        private void SetInventoryField(string fieldName, object value)
        {
            FieldInfo field = typeof(PlayerInventory).GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field, $"{fieldName} 필드를 찾을 수 없습니다.");
            field.SetValue(playerInventory, value);
        }
        /// <summary>테스트 대상의 비공개 설정값을 Reflection으로 지정합니다.</summary>

        private static void SetItemField(InventoryItemData item, string fieldName, object value)
        {
            FieldInfo field = typeof(InventoryItemData).GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field, $"{fieldName} 필드를 찾을 수 없습니다.");
            field.SetValue(item, value);
        }
        /// <summary>테스트 대상의 비공개 설정값을 Reflection으로 지정합니다.</summary>

        private void SetToolField(string fieldName, object value)
        {
            SetToolField(toolData, fieldName, value);
        }
        /// <summary>테스트 대상의 비공개 설정값을 Reflection으로 지정합니다.</summary>

        private static void SetToolField(WorldMiningToolData target, string fieldName, object value)
        {
            FieldInfo field = typeof(WorldMiningToolData).GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field, $"{fieldName} 필드를 찾을 수 없습니다.");
            field.SetValue(target, value);
        }
        /// <summary>테스트에서 사용할 그리드 함께 객체를 만들고 설정합니다.</summary>

        private static WorldGrid CreateGridWithFloors(int width, int height)
        {
            var result = new WorldGrid(width, height, 1f, 1f);
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    Assert.IsTrue(result.TryPlaceFloor(new WorldGridCoordinate(x, y), FloorType.Ground));
                }
            }

            return result;
        }
    }
}
