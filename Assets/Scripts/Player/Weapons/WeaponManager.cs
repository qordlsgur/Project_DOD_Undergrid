using System;
using UnityEngine;

namespace Prohect_DOD_Undergird.Player
{
    /// <summary>선택된 인벤토리 아이템이 제공하는 현재 무기만 공격 시스템에 전달합니다.</summary>
    public sealed class WeaponManager : MonoBehaviour
    {
        private WeaponData currentWeapon;

        /// <summary>현재 선택 아이템에 연결된 무기 데이터입니다.</summary>
        public WeaponData CurrentWeapon => currentWeapon;

        /// <summary>현재 무기 데이터가 달라질 때 공격 취소와 표시 갱신을 위해 알립니다.</summary>
        public event Action<WeaponData, WeaponData> OnWeaponChanged;

        /// <summary>인벤토리 선택 처리기가 선택 슬롯의 아이템에 해당하는 무기를 연결합니다.</summary>
        public void SetCurrentWeapon(WeaponData weaponData)
        {
            if (currentWeapon == weaponData)
            {
                return;
            }

            WeaponData previousWeapon = currentWeapon;
            currentWeapon = weaponData;
            OnWeaponChanged?.Invoke(previousWeapon, currentWeapon);
        }
    }
}
