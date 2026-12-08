using System;
using Prohect_DOD_Undergird.DOD.World;
using UnityEngine;

namespace Prohect_DOD_Undergird.World
{
    /// <summary>
    /// 플레이어의 공통 행동 입력을 가까운 벽 채굴로 연결하고 WorldGrid 피해를 요청합니다.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(100)]
    public sealed class PlayerMiningController : MonoBehaviour
    {
        private const bool EnableMiningRewardLogs = true;

        private struct PendingMiningHit
        {
            public WorldGrid Grid;
            public WorldGridWorld ChunkWorld;
            public WorldGridCoordinate LocalCoordinate;
            public WorldCellCoordinate WorldCoordinate;
            public WorldMiningToolData Tool;
            public int MiningPower;
            public float ImpactTime;
        }

        [Header("월드 및 장비")]
        [SerializeField] private WorldGridBootstrap worldGridBootstrap;
        [SerializeField] private WorldMiningToolData equippedTool;
        [SerializeField] private Camera miningCamera;
        [SerializeField] private PlayerInventory playerInventory;

        private WorldGrid gridData;
        private WorldGridWorld chunkWorld;
        private WorldResourceInventory fallbackResourceInventory;
        private float nextMiningTime;
        private bool miningActionClaimed;
        private float miningImpactDelay;
        private PendingMiningHit pendingMiningHit;
        private bool hasPendingMiningHit;

        public WorldMiningToolData EquippedTool => equippedTool;
        /// <summary>채굴 요청 시 정해진 임팩트 프레임과 피해 적용 시각을 입력 계층에 알립니다.</summary>
        public event Action<Vector2, float> MiningActionScheduled;
        /// <summary>월드 피해 적용 직전에 시각 도구를 임팩트 포즈에 맞춥니다.</summary>
        public event Action MiningImpactStarting;
        /// <summary>슬롯 수량을 월드 자원 종류로 조회하는 공유 호환 계층입니다.</summary>
        public WorldResourceInventory ResourceInventory
        {
            get
            {
                EnsureInventoryReference();
                return playerInventory != null
                    ? playerInventory.ResourceInventory
                    : fallbackResourceInventory;
            }
        }
        /// <summary>필요한 컴포넌트 참조를 가져오고 초기 상태를 준비합니다.</summary>

        private void Awake()
        {
            EnsureInventoryReference();

            if (miningCamera == null)
            {
                miningCamera = Camera.main;
            }
        }

        /// <summary>
        /// Unity 생명주기 호출 여부와 무관하게 공유 인벤토리 참조를 준비합니다.
        /// EditMode 테스트처럼 Awake 실행이 보장되지 않는 호출 경로도 같은 데이터를 사용합니다.
        /// </summary>
        private void EnsureInventoryReference()
        {
            if (playerInventory == null && fallbackResourceInventory == null)
            {
                playerInventory = GetComponent<PlayerInventory>();
                if (playerInventory == null)
                {
                    // PlayerInventory가 없는 기존 테스트·도구 경로도 같은 슬롯 자료구조를 사용합니다.
                    fallbackResourceInventory = new WorldResourceInventory();
                }
            }

            if (playerInventory != null && !playerInventory.IsInitialized)
            {
                playerInventory.Initialize();
            }
        }
        /// <summary>시작 시 필요한 초기 동작을 실행합니다.</summary>

        private void Start()
        {
            if (worldGridBootstrap != null)
            {
                if (worldGridBootstrap.IsChunkStreamingEnabled)
                {
                    Initialize(worldGridBootstrap.ChunkWorld);
                }
                else
                {
                    Initialize(worldGridBootstrap.GridData);
                }
            }
        }
        /// <summary>비활성화 시 이벤트 구독을 해제해 불필요한 호출을 막습니다.</summary>

        private void OnDisable()
        {
            miningActionClaimed = false;
            // 사망 등으로 채굴 기능이 중단되면 대기 중인 임팩트가 나중에 뒤늦게 실행되지 않게 합니다.
            hasPendingMiningHit = false;
            pendingMiningHit = default;
        }

        /// <summary>예약된 채굴 타격의 임팩트 시각을 기다려 한 번만 처리합니다.</summary>
        private void LateUpdate()
        {
            ProcessPendingMiningHit(Time.time);
        }

