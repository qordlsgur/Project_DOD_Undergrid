using System.Collections;
using System;
using System.Reflection;
using NUnit.Framework;
using Prohect_DOD_Undergird.DOD.World;
using Prohect_DOD_Undergird.World;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Prohect_DOD_Undergird.World.Tests
{
    /// <summary>
    /// 인벤토리 UI의 선택, 취소, 커서 표현과 슬롯 이동 연결을 검증합니다.
    /// </summary>
    public sealed class PlayerInventoryUIPlayModeTests
    {
        private GameObject playerObject;
        private PlayerInventory playerInventory;
        private Component inventoryUI;
        private System.Type inventoryUiType;
        private InventoryItemData copperItem;
        private InventoryItemData ironItem;
        private InventoryItemData stoneItem;
        private InventoryItemData stoneWeaponItem;
        private InventoryItemData helmetItem;
        private CraftingRecipeData craftingRecipe;
        private Texture2D iconTexture;
        private Sprite iconSprite;
        /// <summary>숫자키 매핑이 첫 10개 인벤토리 슬롯을 선택하고 선택 테두리를 옮기는지 검증합니다.</summary>

        [UnityTest]
        public IEnumerator SelectQuickSlotByNumber_MapsOneThroughZeroAndAllowsEmptySlots()
        {
            CreatePlayer();

            for (int keyNumber = 1; keyNumber <= 9; keyNumber++)
            {
                Assert.IsTrue(InvokeUi<bool>("SelectQuickSlotByNumber", keyNumber));
                Assert.AreEqual(keyNumber - 1, GetSelectedQuickSlotIndex());
                Assert.AreEqual(keyNumber.ToString(), GetQuickbarText(keyNumber - 1, "Key Label"));
            }

            Assert.IsTrue(InvokeUi<bool>("SelectQuickSlotByNumber", 0));
            Assert.AreEqual(9, GetSelectedQuickSlotIndex());
            Assert.IsFalse(InvokeUi<bool>("SelectQuickSlotByNumber", 10));
            Assert.IsTrue(GetQuickbarSlot(9).GetComponent<Outline>().enabled);
            Assert.IsFalse(GetQuickbarSlot(8).GetComponent<Outline>().enabled);
            Assert.AreEqual("1", GetQuickbarText(0, "Key Label"));
            Assert.AreEqual("0", GetQuickbarText(9, "Key Label"));

            yield return null;
        }

        /// <summary>50칸 가방과 장비 칸이 분리되고 세 종류 슬롯이 공통 크기와 Sprite를 쓰는지 확인합니다.</summary>
        [UnityTest]
        public IEnumerator InventoryLayout_UsesSharedSlotSizeAndBackgroundForBagAndEquipment()
        {
            CreatePlayer();
            Assert.AreEqual(50, playerInventory.InventorySlotCount);
            Assert.AreEqual(56, playerInventory.Inventory.Capacity);
            InvokeUi("ToggleInventory");
            Canvas.ForceUpdateCanvases();
            yield return null;

            Array quickSlots = GetPrivateField<Array>(inventoryUI, "quickSlotViews");
            Array storageSlots = GetPrivateField<Array>(inventoryUI, "slotViews");
            Array equipmentSlots = GetPrivateField<Array>(inventoryUI, "equipmentSlotViews");
            Assert.AreEqual(10, quickSlots.Length);
            Assert.AreEqual(40, storageSlots.Length);
            Assert.AreEqual(6, equipmentSlots.Length);

            Sprite sharedSprite = null;
            AssertSharedSlotPresentation(quickSlots, ref sharedSprite);
            AssertSharedSlotPresentation(storageSlots, ref sharedSprite);
            AssertSharedSlotPresentation(equipmentSlots, ref sharedSprite);
            Assert.IsNotNull(sharedSprite);
        }

        /// <summary>가방 아이템이 퀵슬롯에서 보관함으로 이동해도 단일 저장 데이터가 유지되는지 확인합니다.</summary>
        [UnityTest]
        public IEnumerator MoveFromQuickbarToStorage_UpdatesBothViewsAndPreservesItemCount()
        {
            CreatePlayer();
            Assert.IsTrue(playerInventory.TryAdd(new ItemId(1001), 12));
            InvokeUi("ToggleInventory");

            Assert.IsTrue(InvokeUi<bool>("HandleSlotClick", 0));
            Assert.IsTrue(InvokeUi<bool>("HandleSlotClick", 10));

            AssertSlot(0, default, 0);
            AssertSlot(10, new ItemId(1001), 12);
            Assert.AreEqual(12, playerInventory.GetItemCount(new ItemId(1001)));
            Assert.AreEqual(string.Empty, GetQuickbarText(0, "Amount"));

            yield return null;
        }

        /// <summary>방어구 부위에 맞는 아이템만 장착되고 가방으로 다시 이동되는지 확인합니다.</summary>
        [UnityTest]
        public IEnumerator EquipmentSlots_AllowMatchingArmorAndCanUnequipToStorage()
        {
            CreatePlayer();
            Assert.IsTrue(playerInventory.TryAdd(helmetItem.Id, 1));
            Assert.IsTrue(playerInventory.TryAdd(new ItemId(1001), 4));
            InvokeUi("ToggleInventory");
            playerInventory.TryGetEquipmentSlotIndex(InventoryEquipmentSlot.Helmet, 0, out int helmetIndex);

            Assert.IsTrue(InvokeUi<bool>("HandleSlotClick", 0));
            Assert.IsTrue(InvokeUi<bool>("HandleSlotClick", helmetIndex));
            AssertSlot(helmetIndex, helmetItem.Id, 1);

            Assert.IsTrue(InvokeUi<bool>("HandleSlotClick", 1));
            Assert.IsFalse(InvokeUi<bool>("HandleSlotClick", helmetIndex));
            Assert.AreEqual(1, GetSelectedSlotIndex());
            InvokeUi("CancelItemSelection");

            Assert.IsTrue(InvokeUi<bool>("HandleSlotClick", helmetIndex));
            Assert.IsTrue(InvokeUi<bool>("HandleSlotClick", 10));
            AssertSlot(10, helmetItem.Id, 1);
            AssertSlot(helmetIndex, default, 0);

            yield return null;
        }

        private static void AssertSharedSlotPresentation(Array slotViews, ref Sprite sharedSprite)
        {
            for (int i = 0; i < slotViews.Length; i++)
            {
                object slotView = slotViews.GetValue(i);
                Type viewType = slotView.GetType();
                RectTransform rectTransform = (RectTransform)viewType
                    .GetField("rectTransform", BindingFlags.Instance | BindingFlags.Public)
                    .GetValue(slotView);
                Image background = (Image)viewType
                    .GetField("background", BindingFlags.Instance | BindingFlags.Public)
                    .GetValue(slotView);
                Assert.AreEqual(new Vector2(48f, 48f), rectTransform.rect.size);
                if (sharedSprite == null)
                {
                    sharedSprite = background.sprite;
                }
                else
                {
                    Assert.AreSame(sharedSprite, background.sprite);
                }
            }
        }

        /// <summary>닫힌 인벤토리에서도 아이템 추가·이동·제작 결과가 동일 슬롯 퀵바에 반영되는지 검증합니다.</summary>
        [UnityTest]
        public IEnumerator Quickbar_RemainsVisibleAndRefreshesAfterAddMoveAndCraft()
        {
            CreatePlayer();
            Assert.IsTrue(playerInventory.TryAdd(new ItemId(1001), 14));
            Assert.IsTrue(playerInventory.TryAdd(new ItemId(1004), 12));

            Assert.IsFalse(GetPrivateField<GameObject>(inventoryUI, "inventoryPanel").activeSelf);
            Assert.IsTrue(GetPrivateField<RectTransform>(inventoryUI, "quickbarTransform").gameObject.activeSelf);
            Assert.AreEqual("14", GetQuickbarText(0, "Amount"));
            Assert.AreEqual("12", GetQuickbarText(1, "Amount"));
            Assert.AreSame(iconSprite, GetQuickbarIcon(0).sprite);

            Assert.IsTrue(playerInventory.TryMoveSlots(1, 2));
            Assert.AreEqual(string.Empty, GetQuickbarText(1, "Amount"));
            Assert.AreEqual("12", GetQuickbarText(2, "Amount"));

            Assert.IsTrue(playerInventory.TryCraft(
                new[] { new ItemId(1004) },
                new[] { 10 },
                new ItemId(1005),
                1));
            Assert.AreEqual("1", GetQuickbarText(1, "Amount"));
            Assert.AreEqual("2", GetQuickbarText(2, "Amount"));
            Assert.AreEqual(14, playerInventory.GetItemCount(new ItemId(1001)));
            Assert.AreEqual(2, playerInventory.GetItemCount(new ItemId(1004)));
            Assert.AreEqual(1, playerInventory.GetItemCount(new ItemId(1005)));

            yield return null;
        }

        /// <summary>이 테스트는 <c>SelectingSlot_HidesSourceAndSecondClickMovesItemToEmptySlot</c> 시나리오의 기대 동작을 검증합니다.</summary>

        [UnityTest]
        public IEnumerator SelectingSlot_HidesSourceAndSecondClickMovesItemToEmptySlot()
        {
            CreatePlayer();
            Assert.IsTrue(playerInventory.TryAdd(new ItemId(1001), 12));
            InvokeUi("ToggleInventory");
            Canvas.ForceUpdateCanvases();

            Assert.IsTrue(InvokeUi<bool>("HandleSlotClick", 0));
            Assert.AreEqual(0, GetSelectedSlotIndex());
            Assert.IsFalse(GetSlotIcon(0).gameObject.activeSelf);
            Assert.IsFalse(GetSlotIcon(0).enabled);
            Assert.AreEqual(new Color(0.12f, 0.13f, 0.16f, 1f), GetSlotBackground(0).color);
            Assert.IsFalse(GetPrivateField<Image>(inventoryUI, "carriedItemIcon").raycastTarget);
            Assert.AreSame(iconSprite, GetPrivateField<Image>(inventoryUI, "carriedItemIcon").sprite);
            Assert.AreEqual("12", GetPrivateText("carriedItemAmount"));
            Assert.IsFalse(GetPrivateField<RectTransform>(inventoryUI, "tooltipTransform").gameObject.activeSelf);
            Assert.IsFalse(GetPrivateField<RectTransform>(inventoryUI, "carriedItemTransform")
                .GetComponent<CanvasGroup>().blocksRaycasts);

            Assert.IsTrue(InvokeUi<bool>("HandleSlotClick", 1));
            Assert.AreEqual(-1, GetSelectedSlotIndex());
            Assert.IsTrue(playerInventory.TryGetSlot(0, out InventorySlot source));
            Assert.IsTrue(source.IsEmpty);
            Assert.IsTrue(playerInventory.TryGetSlot(1, out InventorySlot target));
            Assert.AreEqual(new ItemId(1001), target.ItemId);
            Assert.AreEqual(12, target.Amount);
            Assert.AreEqual(12, playerInventory.GetItemCount(new ItemId(1001)));
            Assert.IsFalse(GetSlotIcon(0).gameObject.activeSelf);
            Assert.IsTrue(GetSlotIcon(1).enabled);
            Assert.IsTrue(GetSlotIcon(1).gameObject.activeSelf);
            Assert.IsFalse(GetPrivateField<RectTransform>(inventoryUI, "carriedItemTransform").gameObject.activeSelf);

            yield return null;
        }
        /// <summary>이 테스트는 <c>ClickingDifferentItemSlot_SwapsStacksAndPreservesTotals</c> 시나리오의 기대 동작을 검증합니다.</summary>

        [UnityTest]
        public IEnumerator ClickingDifferentItemSlot_SwapsStacksAndPreservesTotals()
        {
            CreatePlayer();
            Assert.IsTrue(playerInventory.TryAdd(new ItemId(1001), 12));
            Assert.IsTrue(playerInventory.TryAdd(new ItemId(1002), 7));
            InvokeUi("ToggleInventory");

            Assert.IsTrue(InvokeUi<bool>("HandleSlotClick", 0));
            Assert.IsTrue(InvokeUi<bool>("HandleSlotClick", 1));

            AssertSlot(0, new ItemId(1002), 7);
            AssertSlot(1, new ItemId(1001), 12);
            Assert.AreEqual(12, playerInventory.GetItemCount(new ItemId(1001)));
            Assert.AreEqual(7, playerInventory.GetItemCount(new ItemId(1002)));
            yield return null;
        }
        /// <summary>이 테스트는 <c>ClickingSameItemSlot_MergesToMaximumAndKeepsRemainder</c> 시나리오의 기대 동작을 검증합니다.</summary>

        [UnityTest]
        public IEnumerator ClickingSameItemSlot_MergesToMaximumAndKeepsRemainder()
        {
            CreatePlayer(copperMaxStack: 10);
            Assert.IsTrue(playerInventory.TryAdd(new ItemId(1001), 15));
            Assert.IsTrue(playerInventory.TryRemove(new ItemId(1001), 2));
            InvokeUi("ToggleInventory");

            AssertSlot(0, new ItemId(1001), 8);
            AssertSlot(1, new ItemId(1001), 5);
            Assert.IsTrue(InvokeUi<bool>("HandleSlotClick", 0));
            Assert.IsTrue(InvokeUi<bool>("HandleSlotClick", 1));

            AssertSlot(0, new ItemId(1001), 3);
            AssertSlot(1, new ItemId(1001), 10);
            Assert.AreEqual(13, playerInventory.GetItemCount(new ItemId(1001)));
            yield return null;
        }
        /// <summary>이 테스트는 <c>ClickingSelectedSlot_CancelsSelectionAndKeepsOriginalData</c> 시나리오의 기대 동작을 검증합니다.</summary>

        [UnityTest]
        public IEnumerator ClickingSelectedSlot_CancelsSelectionAndKeepsOriginalData()
        {
            CreatePlayer();
            Assert.IsTrue(playerInventory.TryAdd(new ItemId(1001), 8));
            InvokeUi("ToggleInventory");

            Assert.IsTrue(InvokeUi<bool>("HandleSlotClick", 0));
            Assert.IsTrue(InvokeUi<bool>("HandleSlotClick", 0));

            Assert.AreEqual(-1, GetSelectedSlotIndex());
            Assert.IsTrue(playerInventory.TryGetSlot(0, out InventorySlot source));
            Assert.AreEqual(new ItemId(1001), source.ItemId);
            Assert.AreEqual(8, source.Amount);
            Assert.IsTrue(GetSlotIcon(0).gameObject.activeSelf);
            Assert.AreEqual(new Color(0.2f, 0.22f, 0.26f, 1f), GetSlotBackground(0).color);

            yield return null;
        }
        /// <summary>이 테스트는 <c>ClosingInventory_CancelsSelectionAndKeepsOriginalData</c> 시나리오의 기대 동작을 검증합니다.</summary>

        [UnityTest]
        public IEnumerator ClosingInventory_CancelsSelectionAndKeepsOriginalData()
        {
            CreatePlayer();
            Assert.IsTrue(playerInventory.TryAdd(new ItemId(1001), 6));
            InvokeUi("ToggleInventory");
            Assert.IsTrue(InvokeUi<bool>("HandleSlotClick", 0));

            InvokeUi("ToggleInventory");

            Assert.IsFalse(GetIsOpen());
            Assert.AreEqual(-1, GetSelectedSlotIndex());
            Assert.IsTrue(playerInventory.TryGetSlot(0, out InventorySlot source));
            Assert.AreEqual(new ItemId(1001), source.ItemId);
            Assert.AreEqual(6, source.Amount);
            Assert.IsTrue(GetSlotIcon(0).gameObject.activeSelf);
            Assert.AreEqual(new Color(0.2f, 0.22f, 0.26f, 1f), GetSlotBackground(0).color);

            yield return null;
        }
        /// <summary>이 테스트는 <c>ClickingOutsideInventory_CancelsSelectionAndKeepsOriginalData</c> 시나리오의 기대 동작을 검증합니다.</summary>

        [UnityTest]
        public IEnumerator ClickingOutsideInventory_CancelsSelectionAndKeepsOriginalData()
        {
            CreatePlayer();
            Assert.IsTrue(playerInventory.TryAdd(new ItemId(1001), 4));
            InvokeUi("ToggleInventory");
            Assert.IsTrue(InvokeUi<bool>("HandleSlotClick", 0));

            MethodInfo clickHandler = inventoryUiType.GetMethod(
                "HandleInventoryPointerClick",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(clickHandler);
            clickHandler.Invoke(inventoryUI, new object[] { Vector2.zero });

            Assert.AreEqual(-1, GetSelectedSlotIndex());
            Assert.IsTrue(playerInventory.TryGetSlot(0, out InventorySlot source));
            Assert.AreEqual(new ItemId(1001), source.ItemId);
            Assert.AreEqual(4, source.Amount);
            Assert.IsTrue(GetSlotIcon(0).gameObject.activeSelf);
            Assert.AreEqual(new Color(0.2f, 0.22f, 0.26f, 1f), GetSlotBackground(0).color);

            yield return null;
        }

        /// <summary>제작 버튼이 재료를 소비하고 결과물을 지급한 뒤 UI 가능 상태를 갱신합니다.</summary>
        [UnityTest]
        public IEnumerator CraftSelectedRecipe_ConsumesStoneAndRefreshesCraftingAvailability()
        {
            CreatePlayer(includeCraftingRecipe: true);
            InvokeUi("ToggleInventory");

            Assert.IsFalse((bool)inventoryUiType.GetProperty("CanCraftSelectedRecipe").GetValue(inventoryUI));
            Assert.IsTrue(playerInventory.TryAdd(new ItemId(1004), 10));
            Assert.IsTrue((bool)inventoryUiType.GetProperty("CanCraftSelectedRecipe").GetValue(inventoryUI));
            Assert.IsTrue(InvokeUi<bool>("CraftSelectedRecipe"));

            Assert.AreEqual(0, playerInventory.GetItemCount(new ItemId(1004)));
            Assert.AreEqual(1, playerInventory.GetItemCount(new ItemId(1005)));
            Assert.IsTrue(playerInventory.TryGetSlot(0, out InventorySlot resultSlot));
            Assert.AreEqual(new ItemId(1005), resultSlot.ItemId);
            Assert.AreEqual(1, resultSlot.Amount);
            Assert.IsFalse((bool)inventoryUiType.GetProperty("CanCraftSelectedRecipe").GetValue(inventoryUI));
            Assert.IsTrue(GetPrivateText("craftingMaterialsText").Contains("보유 0"));
            Assert.AreSame(stoneWeaponItem.Icon, GetPrivateField<Image>(inventoryUI, "craftingResultIcon").sprite);
            Assert.IsTrue(GetSlotIcon(0).gameObject.activeSelf);
            Assert.AreSame(stoneWeaponItem.Icon, GetSlotIcon(0).sprite);
            Assert.AreEqual(Color.white, GetSlotIcon(0).color);
            Assert.AreEqual("1", GetQuickbarText(0, "Amount"));

            yield return null;
        }

        /// <summary>재료 검색 필터가 활성화된 상태에서도 선택한 레시피를 제작하고 상태를 갱신합니다.</summary>
        [UnityTest]
        public IEnumerator CraftSelectedRecipe_WithMaterialFilter_ConsumesOnlyOnSuccessfulCraft()
        {
            CreatePlayer(includeCraftingRecipe: true);
            Assert.IsTrue(playerInventory.TryAdd(new ItemId(1004), 10));
            InvokeUi("ToggleInventory");
            Assert.IsTrue(InvokeUi<bool>("HandleSlotClick", 0));
            Assert.IsTrue(ClickMaterialSearchSlot());

            Assert.IsTrue(GetPrivateField<bool>(inventoryUI, "hasCraftingMaterialFilter"));
            Assert.AreEqual(10, playerInventory.GetItemCount(new ItemId(1004)));
            Assert.IsTrue((bool)inventoryUiType.GetProperty("CanCraftSelectedRecipe").GetValue(inventoryUI));
            Assert.IsTrue(InvokeUi<bool>("CraftSelectedRecipe"));

            Assert.AreEqual(0, playerInventory.GetItemCount(new ItemId(1004)));
            Assert.AreEqual(1, playerInventory.GetItemCount(new ItemId(1005)));
            Assert.IsTrue(GetPrivateField<bool>(inventoryUI, "hasCraftingMaterialFilter"));
            Assert.IsFalse((bool)inventoryUiType.GetProperty("CanCraftSelectedRecipe").GetValue(inventoryUI));

            yield return null;
        }

        /// <summary>인벤토리를 닫으면 제작 검색 조건만 초기화하고 재료 수량은 보존합니다.</summary>
        [UnityTest]
        public IEnumerator ClosingAndReopeningInventory_ClearsCraftingFilterWithoutChangingItems()
        {
            CreatePlayer(includeCraftingRecipe: true);
            Assert.IsTrue(playerInventory.TryAdd(new ItemId(1004), 10));
            InvokeUi("ToggleInventory");
            Assert.IsTrue(InvokeUi<bool>("HandleSlotClick", 0));
            Assert.IsTrue(ClickMaterialSearchSlot());

            InvokeUi("ToggleInventory");

            Assert.IsFalse(GetPrivateField<bool>(inventoryUI, "hasCraftingMaterialFilter"));
            Assert.IsFalse(GetPrivateField<Image>(inventoryUI, "materialSearchIcon").enabled);
            Assert.AreEqual(10, playerInventory.GetItemCount(new ItemId(1004)));

            InvokeUi("ToggleInventory");

            Assert.IsFalse(GetPrivateField<bool>(inventoryUI, "hasCraftingMaterialFilter"));
            Assert.IsTrue((bool)inventoryUiType.GetProperty("CanCraftSelectedRecipe").GetValue(inventoryUI));
            Assert.AreEqual(10, playerInventory.GetItemCount(new ItemId(1004)));

            yield return null;
        }

        /// <summary>검색 조건 해제 경로가 레시피 필터만 지우고 실제 아이템 수량을 유지합니다.</summary>
        [UnityTest]
        public IEnumerator ClearingCraftingFilter_DoesNotConsumeOrMoveInventoryItems()
        {
            CreatePlayer(includeCraftingRecipe: true);
            Assert.IsTrue(playerInventory.TryAdd(new ItemId(1004), 10));
            InvokeUi("ToggleInventory");
            Assert.IsTrue(InvokeUi<bool>("HandleSlotClick", 0));
            Assert.IsTrue(ClickMaterialSearchSlot());

            InvokePrivate("ClearCraftingMaterialFilter");

            Assert.IsFalse(GetPrivateField<bool>(inventoryUI, "hasCraftingMaterialFilter"));
            Assert.IsFalse(GetPrivateField<Image>(inventoryUI, "materialSearchIcon").enabled);
            Assert.AreEqual(10, playerInventory.GetItemCount(new ItemId(1004)));
            AssertSlot(0, new ItemId(1004), 10);

            yield return null;
        }
        /// <summary>테스트에서 생성한 객체와 임시 상태를 정리합니다.</summary>

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (playerObject != null) Object.Destroy(playerObject);
            if (copperItem != null) Object.Destroy(copperItem);
            if (ironItem != null) Object.Destroy(ironItem);
            if (stoneItem != null) Object.Destroy(stoneItem);
            if (stoneWeaponItem != null) Object.Destroy(stoneWeaponItem);
            if (helmetItem != null) Object.Destroy(helmetItem);
            if (craftingRecipe != null) Object.Destroy(craftingRecipe);
            if (iconSprite != null) Object.Destroy(iconSprite);
            if (iconTexture != null) Object.Destroy(iconTexture);
            yield return null;
        }
        /// <summary>테스트에서 사용할 플레이어 객체를 만들고 설정합니다.</summary>

        private void CreatePlayer(int copperMaxStack = 999, bool includeCraftingRecipe = false)
        {
            playerObject = new GameObject("Inventory UI Test Player");
            playerObject.SetActive(false);
            playerInventory = playerObject.AddComponent<PlayerInventory>();
            copperItem = CreateItem(1001, "Copper Ore", copperMaxStack);
            ironItem = CreateItem(1002, "Iron Ore");
            stoneItem = CreateItem(1004, "Stone");
            stoneWeaponItem = CreateItem(1005, "Stone Weapon", 0, ItemCategory.Weapon);
            helmetItem = CreateItem(1101, "Test Helmet", 0, ItemCategory.Armor);
            SetPrivateField(helmetItem, "equipmentSlot", InventoryEquipmentSlot.Helmet);
            iconTexture = new Texture2D(1, 1);
            iconTexture.SetPixel(0, 0, Color.white);
            iconTexture.Apply();
            iconSprite = Sprite.Create(iconTexture, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f));
            SetPrivateField(copperItem, "icon", iconSprite);
            SetPrivateField(ironItem, "icon", iconSprite);
            SetPrivateField(stoneItem, "icon", iconSprite);
            SetPrivateField(stoneWeaponItem, "icon", iconSprite);
            SetPrivateField(playerInventory, "itemDefinitions", new[]
            {
                copperItem, ironItem, stoneItem, stoneWeaponItem, helmetItem
            });
            SetPrivateField(playerInventory, "resourceBindings", new InventoryResourceBinding[0]);
            Assert.IsTrue(playerInventory.Initialize());

            inventoryUiType = System.Type.GetType(
                "Prohect_DOD_Undergird.Player.PlayerInventoryUI, Assembly-CSharp");
            Assert.IsNotNull(inventoryUiType, "PlayerInventoryUI 타입을 찾을 수 없습니다.");
            inventoryUI = playerObject.AddComponent(inventoryUiType);
            if (includeCraftingRecipe)
            {
                craftingRecipe = ScriptableObject.CreateInstance<CraftingRecipeData>();
                SetPrivateField(craftingRecipe, "resultItem", stoneWeaponItem);
                SetPrivateField(craftingRecipe, "resultAmount", 1);
                SetPrivateField(craftingRecipe, "stationType", CraftingStationType.Basic);
                SetPrivateField(craftingRecipe, "ingredients", new[]
                {
                    new CraftingIngredientData(stoneItem, 10)
                });
                SetPrivateField(inventoryUI, "craftingRecipes", new[] { craftingRecipe });
            }

            playerObject.SetActive(true);
        }
        /// <summary>테스트에서 UI 콜백을 호출해 슬롯 입력을 검증합니다.</summary>

        private void InvokeUi(string methodName)
        {
            inventoryUiType.GetMethod(methodName, BindingFlags.Instance | BindingFlags.Public)
                .Invoke(inventoryUI, null);
        }

        private T InvokeUi<T>(string methodName, params object[] arguments)
        {
            return (T)inventoryUiType.GetMethod(methodName, BindingFlags.Instance | BindingFlags.Public)
                .Invoke(inventoryUI, arguments);
        }
        /// <summary>테스트에서 확인할 선택된 슬롯 인덱스 값을 조회합니다.</summary>

        private int GetSelectedSlotIndex()
        {
            return (int)inventoryUiType.GetProperty("SelectedSlotIndex").GetValue(inventoryUI);
        }

        /// <summary>퀵슬롯 선택 표시의 현재 인벤토리 인덱스를 조회합니다.</summary>
        private int GetSelectedQuickSlotIndex()
        {
            return (int)inventoryUiType.GetProperty("SelectedQuickSlotIndex").GetValue(inventoryUI);
        }
        /// <summary>테스트에서 확인할 상태 열기 값을 조회합니다.</summary>

        private bool GetIsOpen()
        {
            return (bool)inventoryUiType.GetProperty("IsOpen").GetValue(inventoryUI);
        }
        /// <summary>테스트에서 확인할 슬롯 아이콘 값을 조회합니다.</summary>

        private Image GetSlotIcon(int slotIndex)
        {
            RectTransform canvas = GetPrivateField<Canvas>(inventoryUI, "inventoryCanvas").transform as RectTransform;
            Transform icon = slotIndex < 10
                ? canvas.Find($"Quickbar/Hotbar Slot {slotIndex + 1}/Icon") ??
                  canvas.Find($"Inventory Panel/Quickbar/Hotbar Slot {slotIndex + 1}/Icon")
                : canvas.Find($"Inventory Panel/Slot Grid/Storage Slot {slotIndex - 9}/Icon");
            Assert.IsNotNull(icon);
            return icon.GetComponent<Image>();
        }
        /// <summary>테스트에서 확인할 슬롯 값을 조회합니다.</summary>

        private Image GetSlotBackground(int slotIndex)
        {
            RectTransform canvas = GetPrivateField<Canvas>(inventoryUI, "inventoryCanvas").transform as RectTransform;
            Transform slot = slotIndex < 10
                ? canvas.Find($"Quickbar/Hotbar Slot {slotIndex + 1}") ??
                  canvas.Find($"Inventory Panel/Quickbar/Hotbar Slot {slotIndex + 1}")
                : canvas.Find($"Inventory Panel/Slot Grid/Storage Slot {slotIndex - 9}");
            Assert.IsNotNull(slot);
            return slot.GetComponent<Image>();
        }

        /// <summary>Canvas에서 지정 퀵슬롯의 GameObject를 찾아 반환합니다.</summary>
        private GameObject GetQuickbarSlot(int slotIndex)
        {
            RectTransform canvas = GetPrivateField<Canvas>(inventoryUI, "inventoryCanvas").transform as RectTransform;
            Transform slot = canvas.Find($"Quickbar/Hotbar Slot {slotIndex + 1}") ??
                             canvas.Find($"Inventory Panel/Quickbar/Hotbar Slot {slotIndex + 1}");
            Assert.IsNotNull(slot);
            return slot.gameObject;
        }

        /// <summary>퀵슬롯에 표시된 아이콘 Image를 반환합니다.</summary>
        private Image GetQuickbarIcon(int slotIndex)
        {
            Transform icon = GetQuickbarSlot(slotIndex).transform.Find("Icon");
            Assert.IsNotNull(icon);
            return icon.GetComponent<Image>();
        }

        /// <summary>TextMeshProUGUI의 실제 문자열을 타입 참조 없이 읽어 테스트 어셈블리 의존성을 유지합니다.</summary>
        private string GetQuickbarText(int slotIndex, string childName)
        {
            Transform textTransform = GetQuickbarSlot(slotIndex).transform.Find(childName);
            Assert.IsNotNull(textTransform);
            System.Type tmpType = System.Type.GetType("TMPro.TextMeshProUGUI, Unity.TextMeshPro");
            Assert.IsNotNull(tmpType, "TextMeshProUGUI 런타임 타입을 찾을 수 없습니다.");
            Component textComponent = textTransform.GetComponent(tmpType);
            Assert.IsNotNull(textComponent);
            Assert.IsNotNull(tmpType.GetProperty("font").GetValue(textComponent));
            return (string)tmpType.GetProperty("text").GetValue(textComponent);
        }

        /// <summary>PlayerInventoryUI의 TMP 필드 문자열을 리플렉션으로 읽어 UI 어셈블리 의존성을 피합니다.</summary>
        private string GetPrivateText(string fieldName)
        {
            Component component = GetPrivateField<Component>(inventoryUI, fieldName);
            System.Reflection.PropertyInfo textProperty = component.GetType().GetProperty("text");
            Assert.IsNotNull(textProperty, $"{fieldName}에 TMP text 속성이 없습니다.");
            return (string)textProperty.GetValue(component);
        }
        /// <summary>지정한 슬롯의 아이템 ID와 수량이 기대값과 일치하는지 검증합니다.</summary>

        private void AssertSlot(int index, ItemId itemId, int amount)
        {
            Assert.IsTrue(playerInventory.TryGetSlot(index, out InventorySlot slot));
            Assert.AreEqual(itemId, slot.ItemId);
            Assert.AreEqual(amount, slot.Amount);
        }
        /// <summary>테스트에서 사용할 아이템 객체를 만들고 설정합니다.</summary>

        private static InventoryItemData CreateItem(
            int id,
            string displayName,
            int maxStackOverride = 0,
            ItemCategory category = ItemCategory.Material)
        {
            InventoryItemData item = ScriptableObject.CreateInstance<InventoryItemData>();
            SetPrivateField(item, "itemId", id);
            SetPrivateField(item, "displayName", displayName);
            SetPrivateField(item, "category", category);
            SetPrivateField(item, "maxStackOverride", maxStackOverride);
            return item;
        }

        private bool ClickMaterialSearchSlot()
        {
            Canvas.ForceUpdateCanvases();
            RectTransform searchSlot = GetPrivateField<RectTransform>(inventoryUI, "materialSearchSlotTransform");
            if (searchSlot == null)
            {
                // 테스트는 호환용 UI 경로를 쓰므로 Scene View가 제공하는 검색 슬롯을 fixture에서 구성합니다.
                RectTransform craftingPanel = GetPrivateField<RectTransform>(inventoryUI, "craftingPanelTransform");
                Assert.IsNotNull(craftingPanel, "테스트 제작 패널이 생성되지 않았습니다.");
                var searchObject = new GameObject(
                    "Material Search Slot Test Fixture",
                    typeof(RectTransform),
                    typeof(Image));
                searchSlot = searchObject.GetComponent<RectTransform>();
                searchSlot.SetParent(craftingPanel, false);
                searchSlot.anchorMin = new Vector2(0.5f, 0.5f);
                searchSlot.anchorMax = new Vector2(0.5f, 0.5f);
                searchSlot.pivot = new Vector2(0.5f, 0.5f);
                searchSlot.anchoredPosition = Vector2.zero;
                searchSlot.sizeDelta = new Vector2(80f, 48f);
                SetPrivateField(inventoryUI, "materialSearchSlotTransform", searchSlot);
                SetPrivateField(inventoryUI, "materialSearchIcon", searchObject.GetComponent<Image>());
            }

            Vector2 screenPosition = RectTransformUtility.WorldToScreenPoint(null, searchSlot.position);
            return InvokePrivate<bool>("HandleCraftingPointerClick", screenPosition);
        }

        private T InvokePrivate<T>(string methodName, params object[] arguments)
        {
            MethodInfo method = inventoryUiType.GetMethod(
                methodName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(method, $"{methodName} 메서드를 찾을 수 없습니다.");
            return (T)method.Invoke(inventoryUI, arguments);
        }

        private void InvokePrivate(string methodName)
        {
            MethodInfo method = inventoryUiType.GetMethod(
                methodName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(method, $"{methodName} 메서드를 찾을 수 없습니다.");
            method.Invoke(inventoryUI, null);
        }

        private static T GetPrivateField<T>(object target, string fieldName)
        {
            FieldInfo field = target.GetType().GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field, $"{fieldName} 필드를 찾을 수 없습니다.");
            return (T)field.GetValue(target);
        }
        /// <summary>테스트 대상의 비공개 설정값을 Reflection으로 지정합니다.</summary>

        private static void SetPrivateField(object target, string fieldName, object value)
        {
            FieldInfo field = target.GetType().GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field, $"{fieldName} 필드를 찾을 수 없습니다.");
            field.SetValue(target, value);
        }
    }
}
