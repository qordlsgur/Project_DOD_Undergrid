using UnityEngine;

namespace Prohect_DOD_Undergird.Player
{
    /// <summary>선택 아이템 표시와 시각 모션을 관리하고 공격용 조준 방향을 별도로 제공합니다.</summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class WeaponView : MonoBehaviour
    {
        private enum MotionType : byte
        {
            None,
            Attack,
            Mining
        }

        [SerializeField] private WeaponManager weaponManager;
        [SerializeField, Min(0f), Tooltip("플레이어 중심에서 아이템 손잡이 기준점까지의 기본 거리입니다.")]
        private float weaponDistance = 0.5f;
        [SerializeField, Tooltip("조준 방향과 그 수직 방향을 기준으로 적용하는 손잡이 위치 오프셋입니다.")]
        private Vector2 itemPositionOffset;
        [SerializeField, Tooltip("아이콘 표시 회전 보정입니다. 공격 조준 방향에는 반영하지 않습니다.")]
        private float itemRotationOffsetDegrees;
        [SerializeField, Tooltip("플레이어 Transform 크기를 고려한 아이템 Sprite의 로컬 표시 크기입니다.")]
        private Vector2 itemVisualScale = new Vector2(0.2f, 0.2f);
        [SerializeField, Tooltip("손잡이 기준점에서 Sprite 중심까지의 아이템 로컬 오프셋입니다.")]
        private Vector2 spriteCenterFromGrip = new Vector2(0.25f, 0f);

        [Header("공격 모션")]
        [SerializeField, Min(0f)] private float attackPrepareDuration = 0.08f;
        [SerializeField, Min(0.01f)] private float attackSwingDuration = 0.14f;
        [SerializeField, Min(0f)] private float attackRecoveryDuration = 0.12f;
        [SerializeField, Range(0f, 180f)] private float attackSwingAngle = 120f;

        [Header("채굴 모션")]
        [SerializeField, Min(0f)] private float miningPullbackDuration = 0.08f;
        [SerializeField, Min(0.01f)] private float miningThrustDuration = 0.08f;
        [SerializeField, Min(0f)] private float miningRecoveryDuration = 0.12f;
        [SerializeField, Min(0f)] private float miningPullbackDistance = 0.12f;
        [SerializeField, Min(0f)] private float miningThrustDistance = 0.2f;
        [SerializeField] private Camera aimCamera;

        private SpriteRenderer spriteRenderer;
        private Transform playerTransform;
        private int lastAimUpdateFrame = -1;
        private bool hasSelectedInventoryItem;
        private Sprite selectedInventoryItemSprite;
        private Vector2 lastAimDirection;
        private bool hasAimDirection;
        private MotionType motionType;
        private Vector2 motionAimDirection;
        private float motionStartTime;
        private float motionImpactTime;
        private float motionEndTime;
        private bool hasDeferredItemSprite;
        private Sprite deferredItemSprite;
        private bool miningImpactApplied;

        /// <summary>채굴 요청부터 임팩트까지 사용할 시각 준비 시간입니다.</summary>
        public float MiningImpactDelay => Mathf.Max(0f, miningPullbackDuration) +
                                          Mathf.Max(0.01f, miningThrustDuration);
        /// <summary>
        /// 마지막으로 계산한 조준 방향을 반환합니다. 표시 회전 보정은 공격 방향에 반영하지 않습니다.
        /// </summary>
        public Vector2 AimDirection => hasAimDirection
            ? lastAimDirection
            : new Vector2(transform.right.x, transform.right.y).normalized;

        /// <summary>선택된 퀵슬롯 아이템의 데이터 Sprite를 표시 상태에 반영합니다.</summary>
        public void SetSelectedItemSprite(Sprite itemSprite)
        {
            hasSelectedInventoryItem = true;

            // 이미 시작된 곡괭이 타격은 원래 Sprite로 임팩트까지 진행한 뒤 새 선택을 반영합니다.
            if (motionType == MotionType.Mining && !miningImpactApplied)
            {
                hasDeferredItemSprite = true;
                deferredItemSprite = itemSprite;
                return;
            }

            ResetMotion();
            selectedInventoryItemSprite = itemSprite;
            UpdateView(weaponManager != null ? weaponManager.CurrentWeapon : null);
        }

        /// <summary>공격 요청 시 조준 방향을 고정해 검 계열의 준비·회전·회복 모션을 시작합니다.</summary>
        public void PlayAttackMotion(Vector2 aimDirection)
        {
            // 이미 시작된 검 모션은 승인된 다음 공격 요청이 와도 처음부터 재생하지 않습니다.
            if (motionType == MotionType.Attack && Time.time < motionEndTime)
            {
                return;
            }

            if (motionType == MotionType.Mining && Time.time < motionImpactTime)
            {
                return;
            }

            if (!TryBeginMotion(aimDirection))
            {
                return;
            }

            motionType = MotionType.Attack;
            motionStartTime = Time.time;
            motionImpactTime = motionStartTime + Mathf.Max(0f, attackPrepareDuration) +
                               Mathf.Max(0.01f, attackSwingDuration);
            motionEndTime = motionImpactTime + Mathf.Max(0f, attackRecoveryDuration);
        }

        /// <summary>채굴 예약의 예정 임팩트 시각에 맞춰 뒤로 당김과 직선 타격 모션을 시작합니다.</summary>
        public void PlayMiningMotion(Vector2 targetDirection, float impactTime)
        {
            if (motionType == MotionType.Mining && !miningImpactApplied)
            {
                return;
            }

            if (hasDeferredItemSprite)
            {
                selectedInventoryItemSprite = deferredItemSprite;
                hasDeferredItemSprite = false;
                deferredItemSprite = null;
                if (spriteRenderer != null)
                {
                    spriteRenderer.sprite = selectedInventoryItemSprite;
                }
            }

            if (!TryBeginMotion(targetDirection))
            {
                return;
            }

            motionType = MotionType.Mining;
            miningImpactApplied = false;
            motionStartTime = Time.time;
            motionImpactTime = Mathf.Max(motionStartTime, impactTime);
            motionEndTime = motionImpactTime + Mathf.Max(0f, miningRecoveryDuration);
        }

        /// <summary>채굴 실행기가 피해를 적용하기 직전에 임팩트 포즈를 고정합니다.</summary>
        public void ApplyMiningImpactPose()
        {
            if (motionType != MotionType.Mining)
            {
                return;
            }

            miningImpactApplied = true;
            float z = playerTransform != null ? playerTransform.position.z : transform.position.z;
            ApplyVisualPose(motionAimDirection, 0f, miningThrustDistance, z);
        }
        /// <summary>필요한 컴포넌트 참조를 가져오고 초기 상태를 준비합니다.</summary>

        private void Awake()
        {
            // 반복적인 컴포넌트 검색을 피하도록 초기화 시점에 참조를 캐싱합니다.
            spriteRenderer = GetComponent<SpriteRenderer>();
            playerTransform = transform.parent;

            // Inspector에서 카메라를 지정하지 않으면 MainCamera를 한 번 찾아 캐싱합니다.
            if (aimCamera == null)
            {
                aimCamera = Camera.main;
            }
        }
        /// <summary>활성화 시 이벤트를 구독하고 최신 상태를 반영합니다.</summary>

        private void OnEnable()
        {
            if (weaponManager != null)
            {
                weaponManager.OnWeaponChanged += HandleWeaponChanged;
                UpdateView(weaponManager.CurrentWeapon);
            }
        }
        /// <summary>비활성화 시 이벤트 구독을 해제해 불필요한 호출을 막습니다.</summary>

        private void OnDisable()
        {
            if (weaponManager != null)
            {
                weaponManager.OnWeaponChanged -= HandleWeaponChanged;
            }

            ResetMotion();
        }
        /// <summary>플레이어 이동 후 카메라 추적 위치를 보간해 갱신합니다.</summary>

        private void LateUpdate()
        {
            RefreshAim();
            UpdateMotion(Time.time);
        }

        /// <summary>
        /// 현재 마우스 위치에 맞춰 무기 위치와 회전을 갱신합니다.
        /// 공격 요청에서도 호출해 LateUpdate 전 입력의 조준 방향을 최신화합니다.
        /// </summary>
        public void RefreshAim()
        {
            // 공격 요청과 LateUpdate가 같은 프레임에 모두 불려도 조준 계산은 한 번만 수행합니다.
            if (lastAimUpdateFrame == Time.frameCount)
            {
                return;
            }

            lastAimUpdateFrame = Time.frameCount;

            if (playerTransform == null || aimCamera == null)
            {
                return;
            }

            Vector3 playerPosition = playerTransform.position;

            // ScreenToWorldPoint의 z는 월드 z좌표가 아니라 카메라 앞쪽으로의 깊이입니다.
            float cameraDepth = Vector3.Dot(
                playerPosition - aimCamera.transform.position,
                aimCamera.transform.forward);

            Vector3 mouseScreenPosition = Input.mousePosition;
            mouseScreenPosition.z = cameraDepth;
            Vector3 mouseWorldPosition = aimCamera.ScreenToWorldPoint(mouseScreenPosition);

            Vector2 aimDirection = new Vector2(
                mouseWorldPosition.x - playerPosition.x,
                mouseWorldPosition.y - playerPosition.y);

            // 커서가 플레이어와 거의 같은 위치면 기존 무기 위치와 회전을 유지합니다.
            if (aimDirection.sqrMagnitude <= 0.0001f)
            {
                return;
            }

            aimDirection.Normalize();
            lastAimDirection = aimDirection;
            hasAimDirection = true;
            if (motionType == MotionType.None)
            {
                ApplyVisualPose(aimDirection, 0f, 0f, playerPosition.z);
            }
        }
        /// <summary>무기 변경 이벤트에 따라 공격을 취소하고 무기 표시를 갱신합니다.</summary>

        private void HandleWeaponChanged(WeaponData previousWeapon, WeaponData newWeapon)
        {
            UpdateView(newWeapon);
        }
        /// <summary>표시 상태를 최신 데이터에 맞게 갱신합니다.</summary>

        private void UpdateView(WeaponData weaponData)
        {
            if (spriteRenderer == null)
            {
                spriteRenderer = GetComponent<SpriteRenderer>();
            }

            Sprite icon = hasSelectedInventoryItem
                ? selectedInventoryItemSprite
                : weaponData != null ? weaponData.Icon : null;
            spriteRenderer.sprite = icon;
            spriteRenderer.enabled = icon != null && motionType != MotionType.None;
            transform.localScale = new Vector3(itemVisualScale.x, itemVisualScale.y, 1f);
        }

        /// <summary>Sprite가 있을 때만 모션을 시작하고 시각용 방향을 현재 공격 방향과 분리해 저장합니다.</summary>
        private bool TryBeginMotion(Vector2 direction)
        {
            if (spriteRenderer == null)
            {
                spriteRenderer = GetComponent<SpriteRenderer>();
            }

            if (spriteRenderer == null || spriteRenderer.sprite == null)
            {
                return false;
            }

            if (direction.sqrMagnitude <= 0.0001f)
            {
                direction = AimDirection;
            }

            if (direction.sqrMagnitude <= 0.0001f)
            {
                return false;
            }

            motionAimDirection = direction.normalized;
            spriteRenderer.enabled = true;
            return true;
        }

        /// <summary>현재 모션 시간에 맞춰 검 회전 또는 곡괭이 직선 타격 포즈를 적용합니다.</summary>
        private void UpdateMotion(float currentTime)
        {
            if (motionType == MotionType.None)
            {
                return;
            }

            if (currentTime >= motionEndTime)
            {
                // 임팩트 콜백이 피해를 확정하기 전에는 프레임이 크게 건너뛰어도 타격 포즈를 유지합니다.
                if (motionType == MotionType.Mining && !miningImpactApplied)
                {
                    float impactZ = playerTransform != null ? playerTransform.position.z : transform.position.z;
                    ApplyVisualPose(motionAimDirection, 0f, miningThrustDistance, impactZ);
                    return;
                }

                FinishMotion();
                return;
            }

            float rotationOffset = 0f;
            float forwardOffset = 0f;
            if (motionType == MotionType.Attack)
            {
                UpdateAttackPose(currentTime, out rotationOffset);
            }
            else
            {
                UpdateMiningPose(currentTime, out forwardOffset);
            }

            float z = playerTransform != null ? playerTransform.position.z : transform.position.z;
            ApplyVisualPose(motionAimDirection, rotationOffset, forwardOffset, z);
        }

        /// <summary>준비 구간에서 검을 당기고 휘두른 뒤 기본 각도로 회복합니다.</summary>
        private void UpdateAttackPose(float currentTime, out float rotationOffset)
        {
            float elapsed = currentTime - motionStartTime;
            float prepareDuration = Mathf.Max(0f, attackPrepareDuration);
            float swingDuration = Mathf.Max(0.01f, attackSwingDuration);
            float halfAngle = Mathf.Max(0f, attackSwingAngle) * 0.5f;

            if (elapsed < prepareDuration)
            {
                rotationOffset = -halfAngle;
                return;
            }

            float swingElapsed = elapsed - prepareDuration;
            if (swingElapsed < swingDuration)
            {
                float progress = Mathf.Clamp01(swingElapsed / swingDuration);
                rotationOffset = Mathf.Lerp(-halfAngle, halfAngle, progress);
                return;
            }

            float recoveryDuration = Mathf.Max(0f, attackRecoveryDuration);
            float recoveryElapsed = swingElapsed - swingDuration;
            float recovery = recoveryDuration > 0f ? Mathf.Clamp01(recoveryElapsed / recoveryDuration) : 1f;
            rotationOffset = Mathf.Lerp(halfAngle, 0f, recovery);
        }

        /// <summary>임팩트 전까지 곡괭이를 당겼다가 예정 시각에 전진시키고 회복합니다.</summary>
        private void UpdateMiningPose(float currentTime, out float forwardOffset)
        {
            float preImpactDuration = Mathf.Max(0.001f, motionImpactTime - motionStartTime);
            float elapsed = currentTime - motionStartTime;
            if (currentTime < motionImpactTime)
            {
                float prepareDuration = Mathf.Min(
                    Mathf.Max(0f, miningPullbackDuration),
                    preImpactDuration * 0.75f);
                float thrustDuration = Mathf.Max(0.001f, preImpactDuration - prepareDuration);

                if (elapsed < prepareDuration && prepareDuration > 0f)
                {
                    float pullbackProgress = Mathf.Clamp01(elapsed / prepareDuration);
                    forwardOffset = -miningPullbackDistance * pullbackProgress;
                    return;
                }

                float thrustProgress = Mathf.Clamp01((elapsed - prepareDuration) / thrustDuration);
                forwardOffset = Mathf.Lerp(-miningPullbackDistance, miningThrustDistance, thrustProgress);
                return;
            }

            float recoveryDuration = Mathf.Max(0f, miningRecoveryDuration);
            float recoveryProgress = recoveryDuration > 0f
                ? Mathf.Clamp01((currentTime - motionImpactTime) / recoveryDuration)
                : 1f;
            forwardOffset = Mathf.Lerp(miningThrustDistance, 0f, recoveryProgress);
        }

        /// <summary>손잡이 기준점과 Sprite 중심 오프셋으로 시각 Transform을 배치합니다.</summary>
        private void ApplyVisualPose(Vector2 direction, float rotationOffset, float forwardOffset, float z)
        {
            if (direction.sqrMagnitude <= 0.0001f)
            {
                return;
            }

            direction.Normalize();
            Vector2 perpendicular = new Vector2(-direction.y, direction.x);
            Vector2 gripPosition = (Vector2)(playerTransform != null ? playerTransform.position : transform.position) +
                                   direction * weaponDistance +
                                   direction * itemPositionOffset.x +
                                   perpendicular * itemPositionOffset.y +
                                   direction * forwardOffset;
            float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg +
                          itemRotationOffsetDegrees + rotationOffset;
            Quaternion rotation = Quaternion.Euler(0f, 0f, angle);
            // Sprite가 없을 때는 숨겨진 뷰의 Transform도 표시 거리 기준점에 유지합니다.
            Vector3 spriteOffset = spriteRenderer != null && spriteRenderer.sprite != null
                ? rotation * new Vector3(spriteCenterFromGrip.x, spriteCenterFromGrip.y, 0f)
                : Vector3.zero;

            transform.position = new Vector3(
                gripPosition.x + spriteOffset.x,
                gripPosition.y + spriteOffset.y,
                z);
            transform.rotation = rotation;
            transform.localScale = new Vector3(itemVisualScale.x, itemVisualScale.y, 1f);
        }

        /// <summary>모션을 종료하고 선택 변경 중 보류한 Sprite를 반영합니다.</summary>
        private void FinishMotion()
        {
            motionType = MotionType.None;
            miningImpactApplied = false;
            if (hasDeferredItemSprite)
            {
                selectedInventoryItemSprite = deferredItemSprite;
                hasDeferredItemSprite = false;
                deferredItemSprite = null;
            }

            UpdateView(weaponManager != null ? weaponManager.CurrentWeapon : null);
        }

        /// <summary>선택 변경 또는 비활성화 시 진행 중인 시각 모션만 초기화합니다.</summary>
        private void ResetMotion()
        {
            motionType = MotionType.None;
            miningImpactApplied = false;
            hasDeferredItemSprite = false;
            deferredItemSprite = null;
            if (spriteRenderer != null)
            {
                spriteRenderer.enabled = false;
            }
        }
    }
}