        /// <summary>
        /// 공유 Bootstrap이 만든 DOD 월드를 채굴 처리에 연결합니다.
        /// </summary>
        public bool Initialize(WorldGrid source)
        {
            if (source == null)
            {
                return false;
            }

            gridData = source;
            chunkWorld = null;
            return true;
        }

        /// <summary>공유 전투 매니저와 설정값으로 Entity 및 체력 데이터를 초기화합니다.</summary>
        public bool Initialize(WorldGridWorld source)
        {
            if (source == null)
            {
                return false;
            }

            chunkWorld = source;
            gridData = null;
            return true;
        }

        /// <summary>
        /// 장비 시스템이 현재 채굴 장비를 교체할 때 능력치 에셋을 전달합니다.
        /// </summary>
        public void SetEquippedTool(WorldMiningToolData tool)
        {
            equippedTool = tool;
        }

        /// <summary>표시 모션의 임팩트 시각에 실제 피해가 적용되도록 준비 시간을 연결합니다.</summary>
        public void SetMiningImpactDelay(float delay)
        {
            miningImpactDelay = Mathf.Max(0f, delay);
        }

        /// <summary>
        /// 좌클릭을 채굴이 사용할지 판단하고, 채굴 중에는 무기 공격 입력과 겹치지 않게 소비합니다.
        /// </summary>
        public bool HandlePrimaryAction(bool isHeld, Vector3 mouseScreenPosition)
        {
            if (!isHeld)
            {
                miningActionClaimed = false;
                return false;
            }

            // 이미 시작한 타격은 새 커서나 장비 선택으로 대체하지 않고 예정 시각에 먼저 처리합니다.
            if (hasPendingMiningHit)
            {
                miningActionClaimed = true;
                return true;
            }

            if (!TryGetMouseWorldPosition(mouseScreenPosition, out Vector2 mouseWorldPosition) ||
                !TryGetMiningTarget(
                    mouseWorldPosition,
                    out WorldGridCoordinate localCoordinate,
                    out WorldCellCoordinate worldCoordinate,
                    out Vector2 targetDirection))
            {
                return miningActionClaimed;
            }

            miningActionClaimed = true;
            if (Time.time < nextMiningTime)
            {
                return true;
            }

            nextMiningTime = Time.time + Mathf.Max(0.01f, equippedTool.MiningInterval);
            int miningPower = equippedTool.MiningPower;
            float impactDelay = Mathf.Min(miningImpactDelay, Mathf.Max(0.005f, equippedTool.MiningInterval * 0.5f));
            if (impactDelay <= 0f)
            {
                ApplyMiningDamage(localCoordinate, worldCoordinate, equippedTool, miningPower, gridData, chunkWorld);
                return true;
            }

            float impactTime = Time.time + impactDelay;
            pendingMiningHit = new PendingMiningHit
            {
                Grid = gridData,
                ChunkWorld = chunkWorld,
                LocalCoordinate = localCoordinate,
                WorldCoordinate = worldCoordinate,
                Tool = equippedTool,
                MiningPower = miningPower,
                ImpactTime = impactTime
            };
            hasPendingMiningHit = true;
            MiningActionScheduled?.Invoke(targetDirection, impactTime);
            return true;
        }

        /// <summary>
        /// 월드 좌표가 가리키는 유효한 벽 한 칸에 장비의 채굴력을 한 번 적용합니다.
        /// 입력 쿨다운 없이 판정과 피해를 검증할 때 사용할 수 있습니다.
        /// </summary>
        public bool TryMineAtWorldPosition(Vector2 targetWorldPosition)
        {
            if (!TryGetMiningTarget(
                    targetWorldPosition,
                    out WorldGridCoordinate localCoordinate,
                    out WorldCellCoordinate worldCoordinate,
                    out _))
            {
                return false;
            }

            if (hasPendingMiningHit || equippedTool == null)
            {
                return false;
            }

            return ApplyMiningDamage(localCoordinate, worldCoordinate, equippedTool, equippedTool.MiningPower,
                gridData, chunkWorld);
        }
        /// <summary>마우스 화면 위치를 카메라 깊이에 맞춰 월드 위치로 변환합니다.</summary>

