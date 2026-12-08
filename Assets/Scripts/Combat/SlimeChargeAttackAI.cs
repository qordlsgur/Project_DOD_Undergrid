using UnityEngine;

namespace Prohect_DOD_Undergird.Combat
{
    /// <summary>
    /// Slime의 준비, 방향 고정 돌진, 최초 접촉 피해와 공격 대기시간을 관리합니다.
    /// 이동 속도 적용은 EnemyChaseAI에 요청해 Rigidbody2D 제어자를 하나로 유지합니다.
    /// </summary>
    [RequireComponent(typeof(EnemyCombatInitializer))]
    [RequireComponent(typeof(EnemyChaseAI))]
    public class SlimeChargeAttackAI : MonoBehaviour
    {
        /// <summary>Slime 돌진 준비, 이동, 복귀, 대기 단계를 나타냅니다.</summary>
        private enum ChargeState
        {
            Ready,
            Preparing,
            Charging,
            Returning,
            ReturnWait,
            Cooldown
        }

        private const float ReturnWaitDuration = 1f;

        private EnemyData enemyData;
        private EnemyChaseAI chaseAI;
        private CombatReceiver playerReceiver;
        private ChargeState currentState;
        private float stateEndTime;
        private float nextAttackTime;
        private Vector2 returnPosition;
        private bool hasReturnPosition;
        private bool hasHitPlayerThisCharge;
        /// <summary>필요한 컴포넌트 참조를 가져오고 초기 상태를 준비합니다.</summary>

        private void Awake()
        {
            EnemyCombatInitializer initializer = GetComponent<EnemyCombatInitializer>();
            enemyData = initializer != null ? initializer.Data : null;
            chaseAI = GetComponent<EnemyChaseAI>();
        }

        /// <summary>
        /// 스포너가 공유 플레이어 전투 수신기를 전달합니다.
        /// </summary>
        public void SetPlayerTarget(CombatReceiver target)
        {
            playerReceiver = target;
        }
        /// <summary>현재 입력을 읽고 동작 상태를 갱신합니다.</summary>

        private void Update()
        {
            if (enemyData == null || chaseAI == null || playerReceiver == null)
            {
                CancelCharge();
                return;
            }

            if (playerReceiver.IsDead)
            {
                CancelCharge();
                return;
            }

            switch (currentState)
            {
                case ChargeState.Ready:
                    TryBeginPreparation();
                    break;
                case ChargeState.Preparing:
                    UpdatePreparation();
                    break;
                case ChargeState.Charging:
                    UpdateCharge();
                    break;
                case ChargeState.Returning:
                    UpdateReturn();
                    break;
                case ChargeState.ReturnWait:
                    UpdateReturnWait();
                    break;
                case ChargeState.Cooldown:
                    UpdateCooldown();
                    break;
            }
        }
        /// <summary>준비 처리를 시도하고 성공 여부를 반환합니다.</summary>

        private void TryBeginPreparation()
        {
            if (!IsPlayerInAttackRange())
            {
                return;
            }

            currentState = ChargeState.Preparing;
            stateEndTime = Time.time + Mathf.Max(0f, enemyData.ChargePreparationTime);
        }
        /// <summary>준비 상태를 최신 데이터에 맞게 갱신합니다.</summary>

        private void UpdatePreparation()
        {
            if (!IsPlayerInAttackRange())
            {
                currentState = ChargeState.Ready;
                return;
            }

            if (Time.time < stateEndTime)
            {
                return;
            }

            Vector2 direction = (Vector2)playerReceiver.transform.position - (Vector2)transform.position;
            if (!chaseAI.BeginChargeMovement(direction, enemyData.ChargeSpeed))
            {
                currentState = ChargeState.Ready;
                return;
            }

            // 첫 돌진을 실제로 시작할 때만 인스턴스별 복귀 기준점을 기록합니다.
            // 이후 반복 공격은 매번 복귀 위치를 덮어쓰지 않고 이 기준점을 재사용합니다.
            if (!hasReturnPosition)
            {
                returnPosition = transform.position;
                hasReturnPosition = true;
            }

            hasHitPlayerThisCharge = false;
            currentState = ChargeState.Charging;
            stateEndTime = Time.time + Mathf.Max(0.01f, enemyData.ChargeDuration);
        }
        /// <summary>돌진 준비·이동·복귀 상태의 시간 경과와 전이를 처리합니다.</summary>

