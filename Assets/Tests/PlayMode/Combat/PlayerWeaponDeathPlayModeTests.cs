using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Prohect_DOD_Undergird.Combat;
using Prohect_DOD_Undergird.Player;

namespace Prohect_DOD_Undergird.Combat.Tests
{
    /// <summary>플레이어 사망과 무기 조준 및 공격 중단 동작을 검증합니다.</summary>
    public class PlayerWeaponDeathPlayModeTests
    {
        private GameObject bootstrapObject;
        private GameObject playerObject;
        private GameObject weaponViewObject;
        private GameObject cameraObject;
        private WeaponData weaponData;
        private Texture2D weaponTexture;
        private Sprite weaponSprite;
        private WeaponView weaponView;
        private WeaponAttack weaponAttack;
        private MeleeAttackResolver meleeAttackResolver;
        private CombatReceiver playerReceiver;
        private Behaviour miningStopTarget;
        /// <summary>이 테스트는 <c>Death_StopsWeaponAimAndHeldAttackButLivingPlayerKeepsBoth</c> 시나리오의 기대 동작을 검증합니다.</summary>

        [UnityTest]
        public IEnumerator Death_StopsWeaponAimAndHeldAttackButLivingPlayerKeepsBoth()
        {
            CombatBootstrap bootstrap = CreateBootstrap();
            yield return null;

            CreatePlayer(bootstrap);
            int attackRequestCount = 0;
            weaponTexture = new Texture2D(1, 1);
            weaponTexture.SetPixel(0, 0, Color.white);
            weaponTexture.Apply();
            weaponSprite = Sprite.Create(weaponTexture, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f), 1f);
            weaponView.SetSelectedItemSprite(weaponSprite);
            weaponAttack.OnAttackRequested += _ =>
            {
                attackRequestCount++;
                weaponView.PlayAttackMotion(Vector2.right);
            };

            weaponAttack.SetAttackInput(true);
            Assert.That(attackRequestCount, Is.EqualTo(1));
            yield return new WaitForSeconds(0.12f);

            Assert.That(attackRequestCount, Is.GreaterThan(1));
            Assert.That(weaponView.enabled, Is.True);
            Assert.That(weaponAttack.enabled, Is.True);
            Assert.That(meleeAttackResolver.enabled, Is.True);
            Assert.That(miningStopTarget.enabled, Is.True);

            yield return null;
            weaponView.transform.position = playerObject.transform.position;
            yield return new WaitForEndOfFrame();
            Vector2 spriteCenterFromGrip = (Vector2)GetField(weaponView, "spriteCenterFromGrip");
            Vector2 spriteOffset = weaponView.transform.rotation * (Vector3)spriteCenterFromGrip;
            Vector2 gripPosition = (Vector2)weaponView.transform.position - spriteOffset;
            Assert.That(
                Vector2.Distance(playerObject.transform.position, gripPosition),
                Is.EqualTo(0.5f).Within(0.01f));

            int requestsAtDeath = attackRequestCount;
            Assert.That(playerReceiver.ReceiveDamage(playerReceiver.CurrentHealth), Is.True);
            Assert.That(playerReceiver.IsDead, Is.True);
            Assert.That(weaponView.enabled, Is.False);
            Assert.That(weaponView.GetComponent<SpriteRenderer>().enabled, Is.False,
                "사망 시 진행 중인 무기 모션의 Sprite 표시도 중단되어야 합니다.");
            Assert.That(weaponAttack.enabled, Is.False);
            Assert.That(meleeAttackResolver.enabled, Is.False);
            Assert.That(miningStopTarget.enabled, Is.False,
                "사망 시 채굴 실행기도 비활성화되어 예약 타격을 중단해야 합니다.");

            Vector3 frozenWeaponPosition = new Vector3(4f, 3f, 0f);
            weaponView.transform.position = frozenWeaponPosition;
            yield return new WaitForSeconds(0.12f);

