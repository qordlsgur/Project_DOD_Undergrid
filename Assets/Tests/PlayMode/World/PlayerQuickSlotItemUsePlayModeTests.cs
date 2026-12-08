using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using Prohect_DOD_Undergird.DOD.World;
using Prohect_DOD_Undergird.World;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Prohect_DOD_Undergird.World.Tests
{
    /// <summary>퀵슬롯에 든 인벤토리 아이템이 무기와 채굴 실행기에 연결되는지 검증합니다.</summary>
    public sealed class PlayerQuickSlotItemUsePlayModeTests
    {
        private GameObject playerObject;
        private PlayerInventory playerInventory;
        private PlayerMiningController miningController;
        private Component inputHandler;
        private Component weaponManager;
        private Component weaponAttack;
        private InventoryItemData swordItem;
        private InventoryItemData pickaxeItem;
        private InventoryItemData dirtItem;
        private InventoryItemData stoneItem;
        private ScriptableObject swordWeapon;
        private ScriptableObject pickaxeWeapon;
        private WorldMiningToolData pickaxeTool;
        private GameObject heldInputReferenceObject;
        private Type inputHandlerType;
        private Type weaponManagerType;
        private Type weaponDataType;
        private int attackRequestCount;
        private int heldAttackRequestCount;

        /// <summary>실제 PlayerInventory와 아이템별 사용 설정으로 플레이어를 초기화합니다.</summary>
        [UnitySetUp]
        public IEnumerator SetUp()
        {
            // Unity/NUnit fixture가 재사용되어도 공격 횟수는 각 테스트에서 독립적으로 계산합니다.
            attackRequestCount = 0;
            heldAttackRequestCount = 0;
            playerObject = new GameObject("Quick Slot Item Use Test Player");
            playerObject.SetActive(false);
            playerObject.transform.position = new Vector3(0.5f, 0.5f, 0f);

            playerInventory = playerObject.AddComponent<PlayerInventory>();
            swordItem = CreateItem(1005, "Stone Weapon", 0, ItemCategory.Weapon);
            pickaxeItem = CreateItem(1006, "Basic Pickaxe", 0, ItemCategory.Weapon);
            dirtItem = CreateItem(1003, "Dirt", 999);
            stoneItem = CreateItem(1004, "Stone", 999);
            SetField(playerInventory, "itemDefinitions", new[] { swordItem, pickaxeItem, dirtItem, stoneItem });
            SetField(playerInventory, "resourceBindings", new[]
            {
                new InventoryResourceBinding(WorldResourceType.Stone, stoneItem)
            });
            ConfigureStartingItems(playerInventory, swordItem, pickaxeItem);
            Assert.IsTrue(playerInventory.Initialize());

            inputHandlerType = FindType("Prohect_DOD_Undergird.Player.PlayerInputHandler");
            weaponManagerType = FindType("Prohect_DOD_Undergird.Player.WeaponManager");
            weaponDataType = FindType("Prohect_DOD_Undergird.Player.WeaponData");
            weaponManager = playerObject.AddComponent(weaponManagerType);
            inputHandler = playerObject.AddComponent(inputHandlerType);
            weaponAttack = playerObject.GetComponent(FindType("Prohect_DOD_Undergird.Player.WeaponAttack"));
            miningController = playerObject.GetComponent<PlayerMiningController>();

            swordWeapon = ScriptableObject.CreateInstance(weaponDataType);
            pickaxeWeapon = ScriptableObject.CreateInstance(weaponDataType);
            pickaxeTool = ScriptableObject.CreateInstance<WorldMiningToolData>();
            ConfigureQuickSlotBindings(inputHandler, swordItem, swordWeapon, pickaxeItem, pickaxeWeapon, pickaxeTool);

            playerObject.SetActive(true);
            yield return null;
        }

        /// <summary>선택된 무기 아이템이 기존 WeaponAttack에 공격 데이터를 공급하는지 확인합니다.</summary>
        [UnityTest]
        public IEnumerator SelectQuickSlot_WeaponItem_RequestsAttackWithMappedWeapon()
        {
            Assert.IsTrue(SelectQuickSlot(0));
            Assert.AreSame(swordWeapon, GetProperty(weaponManager, "CurrentWeapon"));

            AttachAttackRequestCounter();

            Invoke(weaponAttack, "SetAttackInput", true);
            Assert.AreEqual(1, attackRequestCount);
            Assert.IsNull(miningController.EquippedTool);

            yield return null;
        }

        /// <summary>숫자키 1과 0이 인벤토리 첫 슬롯과 열 번째 슬롯을 선택하는지 확인합니다.</summary>
        [UnityTest]
        public IEnumerator SelectQuickSlotByNumber_MapsOneAndZeroToInventoryIndexes()
        {
            Assert.IsTrue((bool)inputHandlerType.GetMethod("SelectQuickSlotByNumber")
                .Invoke(inputHandler, new object[] { 1 }));
            Assert.AreEqual(0, GetProperty(inputHandler, "SelectedQuickSlotIndex"));
            Assert.AreSame(swordWeapon, GetProperty(weaponManager, "CurrentWeapon"));

            Assert.IsTrue((bool)inputHandlerType.GetMethod("SelectQuickSlotByNumber")
                .Invoke(inputHandler, new object[] { 0 }));
            Assert.AreEqual(9, GetProperty(inputHandler, "SelectedQuickSlotIndex"));
            Assert.IsNull(GetProperty(weaponManager, "CurrentWeapon"));
            Assert.IsFalse((bool)inputHandlerType.GetMethod("SelectQuickSlotByNumber")
                .Invoke(inputHandler, new object[] { 10 }));

            yield return null;
        }

        /// <summary>퀵슬롯 이동 뒤 새 인덱스를 선택하면 같은 실제 인벤토리 아이템을 사용할 수 있는지 확인합니다.</summary>
        [UnityTest]
        public IEnumerator MoveItemToQuickSlot_SelectingNewIndexUsesMovedItem()
        {
            Assert.IsTrue(playerInventory.TryMoveSlots(0, 4));
            Assert.IsTrue(SelectQuickSlot(0));
            Assert.IsNull(GetProperty(weaponManager, "CurrentWeapon"));

            Assert.IsTrue(SelectQuickSlot(4));
            Assert.AreSame(swordWeapon, GetProperty(weaponManager, "CurrentWeapon"));

            yield return null;
        }

        /// <summary>빈 슬롯과 사용 설정이 없는 블록 아이템은 자동으로 장비를 선택하지 않는지 확인합니다.</summary>
        [UnityTest]
        public IEnumerator SelectQuickSlot_EmptyOrBlockItem_DoesNotSelectEquipment()
        {
            Assert.IsTrue(SelectQuickSlot(3));
            Assert.IsNull(GetProperty(weaponManager, "CurrentWeapon"));
            Assert.IsNull(miningController.EquippedTool);

            Assert.IsTrue(playerInventory.TryAdd(dirtItem.Id, 1));
            Assert.IsTrue(SelectQuickSlot(2));
            Assert.IsNull(GetProperty(weaponManager, "CurrentWeapon"));
            Assert.IsNull(miningController.EquippedTool);

            yield return null;
        }

        /// <summary>곡괭이 아이템이 채굴 능력과 기존 근접 공격 데이터를 함께 제공하는지 확인합니다.</summary>
        [UnityTest]
        public IEnumerator SelectQuickSlot_PickaxeItem_MinesWallAndCanRequestEnemyAttack()
        {
            var grid = new WorldGrid(3, 3, 1f, 1f);
            Assert.IsTrue(grid.TryPlaceFloor(new WorldGridCoordinate(1, 0), FloorType.Ground));
            Assert.IsTrue(grid.TryPlaceWall(new WorldGridCoordinate(1, 0), WallType.Stone, 2));
            Assert.IsTrue(miningController.Initialize(grid));
            Assert.IsTrue(SelectQuickSlot(1));
            Assert.AreSame(pickaxeWeapon, GetProperty(weaponManager, "CurrentWeapon"));
            Assert.AreSame(pickaxeTool, miningController.EquippedTool);

            Assert.IsTrue(miningController.TryMineAtWorldPosition(new Vector2(1.5f, 0.5f)));
            Assert.IsFalse(grid.TryGetWall(new WorldGridCoordinate(1, 0), out _));
            Assert.AreEqual(1, playerInventory.GetItemCount(stoneItem.Id));

            AttachAttackRequestCounter();
            Invoke(weaponAttack, "SetAttackInput", true);
            Assert.AreEqual(1, attackRequestCount);

            yield return null;
        }

        /// <summary>연타와 홀드가 같은 WeaponAttack 쿨다운으로 제한되는지 비교합니다.</summary>
        [UnityTest]
        public IEnumerator RapidClicksAndHeldInput_UseSameMaximumAttackCadence()
        {
            ((Behaviour)inputHandler).enabled = false;
            SetField(swordWeapon, "attackInterval", 0.1f);
            AttachAttackRequestCounter();

            heldInputReferenceObject = new GameObject("Held Attack Cadence Reference");
            Component referenceWeaponManager = heldInputReferenceObject.AddComponent(weaponManagerType);
            Invoke(referenceWeaponManager, "SetCurrentWeapon", swordWeapon);
            Component referenceWeaponAttack = heldInputReferenceObject.AddComponent(
                FindType("Prohect_DOD_Undergird.Player.WeaponAttack"));
            AttachAttackRequestCounter(referenceWeaponAttack, nameof(CountHeldAttackRequest));

            Invoke(weaponAttack, "SetAttackInput", true);
            Invoke(referenceWeaponAttack, "SetAttackInput", true);

            // 두 실행기가 매 프레임 같은 시간을 받게 해 입력 형태 외의 시간 오차를 없앱니다.
            for (int frame = 0; frame < 30; frame++)
            {
                Invoke(weaponAttack, "SetAttackInput", false);
                Invoke(weaponAttack, "SetAttackInput", true);
                yield return null;
            }

            Assert.That(attackRequestCount, Is.EqualTo(heldAttackRequestCount),
                "빠른 Release/Press가 홀드 반복보다 더 많은 공격을 승인하면 안 됩니다.");
        }

        /// <summary>테스트 오브젝트와 동적 생성 데이터 에셋을 정리합니다.</summary>
        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (playerObject != null) Object.Destroy(playerObject);
            if (heldInputReferenceObject != null) Object.Destroy(heldInputReferenceObject);
            if (swordItem != null) Object.Destroy(swordItem);
            if (pickaxeItem != null) Object.Destroy(pickaxeItem);
            if (dirtItem != null) Object.Destroy(dirtItem);
            if (stoneItem != null) Object.Destroy(stoneItem);
            if (swordWeapon != null) Object.Destroy(swordWeapon);
            if (pickaxeWeapon != null) Object.Destroy(pickaxeWeapon);
            if (pickaxeTool != null) Object.Destroy(pickaxeTool);
            yield return null;
        }

        /// <summary>시작 지급 설정을 통해 실제 슬롯 0과 1에 기본 무기와 곡괭이를 넣습니다.</summary>
        private static void ConfigureStartingItems(PlayerInventory inventory, InventoryItemData weapon, InventoryItemData tool)
        {
            Type startingItemType = typeof(PlayerInventory).GetNestedType(
                "StartingInventoryItem",
                BindingFlags.NonPublic);
            Array startingItems = Array.CreateInstance(startingItemType, 2);
            startingItems.SetValue(CreateStartingItem(startingItemType, weapon), 0);
            startingItems.SetValue(CreateStartingItem(startingItemType, tool), 1);
            SetField(inventory, "startingItems", startingItems);
        }

        /// <summary>리플렉션을 사용해 Unity 직렬화 전용 시작 아이템 값을 구성합니다.</summary>
        private static object CreateStartingItem(Type startingItemType, InventoryItemData itemData)
        {
            object startingItem = Activator.CreateInstance(startingItemType);
            SetField(startingItem, "itemData", itemData);
            SetField(startingItem, "amount", 1);
            return startingItem;
        }

        /// <summary>아이템 ID를 기준으로 퀵슬롯과 무기·채굴 데이터의 연결표를 설정합니다.</summary>
        private static void ConfigureQuickSlotBindings(
            Component handler,
            InventoryItemData weaponItem,
            ScriptableObject weapon,
            InventoryItemData toolItem,
            ScriptableObject toolWeapon,
            WorldMiningToolData tool)
        {
            Type bindingType = handler.GetType().GetNestedType("QuickSlotItemBinding", BindingFlags.NonPublic);
            Array bindings = Array.CreateInstance(bindingType, 2);
            bindings.SetValue(CreateBinding(bindingType, weaponItem, weapon, null), 0);
            bindings.SetValue(CreateBinding(bindingType, toolItem, toolWeapon, tool), 1);
            SetField(handler, "quickSlotItemBindings", bindings);
        }

        /// <summary>테스트용 아이템 하나의 사용 데이터 연결값을 만듭니다.</summary>
        private static object CreateBinding(
            Type bindingType,
            InventoryItemData item,
            ScriptableObject weapon,
            WorldMiningToolData tool)
        {
            object binding = Activator.CreateInstance(bindingType);
            SetField(binding, "itemData", item);
            SetField(binding, "weaponData", weapon);
            SetField(binding, "miningToolData", tool);
            return binding;
        }

        /// <summary>테스트에서 필요한 Assembly-CSharp 타입을 이름으로 찾습니다.</summary>
        private static Type FindType(string fullName)
        {
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type type = assembly.GetType(fullName);
                if (type != null)
                {
                    return type;
                }
            }

            Assert.Fail($"타입을 찾을 수 없습니다: {fullName}");
            return null;
        }

        /// <summary>테스트에서 기본 컴포넌트 타입을 직접 참조하지 않고 퀵슬롯 선택을 호출합니다.</summary>
        private bool SelectQuickSlot(int index)
        {
            return (bool)inputHandlerType.GetMethod("SelectQuickSlot").Invoke(inputHandler, new object[] { index });
        }

        /// <summary>리플렉션으로 테스트 대상의 공개 속성을 조회합니다.</summary>
        private static object GetProperty(Component target, string propertyName)
        {
            return target.GetType().GetProperty(propertyName).GetValue(target);
        }

        /// <summary>입력 처리기 속성 값을 리플렉션으로 확인합니다.</summary>
        private static object GetProperty(object target, string propertyName)
        {
            return target.GetType().GetProperty(propertyName).GetValue(target);
        }

        /// <summary>테스트에서 Unity 입력 API를 거치지 않고 컴포넌트 메서드를 호출합니다.</summary>
        private static void Invoke(Component target, string methodName, params object[] arguments)
        {
            target.GetType().GetMethod(methodName).Invoke(target, arguments);
        }

        /// <summary>WeaponAttack의 실제 이벤트 타입에 맞는 콜백을 연결해 선택 아이템 사용을 확인합니다.</summary>
        private void AttachAttackRequestCounter()
        {
            AttachAttackRequestCounter(weaponAttack, nameof(CountAttackRequest));
        }

        /// <summary>지정한 공격 실행기의 요청 이벤트를 테스트 카운터에 연결합니다.</summary>
        private void AttachAttackRequestCounter(Component source, string callbackName)
        {
            EventInfo attackEvent = source.GetType().GetEvent("OnAttackRequested");
            MethodInfo callback = GetType().GetMethod(
                callbackName,
                BindingFlags.Instance | BindingFlags.NonPublic).MakeGenericMethod(weaponDataType);
            attackEvent.AddEventHandler(source, Delegate.CreateDelegate(attackEvent.EventHandlerType, this, callback));
        }

        /// <summary>Reflection으로 만들어진 공격 이벤트 대리자의 호출 횟수를 기록합니다.</summary>
        private void CountAttackRequest<TWeapon>(TWeapon weapon)
        {
            attackRequestCount++;
        }

        /// <summary>홀드 기준 공격 실행기의 요청 횟수를 기록합니다.</summary>
        private void CountHeldAttackRequest<TWeapon>(TWeapon weapon)
        {
            heldAttackRequestCount++;
        }

        /// <summary>테스트 객체의 직렬화 전용 필드 값을 Reflection으로 지정합니다.</summary>
        private static void SetField(object target, string fieldName, object value)
        {
            FieldInfo field = target.GetType().GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field, $"필드를 찾을 수 없습니다: {fieldName}");
            field.SetValue(target, value);
        }

        /// <summary>테스트용 인벤토리 아이템 설정 에셋을 만듭니다.</summary>
        private static InventoryItemData CreateItem(
            int id,
            string itemName,
            int maxStackOverride,
            ItemCategory category = ItemCategory.Material)
        {
            InventoryItemData item = ScriptableObject.CreateInstance<InventoryItemData>();
            SetField(item, "itemId", id);
            SetField(item, "displayName", itemName);
            SetField(item, "category", category);
            SetField(item, "maxStackOverride", maxStackOverride);
            return item;
        }
    }
}
