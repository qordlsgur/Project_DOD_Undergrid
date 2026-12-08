using System;
using UnityEngine;
using Prohect_DOD_Undergird.World;
using Prohect_DOD_Undergird.DOD.World;

namespace Prohect_DOD_Undergird.Player
{
    /// <summary>플레이어 입력을 이동·선택 아이템·채굴·공격 실행기로 전달합니다.</summary>
    [RequireComponent(typeof(PlayerMovement))]
    [RequireComponent(typeof(WeaponManager))]
    [RequireComponent(typeof(WeaponAttack))]
    [RequireComponent(typeof(PlayerMiningController))]
    public sealed class PlayerInputHandler : MonoBehaviour
    {
        private const int QuickSlotCount = 10;

        private static readonly KeyCode[] topRowQuickSlotKeys =
        {
            KeyCode.Alpha1, KeyCode.Alpha2, KeyCode.Alpha3, KeyCode.Alpha4, KeyCode.Alpha5,
            KeyCode.Alpha6, KeyCode.Alpha7, KeyCode.Alpha8, KeyCode.Alpha9, KeyCode.Alpha0
        };

        private static readonly KeyCode[] keypadQuickSlotKeys =
        {
            KeyCode.Keypad1, KeyCode.Keypad2, KeyCode.Keypad3, KeyCode.Keypad4, KeyCode.Keypad5,
            KeyCode.Keypad6, KeyCode.Keypad7, KeyCode.Keypad8, KeyCode.Keypad9, KeyCode.Keypad0
        };

        [Serializable]
        private struct QuickSlotItemBinding
        {
            [SerializeField] private InventoryItemData itemData;
            [SerializeField] private WeaponData weaponData;
            [SerializeField] private WorldMiningToolData miningToolData;

            public InventoryItemData ItemData => itemData;
            public WeaponData WeaponData => weaponData;
            public WorldMiningToolData MiningToolData => miningToolData;
        }

        [Header("퀵슬롯 사용 데이터")]
        [SerializeField] private QuickSlotItemBinding[] quickSlotItemBindings = Array.Empty<QuickSlotItemBinding>();
        [SerializeField] private WeaponView heldItemView;

        private PlayerMovement movement;
        private WeaponManager weaponManager;
        private WeaponAttack weaponAttack;
        private PlayerMiningController miningController;
        [SerializeField] private PlayerBlockPlacementController blockPlacementController;
        private PlayerInventoryUI inventoryUI;
        private PlayerInventory playerInventory;
        private int selectedQuickSlotIndex;
        private bool isSubscribedToInventory;
        private bool isSubscribedToActionEvents;

        /// <summary>현재 이동 입력 방향입니다.</summary>
        public Vector2 MovementDirection { get; private set; }
        /// <summary>달리기 입력 상태입니다.</summary>
        public bool IsSprinting { get; private set; }
        /// <summary>무기 공격 실행기에 전달되는 좌클릭 유지 상태입니다.</summary>
        public bool IsAttackHeld { get; private set; }
        /// <summary>퀵바가 있으면 UI 선택을, 없으면 입력 처리기의 선택 인덱스를 반환합니다.</summary>
        public int SelectedQuickSlotIndex => inventoryUI != null
            ? inventoryUI.SelectedQuickSlotIndex
            : selectedQuickSlotIndex;

        public event Action InventoryToggleRequested;

        /// <summary>플레이어 구성 요소와 공유 인벤토리 참조를 준비합니다.</summary>
        private void Awake()
        {
            movement = GetComponent<PlayerMovement>();
            weaponManager = GetComponent<WeaponManager>();
            weaponAttack = GetComponent<WeaponAttack>();
            miningController = GetComponent<PlayerMiningController>();
            if (blockPlacementController == null)
            {
                blockPlacementController = GetComponent<PlayerBlockPlacementController>();
            }
            inventoryUI = GetComponent<PlayerInventoryUI>();
            playerInventory = GetComponent<PlayerInventory>();
            EnsureInventoryInitialized();
        }

        /// <summary>활성화 시 현재 슬롯 데이터 변경을 관찰해 장비 연결을 동기화합니다.</summary>
        private void OnEnable()
        {
            EnsureInventoryInitialized();
            SubscribeToActionEvents();
        }