        private bool TryGetMouseWorldPosition(Vector3 mouseScreenPosition, out Vector2 mouseWorldPosition)
        {
            mouseWorldPosition = default;
            if (miningCamera == null)
            {
                return false;
            }

            // ScreenToWorldPoint의 z 입력은 월드 z가 아니라 카메라 앞쪽까지의 깊이입니다.
            float cameraDepth = Vector3.Dot(
                transform.position - miningCamera.transform.position,
                miningCamera.transform.forward);
            mouseScreenPosition.z = cameraDepth;
            Vector3 worldPosition = miningCamera.ScreenToWorldPoint(mouseScreenPosition);
            mouseWorldPosition = new Vector2(worldPosition.x, worldPosition.y);
            return true;
        }
        /// <summary>플레이어와 커서 방향 및 도구 거리를 사용해 채굴할 벽을 찾습니다.</summary>

        private bool TryGetMiningTarget(
            Vector2 targetWorldPosition,
            out WorldGridCoordinate localCoordinate,
            out WorldCellCoordinate worldCoordinate,
            out Vector2 targetDirection)
        {
            localCoordinate = default;
            worldCoordinate = default;
            targetDirection = Vector2.zero;
            if ((gridData == null && chunkWorld == null) || equippedTool == null || equippedTool.MiningPower <= 0 ||
                equippedTool.MiningInterval <= 0f || equippedTool.MiningRange < 0f ||
                !TryResolveMiningCell(targetWorldPosition, out localCoordinate, out worldCoordinate,
                    out float cellX, out float cellY))
            {
                return false;
            }

            Vector2 playerPosition = transform.position;
            Vector2 offset = new Vector2(cellX - playerPosition.x, cellY - playerPosition.y);
            if (offset.sqrMagnitude > equippedTool.MiningRange * equippedTool.MiningRange)
            {
                return false;
            }

            targetDirection = offset.sqrMagnitude > 0.0001f ? offset.normalized : Vector2.right;
            return true;
        }
        /// <summary>판정 채굴 셀 처리를 시도하고 성공 여부를 반환합니다.</summary>

        private bool TryResolveMiningCell(
            Vector2 targetWorldPosition,
            out WorldGridCoordinate localCoordinate,
            out WorldCellCoordinate worldCoordinate,
            out float centerX,
            out float centerY)
        {
            localCoordinate = default;
            worldCoordinate = default;
            centerX = 0f;
            centerY = 0f;

            if (chunkWorld != null)
            {
                return chunkWorld.TryWorldPositionToCell(
                           targetWorldPosition.x,
                           targetWorldPosition.y,
                           out worldCoordinate) &&
                       chunkWorld.GetAccessStatus(worldCoordinate) == WorldCellAccessStatus.Ready &&
                       chunkWorld.TryGetWall(worldCoordinate, out _, out _) &&
                       chunkWorld.TryGetCellCenterWorldPosition(worldCoordinate, out centerX, out centerY);
            }

            if (gridData == null ||
                !gridData.TryWorldToCell(targetWorldPosition.x, targetWorldPosition.y, out localCoordinate) ||
                !gridData.TryGetWall(localCoordinate, out _))
            {
                return false;
            }

            return gridData.TryGetCellCenterWorldPosition(localCoordinate, out centerX, out centerY);
        }
        /// <summary>벽 종류와 도구 능력치를 확인해 벽 피해 및 파괴 결과를 처리합니다.</summary>

