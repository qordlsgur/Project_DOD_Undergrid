using NUnit.Framework;
using UnityEngine;

namespace Prohect_DOD_Undergird.Player.Tests
{
    /// <summary>WeaponManager가 퀵슬롯 아이템에 연결된 무기 참조만 보관하는지 검증합니다.</summary>
    public sealed class WeaponManagerTests
    {
        private GameObject playerObject;
        private WeaponManager weaponManager;
        private WeaponData firstWeapon;
        private WeaponData secondWeapon;

        /// <summary>독립적인 무기 데이터와 관리 컴포넌트를 준비합니다.</summary>
        [SetUp]
        public void SetUp()
        {
            playerObject = new GameObject("WeaponManagerTestPlayer");
            weaponManager = playerObject.AddComponent<WeaponManager>();
            firstWeapon = ScriptableObject.CreateInstance<WeaponData>();
            secondWeapon = ScriptableObject.CreateInstance<WeaponData>();
        }

        /// <summary>각 테스트에서 생성한 Unity 객체를 정리합니다.</summary>
        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(playerObject);
            Object.DestroyImmediate(firstWeapon);
            Object.DestroyImmediate(secondWeapon);
        }

        /// <summary>고정 무기 슬롯이 없어 시작 시 무기가 자동 선택되지 않는지 확인합니다.</summary>
        [Test]
        public void Awake_DoesNotSelectWeaponWithoutInventoryItem()
        {
            Assert.That(weaponManager.CurrentWeapon, Is.Null);
        }

        /// <summary>선택 아이템의 실제 무기를 연결하고 참조가 바뀔 때만 이벤트를 발생시킵니다.</summary>
        [Test]
        public void SetCurrentWeapon_ChangesOnlyWhenWeaponReferenceChanges()
        {
            int changeCount = 0;
            WeaponData previous = null;
            WeaponData current = null;
            weaponManager.OnWeaponChanged += (oldWeapon, newWeapon) =>
            {
                changeCount++;
                previous = oldWeapon;
                current = newWeapon;
            };

            weaponManager.SetCurrentWeapon(firstWeapon);
            weaponManager.SetCurrentWeapon(firstWeapon);
            weaponManager.SetCurrentWeapon(secondWeapon);

            Assert.That(weaponManager.CurrentWeapon, Is.SameAs(secondWeapon));
            Assert.That(changeCount, Is.EqualTo(2));
            Assert.That(previous, Is.SameAs(firstWeapon));
            Assert.That(current, Is.SameAs(secondWeapon));
        }

        /// <summary>빈 슬롯이나 장비가 아닌 아이템 선택은 현재 무기를 해제합니다.</summary>
        [Test]
        public void SetCurrentWeapon_Null_ClearsCurrentWeapon()
        {
            weaponManager.SetCurrentWeapon(firstWeapon);
            int changeCount = 0;
            weaponManager.OnWeaponChanged += (oldWeapon, newWeapon) => changeCount++;

            weaponManager.SetCurrentWeapon(null);

            Assert.That(weaponManager.CurrentWeapon, Is.Null);
            Assert.That(changeCount, Is.EqualTo(1));
        }
    }
}