        /// <summary>비활성화 시 슬롯 이벤트 구독을 해제합니다.</summary>
        private void OnDisable()
        {
            if (playerInventory != null && playerInventory.Inventory != null && isSubscribedToInventory)
            {
                playerInventory.Inventory.SlotChanged -= HandleSlotChanged;
                isSubscribedToInventory = false;
            }

            if (isSubscribedToActionEvents)
            {
                weaponAttack.OnAttackRequested -= HandleAttackRequested;
                miningController.MiningActionScheduled -= HandleMiningActionScheduled;
                miningController.MiningImpactStarting -= HandleMiningImpactStarting;
                isSubscribedToActionEvents = false;
            }
        }

        /// <summary>인벤토리 초기 지급이 끝난 뒤 기본 선택 슬롯의 사용 데이터를 연결합니다.</summary>
        private void Start()
        {
            if (inventoryUI != null)
            {
                selectedQuickSlotIndex = inventoryUI.SelectedQuickSlotIndex;
            }

            ApplySelectedQuickSlot();
        }

        /// <summary>UI 초기화 순서와 무관하게 열린 상태를 입력 차단에 전달합니다.</summary>
        internal void RegisterInventoryUI(PlayerInventoryUI source)
        {
            inventoryUI = source;
            selectedQuickSlotIndex = source != null ? source.SelectedQuickSlotIndex : selectedQuickSlotIndex;
        }

        /// <summary>퀵슬롯 인덱스를 선택하고 해당 슬롯에 현재 들어 있는 아이템을 사용 상태로 연결합니다.</summary>
        public bool SelectQuickSlot(int slotIndex)
        {
            EnsureInventoryInitialized();
            if (playerInventory == null || slotIndex < 0 || slotIndex >= QuickSlotCount ||
                !playerInventory.TryGetSlot(slotIndex, out _))
            {
                return false;
            }

            int previousIndex = SelectedQuickSlotIndex;
            if (inventoryUI != null && !inventoryUI.SelectQuickSlot(slotIndex))
            {
                return false;
            }

            selectedQuickSlotIndex = slotIndex;
            if (previousIndex != slotIndex)
            {
                weaponAttack?.CancelForEquipmentSelectionChange();
            }

            ApplySelectedQuickSlot();
            return true;
        }

        /// <summary>숫자키 1~9와 0을 인벤토리 슬롯 0~9에 대응시켜 선택합니다.</summary>
        public bool SelectQuickSlotByNumber(int keyNumber)
        {
            if (keyNumber < 0 || keyNumber > 9)
            {
                return false;
            }

            return SelectQuickSlot(keyNumber == 0 ? 9 : keyNumber - 1);
        }

        /// <summary>Tab·Escape와 이동 입력을 읽고 선택 아이템의 행동 입력을 전달합니다.</summary>
        private void Update()
        {
            bool closeInventoryWithEscape = inventoryUI != null && inventoryUI.IsOpen &&
                                            Input.GetKeyDown(KeyCode.Escape);
            if (Input.GetKeyDown(KeyCode.Tab) || closeInventoryWithEscape)
            {
                InventoryToggleRequested?.Invoke();
            }

            if (movement != null)
            {
                MovementDirection = new Vector2(
                    Input.GetAxisRaw("Horizontal"),
                    Input.GetAxisRaw("Vertical"));
                IsSprinting = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);

                if (Input.GetKeyDown(KeyCode.Space))
                {
                    movement.OnDashRequested(MovementDirection);
                }
            }

            HandleQuickSlotInput();

            // 열린 인벤토리의 클릭은 UI가 소유하므로 월드 행동으로 전파하지 않습니다.
            bool primaryActionHeld = (inventoryUI == null || !inventoryUI.IsOpen) && Input.GetMouseButton(0);
            bool isPlacementAction = blockPlacementController != null &&
                                     blockPlacementController.HandlePrimaryAction(
                                         primaryActionHeld,
                                         primaryActionHeld && Input.GetMouseButtonDown(0),
                                         Input.mousePosition);
            bool isMiningAction = !isPlacementAction && miningController != null &&
                                  miningController.HandlePrimaryAction(primaryActionHeld, Input.mousePosition);
            IsAttackHeld = primaryActionHeld && !isPlacementAction && !isMiningAction;
            weaponAttack?.SetAttackInput(IsAttackHeld);
        }

        /// <summary>숫자키와 휠을 고정 무기 목록이 아닌 실제 인벤토리 0~9번 슬롯에 전달합니다.</summary>
        private void HandleQuickSlotInput()
        {
            for (int i = 0; i < topRowQuickSlotKeys.Length; i++)
            {
                if (Input.GetKeyDown(topRowQuickSlotKeys[i]) || Input.GetKeyDown(keypadQuickSlotKeys[i]))
                {
                    SelectQuickSlotByNumber(i == QuickSlotCount - 1 ? 0 : i + 1);
                    break;
                }
            }

            float scroll = Input.mouseScrollDelta.y;
            if (scroll > 0f)
            {
                SelectQuickSlot((SelectedQuickSlotIndex + 1) % QuickSlotCount);
            }
            else if (scroll < 0f)
            {
                SelectQuickSlot((SelectedQuickSlotIndex + QuickSlotCount - 1) % QuickSlotCount);
            }
        }