        private bool ApplyMiningDamage(
            WorldGridCoordinate localCoordinate,
            WorldCellCoordinate worldCoordinate,
            WorldMiningToolData tool,
            int miningPower,
            WorldGrid sourceGrid,
            WorldGridWorld sourceChunkWorld)
        {
            if (tool == null || miningPower <= 0)
            {
                return false;
            }

            WorldWallData wallBefore;
            if (sourceChunkWorld != null)
            {
                if (!sourceChunkWorld.TryGetWall(worldCoordinate, out wallBefore, out _))
                {
                    return false;
                }
            }
            else if (sourceGrid == null || !sourceGrid.TryGetWall(localCoordinate, out wallBefore))
            {
                return false;
            }

            bool willDestroyWall = wallBefore.CurrentDurability <= miningPower;
            WorldResourceType rewardType = WorldResourceType.None;
            int rewardAmount = 0;
            bool expectsReward = willDestroyWall && TryGetMiningReward(
                wallBefore,
                out rewardType,
                out rewardAmount);
            if (willDestroyWall && !expectsReward &&
                (wallBefore.Type == WallType.Soil || wallBefore.Type == WallType.Stone ||
                 wallBefore.ResourceType != WorldResourceType.None))
            {
                // 보상 대상 벽의 설정이 유효하지 않으면 마지막 타격을 거부해 아이템 유실을 막습니다.
                return false;
            }

            WorldResourceInventory resourceInventory = ResourceInventory;
            if (expectsReward &&
                (resourceInventory == null ||
                 !resourceInventory.TryReserveAdd(rewardType, rewardAmount)))
            {
                return false;
            }

            bool damageApplied;
            bool wasDestroyed;
            if (sourceChunkWorld != null)
            {
                damageApplied = sourceChunkWorld.TryDamageWall(
                    worldCoordinate,
                    miningPower,
                    out _,
                    out wasDestroyed,
                    out _);
            }
            else
            {
                damageApplied = sourceGrid.TryDamageWall(
                    localCoordinate,
                    miningPower,
                    out _,
                    out wasDestroyed);
            }

            if (!damageApplied)
            {
                if (expectsReward)
                {
                    resourceInventory.CancelReservedAdd(rewardType, rewardAmount);
                }

                return false;
            }

            if (expectsReward && wasDestroyed)
            {
                // 예약은 월드 피해 이벤트 도중 다른 호출이 보상 공간을 소비하지 않도록 하며,
                // 실제 슬롯 반영은 WorldGrid가 파괴를 확정한 뒤에만 수행합니다.
                if (resourceInventory.CommitReservedAdd(rewardType, rewardAmount) &&
                    EnableMiningRewardLogs)
                {
                    int totalAmount = resourceInventory.GetAmount(rewardType);
                    Debug.Log(
                        $"[MiningReward] 자원: {rewardType}, 획득 수량: {rewardAmount}, 현재 보유량: {totalAmount}",
                        this);
                }
            }
            else if (expectsReward)
            {
                resourceInventory.CancelReservedAdd(rewardType, rewardAmount);
            }

            return true;
        }

        /// <summary>임팩트 시각에 예약 당시의 월드·셀·도구 능력치로 단일 타격을 적용합니다.</summary>
        private void ProcessPendingMiningHit(float currentTime)
        {
            if (!hasPendingMiningHit || currentTime < pendingMiningHit.ImpactTime)
            {
                return;
            }

            PendingMiningHit hit = pendingMiningHit;
            hasPendingMiningHit = false;
            pendingMiningHit = default;

            // WeaponView가 같은 렌더 프레임에 타격 포즈를 고정한 뒤 월드 데이터가 변경됩니다.
            MiningImpactStarting?.Invoke();
            ApplyMiningDamage(
                hit.LocalCoordinate,
                hit.WorldCoordinate,
                hit.Tool,
                hit.MiningPower,
                hit.Grid,
                hit.ChunkWorld);
        }

        /// <summary>
        /// 광맥은 월드에 저장된 보상 정보를 사용하고 일반 벽은 종류를 기본 재료로 변환합니다.
        /// 이 매핑은 파괴 타격 직전에만 적용하므로 생성된 자연 지형은 인벤토리 상태를 바꾸지 않습니다.
        /// </summary>
        private static bool TryGetMiningReward(
            WorldWallData wall,
            out WorldResourceType resourceType,
            out int amount)
        {
            resourceType = wall.ResourceType;
            amount = wall.ResourceAmount;

            if (resourceType != WorldResourceType.None)
            {
                return amount > 0;
            }

            switch (wall.Type)
            {
                case WallType.Soil:
                    resourceType = WorldResourceType.Dirt;
                    amount = 1;
                    return true;
                case WallType.Stone:
                    resourceType = WorldResourceType.Stone;
                    amount = 1;
                    return true;
                default:
                    resourceType = WorldResourceType.None;
                    amount = 0;
                    return false;
            }
        }
    }
}
