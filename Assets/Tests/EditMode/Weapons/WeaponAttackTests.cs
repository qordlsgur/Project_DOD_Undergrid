using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace Prohect_DOD_Undergird.Player.Tests
{
    /// <summary>공격 입력과 무기별 반복 주기를 검증합니다.</summary>
    public class WeaponAttackTests
    {
        private GameObject playerObject;
        private WeaponManager weaponManager;
        private WeaponAttack weaponAttack;
        private WeaponData firstWeapon;
        private WeaponData secondWeapon;
        /// <summary>각 테스트가 독립적으로 실행되도록 필요한 데이터와 객체를 준비합니다.</summary>

        [SetUp]
        public void SetUp()
        {
            playerObject = new GameObject("WeaponAttackTestPlayer");
            weaponManager = playerObject.AddComponent<WeaponManager>();
            weaponAttack = playerObject.AddComponent<WeaponAttack>();
            firstWeapon = ScriptableObject.CreateInstance<WeaponData>();
            secondWeapon = ScriptableObject.CreateInstance<WeaponData>();

            weaponManager.SetCurrentWeapon(firstWeapon);

            Assert.That(weaponManager.CurrentWeapon, Is.SameAs(firstWeapon));

            // EditMode 수명 주기 콜백이 지연되어도 공개 입력 경로에서 참조와 이벤트를 초기화합니다.
            weaponAttack.SetAttackInput(false);
            FieldInfo weaponManagerField = typeof(WeaponAttack).GetField(
                "weaponManager",
                BindingFlags.Instance | BindingFlags.NonPublic);

            Assert.That(weaponManagerField, Is.Not.Null);
            Assert.That(weaponManagerField.GetValue(weaponAttack), Is.SameAs(weaponManager));
        }
        /// <summary>테스트에서 생성한 객체와 임시 상태를 정리합니다.</summary>

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(playerObject);
            Object.DestroyImmediate(firstWeapon);
            Object.DestroyImmediate(secondWeapon);
        }
        /// <summary>테스트 대상에 필요한 설정값을 지정합니다.</summary>

        [Test]
        public void SetAttackInput_PressedWithWeapon_RequestsAttackImmediately()
        {
            weaponManager.SetCurrentWeapon(firstWeapon);
            int attackCount = 0;
            weaponAttack.OnAttackRequested += weapon => attackCount++;

            weaponAttack.SetAttackInput(true);

            Assert.That(attackCount, Is.EqualTo(1));
        }
        /// <summary>이 테스트는 <c>UpdateAttackCycle_HeldInput_RequestsAttackAtWeaponInterval</c> 시나리오의 기대 동작을 검증합니다.</summary>

        [Test]
        public void UpdateAttackCycle_HeldInput_RequestsAttackAtWeaponInterval()
        {
            weaponManager.SetCurrentWeapon(firstWeapon);
            int attackCount = 0;
            weaponAttack.OnAttackRequested += weapon => attackCount++;
            weaponAttack.SetAttackInput(true);
            float firstRepeatTime = Time.time + firstWeapon.AttackInterval;

            InvokeAttackCycle(firstRepeatTime - 0.001f);
            Assert.That(attackCount, Is.EqualTo(1));

            InvokeAttackCycle(firstRepeatTime);
            Assert.That(attackCount, Is.EqualTo(2));

            InvokeAttackCycle(firstRepeatTime + firstWeapon.AttackInterval);
            Assert.That(attackCount, Is.EqualTo(3));
        }
        /// <summary>테스트 대상에 필요한 설정값을 지정합니다.</summary>

        [Test]
        public void SetAttackInput_Released_StopsRepeatingAttacks()
        {
            weaponManager.SetCurrentWeapon(firstWeapon);
            int attackCount = 0;
            weaponAttack.OnAttackRequested += weapon => attackCount++;
            weaponAttack.SetAttackInput(true);
            weaponAttack.SetAttackInput(false);

            InvokeAttackCycle(Time.time + firstWeapon.AttackInterval * 2f);

            Assert.That(attackCount, Is.EqualTo(1));
        }

        /// <summary>짧은 연타와 버튼 해제가 공격 쿨다운을 초기화하지 않는지 확인합니다.</summary>
        [Test]
        public void RapidPressesAndRelease_DoNotBypassAttackCooldown()
        {
            SetField(firstWeapon, "attackInterval", 0.5f);
            weaponManager.SetCurrentWeapon(firstWeapon);
            int attackCount = 0;
            WeaponData lastAttackedWeapon = null;
            weaponAttack.OnAttackRequested += weapon =>
            {
                attackCount++;
                lastAttackedWeapon = weapon;
            };

            weaponAttack.SetAttackInput(true);
            weaponAttack.SetAttackInput(false);
            weaponAttack.SetAttackInput(true);
            weaponAttack.SetAttackInput(false);
            weaponAttack.SetAttackInput(true);

            Assert.That(attackCount, Is.EqualTo(1), "쿨다운 중 반복 입력은 새 공격을 승인하면 안 됩니다.");

            float cooldownEnd = GetField<float>(weaponAttack, "nextAttackTime");
            InvokeAttackCycle(cooldownEnd - 0.001f);
            Assert.That(attackCount, Is.EqualTo(1));

            InvokeAttackCycle(cooldownEnd);
            Assert.That(attackCount, Is.EqualTo(2), "기존 간격이 지난 뒤 공격은 다시 가능해야 합니다.");
            Assert.That(lastAttackedWeapon, Is.SameAs(firstWeapon));
        }
        /// <summary>이 테스트는 <c>WeaponChangedWhileHeld_CancelsUntilReleaseAndPreservesCooldown</c> 시나리오의 기대 동작을 검증합니다.</summary>

        [Test]
        public void WeaponChangedWhileHeld_CancelsUntilReleaseAndPreservesCooldown()
        {
            SetField(firstWeapon, "attackInterval", 0.5f);
            weaponManager.SetCurrentWeapon(firstWeapon);
            int attackCount = 0;
            WeaponData lastAttackedWeapon = null;
            weaponAttack.OnAttackRequested += weapon =>
            {
                attackCount++;
                lastAttackedWeapon = weapon;
            };
            weaponAttack.SetAttackInput(true);

            weaponManager.SetCurrentWeapon(secondWeapon);
            weaponAttack.SetAttackInput(true);
            InvokeAttackCycle(Time.time + firstWeapon.AttackInterval * 2f);
            Assert.That(attackCount, Is.EqualTo(1));

            weaponAttack.SetAttackInput(false);
            weaponAttack.SetAttackInput(true);

            Assert.That(attackCount, Is.EqualTo(1), "무기 변경과 재입력으로 기존 쿨다운을 건너뛰면 안 됩니다.");

            float cooldownEnd = GetField<float>(weaponAttack, "nextAttackTime");
            InvokeAttackCycle(cooldownEnd);
            Assert.That(attackCount, Is.EqualTo(2));
            Assert.That(lastAttackedWeapon, Is.SameAs(secondWeapon));
        }

        /// <summary>활성 공격 중 새 요청이 시각 모션의 시작 시각과 방향을 덮어쓰지 않는지 확인합니다.</summary>
        [Test]
        public void AttackMotion_SecondRequestDoesNotRestartActiveMotion()
        {
            GameObject viewObject = new GameObject("WeaponViewMotionTest");
            Texture2D texture = new Texture2D(1, 1);
            texture.SetPixel(0, 0, Color.white);
            texture.Apply();
            Sprite sprite = Sprite.Create(
                texture,
                new Rect(0f, 0f, 1f, 1f),
                new Vector2(0.5f, 0.5f),
                1f);

            try
            {
                viewObject.AddComponent<SpriteRenderer>();
                WeaponView weaponView = viewObject.AddComponent<WeaponView>();
                weaponView.SetSelectedItemSprite(sprite);
                weaponView.PlayAttackMotion(Vector2.right);
                float firstMotionStart = GetField<float>(weaponView, "motionStartTime");
                Vector2 firstMotionDirection = GetField<Vector2>(weaponView, "motionAimDirection");

                weaponView.PlayAttackMotion(Vector2.up);

                Assert.That(GetField<float>(weaponView, "motionStartTime"), Is.EqualTo(firstMotionStart));
                Assert.That(GetField<Vector2>(weaponView, "motionAimDirection"), Is.EqualTo(firstMotionDirection));
            }
            finally
            {
                Object.DestroyImmediate(viewObject);
                Object.DestroyImmediate(sprite);
                Object.DestroyImmediate(texture);
            }
        }
        /// <summary>테스트 대상에 필요한 설정값을 지정합니다.</summary>

        [Test]
        public void SetAttackInput_PressedWithoutWeapon_DoesNotRequestAttack()
        {
            weaponManager.SetCurrentWeapon(null);
            int attackCount = 0;
            weaponAttack.OnAttackRequested += weapon => attackCount++;

            weaponAttack.SetAttackInput(true);
            InvokeAttackCycle(Time.time + 1f);

            Assert.That(attackCount, Is.Zero);
        }
        /// <summary>이 테스트는 <c>InvokeAttackCycle</c> 시나리오의 기대 동작을 검증합니다.</summary>

        private void InvokeAttackCycle(float currentTime)
        {
            // Reflection으로 비공개 주기 메서드에 고정 시간을 전달해 대기 없이 공격 간격을 검증합니다.
            MethodInfo updateAttackCycle = typeof(WeaponAttack).GetMethod(
                "UpdateAttackCycle",
                BindingFlags.Instance | BindingFlags.NonPublic);

            Assert.That(updateAttackCycle, Is.Not.Null);
            updateAttackCycle.Invoke(weaponAttack, new object[] { currentTime });
        }

        /// <summary>테스트에서 쿨다운 기준 시각과 모션 상태를 확인합니다.</summary>
        private static T GetField<T>(object target, string fieldName)
        {
            FieldInfo field = target.GetType().GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);

            Assert.That(field, Is.Not.Null);
            return (T)field.GetValue(target);
        }

        /// <summary>테스트에서 무기 간격을 데이터에 지정합니다.</summary>
        private static void SetField<T>(object target, string fieldName, T value)
        {
            FieldInfo field = target.GetType().GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);

            Assert.That(field, Is.Not.Null);
            field.SetValue(target, value);
        }
    }
}