        private void UpdateCharge()
        {
            if (Time.time < stateEndTime)
            {
                return;
            }

            FinishCharge();
        }
        /// <summary>복귀 상태를 최신 데이터에 맞게 갱신합니다.</summary>

        private void UpdateReturn()
        {
            if (!chaseAI.HasReachedReturnPosition)
            {
                return;
            }

            currentState = ChargeState.ReturnWait;
            stateEndTime = Time.time + ReturnWaitDuration;
        }
        /// <summary>복귀 대기 상태를 최신 데이터에 맞게 갱신합니다.</summary>

        private void UpdateReturnWait()
        {
            if (Time.time < stateEndTime)
            {
                return;
            }

            chaseAI.EndReturnMovement();
            if (Time.time >= nextAttackTime)
            {
                currentState = ChargeState.Ready;
                return;
            }

            currentState = ChargeState.Cooldown;
            stateEndTime = nextAttackTime;
        }
        /// <summary>대기 시간 상태를 최신 데이터에 맞게 갱신합니다.</summary>

        private void UpdateCooldown()
        {
            if (Time.time >= stateEndTime)
            {
                currentState = ChargeState.Ready;
            }
        }
        /// <summary>플레이어가 유효하고 돌진 공격 범위 안에 있는지 검사합니다.</summary>

        private bool IsPlayerInAttackRange()
        {
            float attackRange = Mathf.Max(0f, enemyData.AttackRange);
            Vector2 toPlayer = (Vector2)playerReceiver.transform.position - (Vector2)transform.position;
            return toPlayer.sqrMagnitude <= attackRange * attackRange;
        }
        /// <summary>물리 충돌이 처음 발생한 대상과 현재 동작 상태를 확인합니다.</summary>

        private void OnCollisionEnter2D(Collision2D collision)
        {
            HandlePlayerCollision(collision);
        }
        /// <summary>접촉 중인 플레이어가 돌진 목표인지 확인해 최초 적중을 처리합니다.</summary>

        private void OnCollisionStay2D(Collision2D collision)
        {
            HandlePlayerCollision(collision);
        }

        /// <summary>
        /// 접촉이 돌진 시작 전에 이미 이루어졌더라도 현재 돌진에서의 최초 접촉을 놓치지 않습니다.
        /// Enter와 Stay가 같은 물리 프레임에 모두 불려도 내부 적중 상태가 한 번만 처리합니다.
        /// </summary>
        private void HandlePlayerCollision(Collision2D collision)
        {
            if (currentState != ChargeState.Charging || hasHitPlayerThisCharge || playerReceiver == null ||
                playerReceiver.IsDead)
            {
                return;
            }

            CombatReceiver hitReceiver = collision.collider.GetComponentInParent<CombatReceiver>();
            if (hitReceiver != playerReceiver)
            {
                return;
            }

            // 같은 돌진에서 콜백이 반복되거나 여러 Collider에 닿아도 피해는 한 번만 전달합니다.
            hasHitPlayerThisCharge = true;
            playerReceiver.ReceiveDamage(enemyData.AttackPower);
            FinishCharge();
        }
        /// <summary>돌진 상태를 끝내고 추적 AI에 이동 우선권을 반환합니다.</summary>

        private void FinishCharge()
        {
            chaseAI.BeginReturnMovement(returnPosition);
            currentState = ChargeState.Returning;
            nextAttackTime = Time.time + Mathf.Max(0.01f, enemyData.AttackInterval);
        }
        /// <summary>돌진을 취소하고 이동 상태와 타이머를 정리합니다.</summary>

        private void CancelCharge()
        {
            if (chaseAI != null)
            {
                chaseAI.EndChargeMovement();
                chaseAI.EndReturnMovement();
            }

            currentState = ChargeState.Ready;
            hasHitPlayerThisCharge = false;
        }
        /// <summary>비활성화 시 이벤트 구독을 해제해 불필요한 호출을 막습니다.</summary>

        private void OnDisable()
        {
            if (chaseAI != null)
            {
                chaseAI.EndChargeMovement();
                chaseAI.EndReturnMovement();
            }

            currentState = ChargeState.Ready;
            hasHitPlayerThisCharge = false;
        }
    }
}