            Assert.That(attackRequestCount, Is.EqualTo(requestsAtDeath));
            Assert.That(weaponView.transform.position, Is.EqualTo(frozenWeaponPosition));
            Assert.That(playerObject == null, Is.False);
        }
        /// <summary>테스트에서 생성한 객체와 임시 상태를 정리합니다.</summary>

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (playerObject != null)
            {
                Object.Destroy(playerObject);
            }

            if (bootstrapObject != null)
            {
                Object.Destroy(bootstrapObject);
            }

            if (cameraObject != null)
            {
                Object.Destroy(cameraObject);
            }

            if (weaponData != null)
            {
                Object.Destroy(weaponData);
            }

            if (weaponSprite != null)
            {
                Object.Destroy(weaponSprite);
            }

            if (weaponTexture != null)
            {
                Object.Destroy(weaponTexture);
            }

            yield return null;
        }
        /// <summary>테스트에서 사용할 초기화기 객체를 만들고 설정합니다.</summary>

        private CombatBootstrap CreateBootstrap()
        {
            bootstrapObject = new GameObject("WeaponDeathTestBootstrap");
            return bootstrapObject.AddComponent<CombatBootstrap>();
        }
        /// <summary>테스트에서 사용할 플레이어 객체를 만들고 설정합니다.</summary>

        private void CreatePlayer(CombatBootstrap bootstrap)
        {
            cameraObject = new GameObject("WeaponDeathTestCamera");
            cameraObject.tag = "MainCamera";
            cameraObject.transform.position = new Vector3(-100f, -100f, -10f);
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 5f;

            playerObject = new GameObject("WeaponDeathTestPlayer");
            playerReceiver = playerObject.AddComponent<CombatReceiver>();
            PlayerCombatInitializer initializer = playerObject.AddComponent<PlayerCombatInitializer>();
            SetField(initializer, "combatBootstrap", bootstrap);
            Assert.That(initializer.Initialize(), Is.True);

            AudioSource inputHandler = playerObject.AddComponent<AudioSource>();
            miningStopTarget = playerObject.AddComponent<AudioSource>();
            Animator movement = playerObject.AddComponent<Animator>();

            WeaponManager weaponManager = playerObject.AddComponent<WeaponManager>();
            weaponData = ScriptableObject.CreateInstance<WeaponData>();
            SetField(weaponData, "attackInterval", 0.05f);
            weaponManager.SetCurrentWeapon(weaponData);
            weaponAttack = playerObject.AddComponent<WeaponAttack>();

            weaponViewObject = new GameObject("WeaponView");
            weaponViewObject.SetActive(false);
            weaponViewObject.transform.SetParent(playerObject.transform, false);
            weaponViewObject.AddComponent<SpriteRenderer>();
            weaponView = weaponViewObject.AddComponent<WeaponView>();
            SetField(weaponView, "weaponManager", weaponManager);
            weaponViewObject.SetActive(true);

            meleeAttackResolver = playerObject.AddComponent<MeleeAttackResolver>();
            PlayerDeathHandler deathHandler = playerObject.AddComponent<PlayerDeathHandler>();
            SetField(deathHandler, "playerInputHandler", inputHandler);
            SetField(deathHandler, "playerMovement", movement);
            SetField(deathHandler, "playerMiningController", miningStopTarget);
            SetField(deathHandler, "weaponView", weaponView);
            SetField(deathHandler, "weaponAttack", weaponAttack);
            SetField(deathHandler, "meleeAttackResolver", meleeAttackResolver);
        }
        /// <summary>테스트 대상의 비공개 설정값을 Reflection으로 지정합니다.</summary>

        private static void SetField(object target, string fieldName, object value)
        {
            FieldInfo field = target.GetType().GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);

            Assert.That(field, Is.Not.Null);
            field.SetValue(target, value);
        }

        /// <summary>테스트에서 비공개 표시 기준값을 읽습니다.</summary>
        private static object GetField(object target, string fieldName)
        {
            FieldInfo field = target.GetType().GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);

            Assert.That(field, Is.Not.Null);
            return field.GetValue(target);
        }
    }
}