        /// <summary>선택 슬롯 아이템의 사용 설정을 찾아 기존 무기·채굴 실행기에 전달합니다.</summary>
        private void ApplySelectedQuickSlot()
        {
            WeaponData selectedWeapon = null;
            WorldMiningToolData selectedTool = null;
            Sprite selectedItemSprite = null;
            InventoryItemData selectedItemData = null;
            int slotIndex = SelectedQuickSlotIndex;

            if (playerInventory != null && playerInventory.TryGetSlot(slotIndex, out InventorySlot slot) &&
                !slot.IsEmpty && playerInventory.TryGetItemData(slot.ItemId, out InventoryItemData itemData))
            {
                selectedItemData = itemData;
                selectedItemSprite = itemData.Icon;
                for (int i = 0; quickSlotItemBindings != null && i < quickSlotItemBindings.Length; i++)
                {
                    QuickSlotItemBinding binding = quickSlotItemBindings[i];
                    if (binding.ItemData == null || binding.ItemData.Id != itemData.Id)
                    {
                        continue;
                    }

                    selectedWeapon = binding.WeaponData;
                    selectedTool = binding.MiningToolData;
                    break;
                }
            }

            weaponManager?.SetCurrentWeapon(selectedWeapon);
            miningController?.SetEquippedTool(selectedTool);
            heldItemView?.SetSelectedItemSprite(selectedItemSprite);
            blockPlacementController?.SetSelectedItem(selectedItemData, slotIndex);
            miningController?.SetMiningImpactDelay(
                heldItemView != null && selectedTool != null && selectedItemSprite != null
                    ? heldItemView.MiningImpactDelay
                    : 0f);
        }

        /// <summary>기존 공격 요청 시점에 조준 방향을 고정하고 시각 전용 검 모션을 시작합니다.</summary>
        private void HandleAttackRequested(WeaponData weaponData)
        {
            if (heldItemView == null || weaponData == null)
            {
                return;
            }

            heldItemView.RefreshAim();
            heldItemView.PlayAttackMotion(heldItemView.AimDirection);
        }

        /// <summary>채굴 실행기가 알린 임팩트 시각과 같은 타이밍으로 곡괭이 모션을 시작합니다.</summary>
        private void HandleMiningActionScheduled(Vector2 targetDirection, float impactTime)
        {
            heldItemView?.PlayMiningMotion(targetDirection, impactTime);
        }

        /// <summary>월드 피해 직전에 기존 WeaponView를 정확한 곡괭이 임팩트 포즈로 고정합니다.</summary>
        private void HandleMiningImpactStarting()
        {
            heldItemView?.ApplyMiningImpactPose();
        }

        /// <summary>전투·채굴 실행기의 요청 이벤트를 한 번만 구독합니다.</summary>
        private void SubscribeToActionEvents()
        {
            if (isSubscribedToActionEvents || weaponAttack == null || miningController == null)
            {
                return;
            }

            weaponAttack.OnAttackRequested += HandleAttackRequested;
            miningController.MiningActionScheduled += HandleMiningActionScheduled;
            miningController.MiningImpactStarting += HandleMiningImpactStarting;
            isSubscribedToActionEvents = true;
        }

        /// <summary>선택된 슬롯 내용이 이동·소비되면 해당 아이템의 능력을 다시 연결합니다.</summary>
        private void HandleSlotChanged(int index, InventorySlot slot)
        {
            if (index != SelectedQuickSlotIndex)
            {
                return;
            }

            weaponAttack?.CancelForEquipmentSelectionChange();
            ApplySelectedQuickSlot();
        }

        /// <summary>인벤토리를 준비하고 슬롯 이벤트를 중복 없이 구독합니다.</summary>
        private void EnsureInventoryInitialized()
        {
            if (playerInventory == null)
            {
                playerInventory = GetComponent<PlayerInventory>();
            }

            if (playerInventory != null && !playerInventory.IsInitialized)
            {
                playerInventory.Initialize();
            }

            if (playerInventory == null || playerInventory.Inventory == null || isSubscribedToInventory)
            {
                return;
            }

            playerInventory.Inventory.SlotChanged += HandleSlotChanged;
            isSubscribedToInventory = true;
        }
    }
}
