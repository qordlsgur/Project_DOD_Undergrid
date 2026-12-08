using UnityEngine;
using Prohect_DOD_Undergird.DOD.Entity;
using EntityId = Prohect_DOD_Undergird.DOD.Entity.EntityId;

namespace Prohect_DOD_Undergird.Combat
{
    /// <summary>
    /// 적 GameObject를 공유 DOD 매니저에 등록하고 CombatReceiver를 초기화합니다.
    /// </summary>
    [RequireComponent(typeof(CombatReceiver))]
    public class EnemyCombatInitializer : MonoBehaviour
    {
        [SerializeField] private EnemyData enemyData;

        private CombatBootstrap combatBootstrap;
        private CombatReceiver combatReceiver;
        private EntityId entityId = EntityId.Invalid;
        private bool isDeathSubscribed;
        private bool isDeathHandled;
        private bool isReleaseAttempted;

        /// <summary>
        /// 이 적에 발급된 EntityId를 반환합니다. 초기화 전에는 무효 ID입니다.
        /// </summary>
        public EntityId EntityId => entityId;

        /// <summary>
        /// 이 적 종류의 공통 설정 데이터를 반환합니다.
        /// </summary>
        public EnemyData Data => enemyData;
        /// <summary>필요한 컴포넌트 참조를 가져오고 초기 상태를 준비합니다.</summary>

        private void Awake()
        {
            combatReceiver = GetComponent<CombatReceiver>();
        }
        /// <summary>활성화 시 이벤트를 구독하고 최신 상태를 반영합니다.</summary>

        private void OnEnable()
        {
            SubscribeToDeath();
        }
        /// <summary>비활성화 시 이벤트 구독을 해제해 불필요한 호출을 막습니다.</summary>

        private void OnDisable()
        {
            UnsubscribeFromDeath();
        }
        /// <summary>오브젝트 종료 전에 외부 이벤트 구독을 정리합니다.</summary>

        private void OnDestroy()
        {
            UnsubscribeFromDeath();
            ReleaseDeadEntity();
        }

        /// <summary>
        /// 공유 Bootstrap에서 매니저를 받아 ID를 발급하고 최대 체력을 등록합니다.
        /// </summary>
        /// <param name="bootstrap">씬에서 공유 매니저를 보관하는 CombatBootstrap</param>
        /// <returns>초기화 성공 여부</returns>
        public bool Initialize(CombatBootstrap bootstrap)
        {
            if (entityId != EntityId.Invalid || bootstrap == null ||
                bootstrap.EntityManager == null || bootstrap.CombatManager == null ||
                enemyData == null || enemyData.MaxHealth <= 0)
            {
                return false;
            }

            if (combatReceiver == null)
            {
                combatReceiver = GetComponent<CombatReceiver>();
            }

            if (combatReceiver == null)
            {
                return false;
            }

            combatBootstrap = bootstrap;
            entityId = combatBootstrap.EntityManager.Create();
            combatReceiver.Initialize(entityId, combatBootstrap.CombatManager, enemyData.MaxHealth);
            SubscribeToDeath();
            return true;
        }
        /// <summary>사망 이벤트에 구독해 Entity 정리 처리를 연결합니다.</summary>

        private void SubscribeToDeath()
        {
            if (!isActiveAndEnabled || isDeathSubscribed || combatReceiver == null || entityId == EntityId.Invalid)
            {
                return;
            }

            combatReceiver.OnDied += HandleDeath;
            isDeathSubscribed = true;

            if (combatReceiver.IsDead)
            {
                HandleDeath();
            }
        }
        /// <summary>컴포넌트 비활성화 시 사망 이벤트 구독을 해제합니다.</summary>

        private void UnsubscribeFromDeath()
        {
            if (!isDeathSubscribed || combatReceiver == null)
            {
                return;
            }

            combatReceiver.OnDied -= HandleDeath;
            isDeathSubscribed = false;
        }
        /// <summary>사망 시 적 GameObject를 제거하고 Entity를 해제합니다.</summary>

        private void HandleDeath()
        {
            if (isDeathHandled)
            {
                return;
            }

            isDeathHandled = true;
            Destroy(gameObject);
        }
        /// <summary>사망 엔티티 런타임 상태를 정리합니다.</summary>

        private void ReleaseDeadEntity()
        {
            if (isReleaseAttempted || combatBootstrap == null || entityId == EntityId.Invalid)
            {
                return;
            }

            if (combatBootstrap.EntityManager.GetState(entityId) != EntityState.Dead)
            {
                return;
            }

            isReleaseAttempted = true;
            combatBootstrap.EntityManager.Release(entityId);
        }
    }
}
