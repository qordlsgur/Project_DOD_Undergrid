using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Prohect_DOD_Undergird.DOD.Combat;
using Prohect_DOD_Undergird.Combat;

namespace Prohect_DOD_Undergird.Combat.Tests
{
    /// <summary>공유 Combat 및 Entity 매니저 초기화를 검증합니다.</summary>
    public class CombatBootstrapPlayModeTests
    {
        private GameObject bootstrapObject;
        /// <summary>이 테스트는 <c>Awake_CreatesSharedManagers</c> 시나리오의 기대 동작을 검증합니다.</summary>

        [UnityTest]
        public IEnumerator Awake_CreatesSharedManagers()
        {
            bootstrapObject = new GameObject("CombatBootstrapPlayModeTest");
            CombatBootstrap bootstrap = bootstrapObject.AddComponent<CombatBootstrap>();

            yield return null;

            Assert.That(bootstrap.EntityManager, Is.Not.Null);
            Assert.That(bootstrap.CombatManager, Is.Not.Null);

            FieldInfo entityManagerField = typeof(CombatManager).GetField(
                "entityManager",
                BindingFlags.Instance | BindingFlags.NonPublic);

            Assert.That(entityManagerField, Is.Not.Null);
            Assert.That(entityManagerField.GetValue(bootstrap.CombatManager), Is.SameAs(bootstrap.EntityManager));
        }
        /// <summary>테스트에서 생성한 객체와 임시 상태를 정리합니다.</summary>

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (bootstrapObject != null)
            {
                Object.Destroy(bootstrapObject);
                yield return null;
            }
        }
    }
}
