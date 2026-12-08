using System.Collections.Generic;
using Prohect_DOD_Undergird.DOD.World;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Prohect_DOD_Undergird.World
{
    /// <summary>선택한 퀵슬롯의 흙·돌을 월드 셀에 한 번씩 설치합니다.</summary>
    [DisallowMultipleComponent]
    public sealed class PlayerBlockPlacementController : MonoBehaviour
    {
        private const int DefaultBlockingLayers = (1 << 0) | (1 << 8);

        [Header("월드 연결")]
        [SerializeField] private WorldGridBootstrap worldGridBootstrap;
        [SerializeField] private PlayerInventory playerInventory;
        [SerializeField] private Camera placementCamera;

        [Header("설치 판정")]
        [SerializeField, Min(0f)] private float placementRange = 3f;
        [SerializeField] private LayerMask blockingLayers = DefaultBlockingLayers;

        private readonly List<Collider2D> overlapResults = new List<Collider2D>(16);
        private InventoryItemData selectedItemData;
        private int selectedSlotIndex = -1;
        private WorldGrid gridData;
        private WorldGridWorld chunkWorld;

        /// <summary>Inspector에서 조절하는 현재 설치 거리입니다.</summary>
        public float PlacementRange => placementRange;

        /// <summary>플레이어 구성 요소와 씬의 월드 참조를 준비합니다.</summary>
        private void Awake()
        {
            if (playerInventory == null)
            {
                playerInventory = GetComponent<PlayerInventory>();
            }

            if (placementCamera == null)
            {
                placementCamera = Camera.main;
            }
        }

        /// <summary>Bootstrap이 만든 현재 전체 월드 데이터를 설치 판정에 연결합니다.</summary>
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

        /// <summary>청크 월드 API를 연결해 준비된 청크만 설치 대상으로 허용합니다.</summary>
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

        /// <summary>입력 계층이 선택한 슬롯의 아이템 정의를 전달합니다.</summary>
        public void SetSelectedItem(InventoryItemData itemData, int slotIndex)
        {
            selectedItemData = itemData != null && IsPlaceable(itemData.PlaceableWallType)
                ? itemData
                : null;
            selectedSlotIndex = selectedItemData != null ? slotIndex : -1;
        }

        /// <summary>설치 아이템의 좌클릭을 소비하고 눌린 프레임에만 한 칸을 시도합니다.</summary>
        public bool HandlePrimaryAction(bool isHeld, bool wasPressedThisFrame, Vector3 mouseScreenPosition)
        {
            if (!isHeld || selectedItemData == null)
            {
                return false;
            }

            // 블록 선택 중 실패한 클릭도 채굴이나 공격으로 흘러가지 않게 입력을 계속 소유합니다.
            if (wasPressedThisFrame && TryGetMouseWorldPosition(mouseScreenPosition, out Vector2 targetPosition))
            {
                TryPlaceSelectedAtWorldPosition(targetPosition);
            }

            return true;
        }

        /// <summary>주어진 월드 위치에 선택 슬롯의 블록 하나를 검증·예약·설치·차감 순서로 처리합니다.</summary>
        public bool TryPlaceSelectedAtWorldPosition(Vector2 targetWorldPosition)
        {
            if (!EnsureWorldReferences() || worldGridBootstrap == null || playerInventory == null || selectedItemData == null ||
                selectedSlotIndex < 0 || !IsPlaceable(selectedItemData.PlaceableWallType) ||
                !playerInventory.TryGetSlot(selectedSlotIndex, out InventorySlot selectedSlot) ||
                selectedSlot.IsEmpty || selectedSlot.ItemId != selectedItemData.Id ||
                !TryResolveEmptyCell(targetWorldPosition, out WorldGridCoordinate localCell,
                    out WorldCellCoordinate worldCell, out Vector2 cellCenter, out float cellWidth, out float cellHeight) ||
                Vector2.Distance(transform.position, cellCenter) > placementRange ||
                IsBlockedByAnotherActor(cellCenter, cellWidth, cellHeight))
            {
                return false;
            }

            ItemId itemId = selectedItemData.Id;
            if (!playerInventory.TryReserveRemoveFromSlot(selectedSlotIndex, itemId, 1))
            {
                return false;
            }

            bool reservationActive = true;
            try
            {
                bool placed = chunkWorld != null
                    ? chunkWorld.TryPlaceWall(
                        worldCell,
                        selectedItemData.PlaceableWallType,
                        worldGridBootstrap.WallMaxDurability,
                        out _)
                    : gridData.TryPlaceWall(
                        localCell,
                        selectedItemData.PlaceableWallType,
                        worldGridBootstrap.WallMaxDurability);

                if (!placed)
                {
                    return false;
                }

                if (playerInventory.CommitReservedRemoveFromSlot(selectedSlotIndex, itemId, 1))
                {
                    reservationActive = false;
                    return true;
                }

                // 예약 잠금으로 정상 경로에서는 도달하지 않지만, 확정 실패 시 월드 벽도 되돌립니다.
                RollBackPlacedWall(localCell, worldCell);
                return false;
            }
            finally
            {
                if (reservationActive)
                {
                    playerInventory.CancelReservedRemoveFromSlot(selectedSlotIndex, itemId, 1);
                }
            }
        }

        /// <summary>마우스 화면 좌표를 현재 카메라 깊이에 맞춰 Unity 월드 좌표로 바꿉니다.</summary>
        private bool TryGetMouseWorldPosition(Vector3 screenPosition, out Vector2 worldPosition)
        {
            worldPosition = default;
            if (placementCamera == null)
            {
                return false;
            }

            float cameraDepth = Vector3.Dot(
                transform.position - placementCamera.transform.position,
                placementCamera.transform.forward);
            screenPosition.z = cameraDepth;
            Vector3 converted = placementCamera.ScreenToWorldPoint(screenPosition);
            worldPosition = new Vector2(converted.x, converted.y);
            return true;
        }

        /// <summary>준비된 월드에서 바닥이 있고 벽이 없는 셀의 로컬·절대 좌표를 확인합니다.</summary>
        private bool TryResolveEmptyCell(
            Vector2 worldPosition,
            out WorldGridCoordinate localCell,
            out WorldCellCoordinate worldCell,
            out Vector2 cellCenter,
            out float cellWidth,
            out float cellHeight)
        {
            localCell = default;
            worldCell = default;
            cellCenter = default;
            cellWidth = 0f;
            cellHeight = 0f;

            if (chunkWorld != null)
            {
                if (!chunkWorld.TryWorldPositionToCell(worldPosition.x, worldPosition.y, out worldCell) ||
                    chunkWorld.GetAccessStatus(worldCell) != WorldCellAccessStatus.Ready ||
                    !chunkWorld.TryGetFloor(worldCell, out _, out _) ||
                    chunkWorld.TryGetWall(worldCell, out _, out _) ||
                    !chunkWorld.TryGetCellCenterWorldPosition(worldCell, out float centerX, out float centerY))
                {
                    return false;
                }

                cellWidth = chunkWorld.CellWidth;
                cellHeight = chunkWorld.CellHeight;
                cellCenter = new Vector2(centerX, centerY);
                return true;
            }

            if (gridData == null || !gridData.TryWorldToCell(worldPosition.x, worldPosition.y, out localCell) ||
                !gridData.TryGetFloor(localCell, out _) || gridData.TryGetWall(localCell, out _) ||
                !gridData.TryGetCellCenterWorldPosition(localCell, out float localCenterX, out float localCenterY))
            {
                return false;
            }

            cellWidth = gridData.CellWidth;
            cellHeight = gridData.CellHeight;
            cellCenter = new Vector2(localCenterX, localCenterY);
            return true;
        }

        /// <summary>배치 셀에 플레이어 또는 다른 액터가 겹치는지 재사용 버퍼로 검사합니다.</summary>
        private bool IsBlockedByAnotherActor(Vector2 cellCenter, float cellWidth, float cellHeight)
        {
            ContactFilter2D filter = new ContactFilter2D();
            filter.SetLayerMask(blockingLayers);
            filter.useTriggers = false;
            overlapResults.Clear();
            Physics2D.OverlapBox(
                cellCenter,
                new Vector2(cellWidth * 0.98f, cellHeight * 0.98f),
                0f,
                filter,
                overlapResults);

            for (int i = 0; i < overlapResults.Count; i++)
            {
                Collider2D candidate = overlapResults[i];
                if (candidate == null || !candidate.enabled)
                {
                    continue;
                }

                // 벽 점유는 WorldGrid에서 검사하므로, Default 레이어의 Tilemap Collider를 액터로 세지 않습니다.
                if (candidate is TilemapCollider2D)
                {
                    continue;
                }

                // 설치 대상 셀에 플레이어 자신이나 다른 액터가 서 있으면 설치를 거부합니다.
                return true;
            }

            return false;
        }

        /// <summary>동기화 실패 복구를 위해 방금 설치한 벽을 기존 벽 피해 API로 제거합니다.</summary>
        private void RollBackPlacedWall(WorldGridCoordinate localCell, WorldCellCoordinate worldCell)
        {
            if (chunkWorld != null)
            {
                chunkWorld.TryDamageWall(worldCell, int.MaxValue, out _, out _, out _);
            }
            else
            {
                gridData.TryDamageWall(localCell, int.MaxValue, out _, out _);
            }
        }

        /// <summary>씬 Bootstrap 상태에 맞춰 전체 월드 또는 청크 월드 참조를 새로 읽습니다.</summary>
        private bool EnsureWorldReferences()
        {
            if (worldGridBootstrap != null)
            {
                if (worldGridBootstrap.IsChunkStreamingEnabled)
                {
                    if (worldGridBootstrap.ChunkWorld != null)
                    {
                        Initialize(worldGridBootstrap.ChunkWorld);
                    }
                }
                else if (worldGridBootstrap.GridData != null)
                {
                    Initialize(worldGridBootstrap.GridData);
                }
            }

            return gridData != null || chunkWorld != null;
        }

        /// <summary>일반 흙·돌 벽만 설치 대상으로 허용합니다.</summary>
        private static bool IsPlaceable(WallType wallType)
        {
            return wallType == WallType.Soil || wallType == WallType.Stone;
        }
    }
}
