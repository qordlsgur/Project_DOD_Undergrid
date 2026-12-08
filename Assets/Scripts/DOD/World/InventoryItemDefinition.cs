namespace Prohect_DOD_Undergird.DOD.World
{
    /// <summary>인벤토리 아이템을 장착할 수 있는 전용 부위입니다.</summary>
    public enum InventoryEquipmentSlot : byte
    {
        None = 0,
        Helmet = 1,
        Chest = 2,
        Legs = 3,
        Accessory = 4
    }

    /// <summary>
    /// 슬롯 처리에 필요한 Unity 비의존 아이템 규칙입니다.
    /// 표시 이름과 아이콘은 이 런타임 데이터에 포함하지 않습니다.
    /// </summary>
    public readonly struct InventoryItemDefinition
    {
        /// <summary>아이템을 식별하는 안정적인 ID입니다.</summary>
        public ItemId Id { get; }
        /// <summary>슬롯 하나에 보관할 수 있는 최대 수량입니다.</summary>
        public int MaxStack { get; }
        /// <summary>아이템이 장착될 수 있는 부위이며 일반 아이템은 None입니다.</summary>
        public InventoryEquipmentSlot EquipmentSlot { get; }
        /// <summary>ID와 중첩 수량이 유효하고 장착 부위 아이템이 단일 수량이면 true입니다.</summary>
        public bool IsValid => Id.IsValid && MaxStack > 0 &&
                               (EquipmentSlot == InventoryEquipmentSlot.None || MaxStack == 1);

        /// <summary>아이템 ID와 슬롯별 최대 중첩 수량을 설정합니다.</summary>
        public InventoryItemDefinition(
            ItemId id,
            int maxStack,
            InventoryEquipmentSlot equipmentSlot = InventoryEquipmentSlot.None)
        {
            Id = id;
            MaxStack = maxStack;
            EquipmentSlot = equipmentSlot;
        }
    }
}
