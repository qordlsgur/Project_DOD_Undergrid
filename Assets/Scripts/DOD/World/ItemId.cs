using System;

namespace Prohect_DOD_Undergird.DOD.World
{
    /// <summary>
    /// 아이템 정의와 슬롯에서 공통으로 사용하는 명시적 정수 식별자입니다.
    /// 값 0은 비어 있는 슬롯을 나타내기 위해 유효한 아이템 ID로 사용하지 않습니다.
    /// </summary>
    public readonly struct ItemId : IEquatable<ItemId>
    {
        /// <summary>좌표와 청크 범위 값이 같은지 비교합니다.</summary>
        public int Value { get; }
        /// <summary>좌표와 청크 범위 값이 같은지 비교합니다.</summary>
        public bool IsValid => Value > 0;

        /// <summary>좌표와 청크 범위 값이 같은지 비교합니다.</summary>
        public ItemId(int value)
        {
            Value = value;
        }

        /// <summary>좌표와 청크 범위 값이 같은지 비교합니다.</summary>
        public bool Equals(ItemId other) => Value == other.Value;
        /// <summary>좌표와 청크 범위 값이 같은지 비교합니다.</summary>
        public override bool Equals(object obj) => obj is ItemId other && Equals(other);
        /// <summary>값 비교에 일관된 해시 코드를 반환합니다.</summary>
        public override int GetHashCode() => Value;
        public static bool operator ==(ItemId left, ItemId right) => left.Equals(right);
        public static bool operator !=(ItemId left, ItemId right) => !left.Equals(right);
    }
}
