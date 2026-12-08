using System;
using UnityEngine;

namespace Prohect_DOD_Undergird.Player
{
    /// <summary>
    /// 장착 무기의 즉시 공격과 누르고 있을 때의 반복 주기를 관리합니다.
    /// </summary>
    [RequireComponent(typeof(WeaponManager))]
    public class WeaponAttack : MonoBehaviour
    {
        private WeaponManager weaponManager;
        private bool attackInputHeld;
        private bool requiresButtonRelease;
        private float nextAttackTime;
        private bool isSubscribed;

        /// <summary>
        /// 공격 실행 지점이 연결할 이벤트입니다. 공격 판정이나 피해 처리는 여기서 구현하지 않습니다.
        /// </summary>
        public event Action<WeaponData> OnAttackRequested;
        /// <summary>필요한 컴포넌트 참조를 가져오고 초기 상태를 준비합니다.</summary>

        private void Awake()
        {
            EnsureInitialized();
        }
        /// <summary>활성화 시 이벤트를 구독하고 최신 상태를 반영합니다.</summary>

        private void OnEnable()
        {
            EnsureInitialized();
        }
        /// <summary>비활성화 시 이벤트 구독을 해제해 불필요한 호출을 막습니다.</summary>

        private void OnDisable()
        {
            if (weaponManager != null && isSubscribed)
            {
                weaponManager.OnWeaponChanged -= HandleWeaponChanged;
                isSubscribed = false;
            }

            requiresButtonRelease = attackInputHeld;
        }
        /// <summary>현재 입력을 읽고 동작 상태를 갱신합니다.</summary>

        private void Update()
        {
            // Time.time은 timeScale이 반영되는 경과 시간이므로 게임 일시정지 중 공격 주기도 멈춥니다.
            UpdateAttackCycle(Time.time);
        }

        /// <summary>
        /// 입력 핸들러가 전달한 버튼 상태를 반영하고, 새 Press를 현재 공격 간격에 따라 승인합니다.
        /// </summary>
        public void SetAttackInput(bool isHeld)
        {
            EnsureInitialized();

            if (!isActiveAndEnabled)
            {
                return;
            }

            if (!isHeld)
            {
                attackInputHeld = false;
                requiresButtonRelease = false;
                return;
            }

            if (attackInputHeld)
            {
                return;
            }

            attackInputHeld = true;
            if (requiresButtonRelease)
            {
                return;
            }

            RequestAttack(Time.time);
        }

        /// <summary>퀵슬롯 아이템이 바뀌면 현재 입력을 취소하고 버튼 재입력을 기다립니다.</summary>
        public void CancelForEquipmentSelectionChange()
        {
            if (attackInputHeld)
            {
                requiresButtonRelease = true;
            }
        }
        /// <summary>공격 상태를 최신 데이터에 맞게 갱신합니다.</summary>

        private void UpdateAttackCycle(float currentTime)
        {
            EnsureInitialized();

            if (!attackInputHeld || requiresButtonRelease || weaponManager == null)
            {
                return;
            }

            RequestAttack(currentTime);
        }
        /// <summary>현재 무기의 공격 간격을 확인하고 승인된 요청만 실행 이벤트로 전달합니다.</summary>

        private void RequestAttack(float currentTime)
        {
            WeaponData currentWeapon = weaponManager != null ? weaponManager.CurrentWeapon : null;
            if (currentWeapon == null || currentTime < nextAttackTime)
            {
                return;
            }

            // Inspector 제한과 별개로 런타임 데이터도 최소 간격을 지켜 0초 반복을 방지합니다.
            nextAttackTime = currentTime + Mathf.Max(currentWeapon.AttackInterval, 0.01f);
            // 콜백 안에서 입력이 다시 전달되어도 승인된 한 주기의 요청만 처리되도록 먼저 잠급니다.
            OnAttackRequested?.Invoke(currentWeapon);
        }
        /// <summary>무기 변경 이벤트에 따라 공격을 취소하고 무기 표시를 갱신합니다.</summary>

        private void HandleWeaponChanged(WeaponData previousWeapon, WeaponData newWeapon)
        {
            CancelForEquipmentSelectionChange();
        }
        /// <summary>확인 실행에 필요한 초기 상태와 참조를 준비합니다.</summary>

        private void EnsureInitialized()
        {
            if (weaponManager == null)
            {
                weaponManager = GetComponent<WeaponManager>();
            }

            if (weaponManager == null || !isActiveAndEnabled || isSubscribed)
            {
                return;
            }

            weaponManager.OnWeaponChanged += HandleWeaponChanged;
            isSubscribed = true;
        }
    }
}
