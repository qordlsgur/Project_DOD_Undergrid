using System;
using System.Collections.Generic;
using Prohect_DOD_Undergird.DOD.World;
using UnityEngine;
using Unity.Profiling;
using UnityEngine.Tilemaps;

namespace Prohect_DOD_Undergird.World
{
    /// <summary>
    /// DOD 월드 셀을 Floor·Wall Tilemap으로 표현하고 변경 이벤트를 점진적으로 반영합니다.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public sealed class WorldGridTilemapView : MonoBehaviour
    {
        /// <summary>벽 종류별 기본·균열 Sprite와 충돌 설정 원본 Tile을 연결합니다.</summary>
        [Serializable]
        public sealed class WallTileSpriteSet
        {
            public WallType wallType;
            public TileBase tileTemplate;
            public Sprite[] damageStageSprites = new Sprite[4];
        }

        private static readonly ProfilerMarker chunkTilemapWriteMarker = new ProfilerMarker("WorldChunk.TilemapWrite");
        private static readonly ProfilerMarker chunkTilemapClearMarker = new ProfilerMarker("WorldChunk.TilemapClear");
        private static readonly ProfilerMarker wallColliderRefreshMarker = new ProfilerMarker("WorldChunk.ColliderRefresh");

        [Header("Tilemap 연결")]
        [SerializeField] private Grid worldGrid;
        [SerializeField] private Tilemap floorTilemap;
        [SerializeField] private Tilemap wallTilemap;

        [Header("바닥 임시 타일")]
        [SerializeField] private TileBase groundFloorTile;
        [SerializeField] private TileBase soilFloorTile;
        [SerializeField] private TileBase stoneFloorTile;

        [Header("벽 임시 타일")]
        [SerializeField] private TileBase soilWallTile;
        [SerializeField] private TileBase stoneWallTile;
        [Tooltip("선택적으로 광물 Tile을 지정할 수 있습니다. Sprite와 Collider 설정을 복제하고 광물 색상을 적용합니다.")]
        [SerializeField] private TileBase copperOreWallTile;
        [SerializeField] private TileBase ironOreWallTile;
        [Tooltip("배열 순서는 정상, 균열 1, 균열 2, 균열 3입니다. 새 벽 종류는 목록에 세트를 추가하면 됩니다.")]
        [SerializeField] private WallTileSpriteSet[] wallTileSpriteSets;

        private TileBase generatedCopperOreWallTile;
        private TileBase generatedIronOreWallTile;
        private readonly Dictionary<WallType, TileBase[]> generatedWallTileVariants =
            new Dictionary<WallType, TileBase[]>();

        private WorldGrid gridData;
        private WorldChunkStore chunkStore;
        // 비활성 중 누락된 셀 변경을 재활성화 시 전체 반영해야 하는지 나타냅니다.
        private bool needsFullSynchronization;
        // 청크 이벤트를 받지 못한 동안 표시 상태를 다시 반영해야 하는지 나타냅니다.
        private bool needsChunkSynchronization;

        private static readonly Color32 CopperOreColor = new Color32(0xE8, 0x75, 0x32, 0xFF);
        private static readonly Color32 IronOreColor = new Color32(0xC0, 0xC0, 0xC0, 0xFF);

        /// <summary>
        /// 입력이 유효하면 현재 Tilemap과 구독을 새 데이터에 맞춰 교체합니다.
        /// 실패하면 기존 데이터 참조, 타일 표시, 이벤트 구독을 유지합니다.
        /// </summary>
        public bool Initialize(WorldGrid source)
        {
            // 유효성 검사는 기존 표시와 구독을 바꾸기 전에 끝내므로 입력 오류는 현재 상태를 보존합니다.
            if (source == null || chunkStore != null || !ValidateTilemaps())
            {
                return false;
            }

            TileBase[] newFloorBlock = new TileBase[source.CellCount];
            TileBase[] newWallBlock = new TileBase[source.CellCount];
            PopulateBlocks(source, newFloorBlock, newWallBlock);

            WorldGrid previousGrid = gridData;
            TileBase[] previousFloorBlock = null;
            TileBase[] previousWallBlock = null;
            if (previousGrid != null)
            {
                previousFloorBlock = new TileBase[previousGrid.CellCount];
                previousWallBlock = new TileBase[previousGrid.CellCount];
                PopulateBlocks(previousGrid, previousFloorBlock, previousWallBlock);
            }

            Unsubscribe();
            try
            {
                RenderBlocks(source, newFloorBlock, newWallBlock);
            }
            catch (System.Exception exception)
            {
                RestoreAfterFailedInitialization(
                    previousGrid,
                    previousFloorBlock,
                    previousWallBlock,
                    exception);
                return false;
            }

            gridData = source;
            needsFullSynchronization = !isActiveAndEnabled;
            if (isActiveAndEnabled)
            {
                Subscribe();
            }
            return true;
        }

        /// <summary>청크 저장소에 준비된 데이터 중 표시 상태인 청크를 Tilemap에 동기화합니다.</summary>
        public bool InitializeChunks(WorldChunkStore source)
        {
            if (source == null || gridData != null || (chunkStore != null && chunkStore != source) ||
                !ValidateTilemaps())
            {
                return false;
            }

            chunkStore = source;
            needsFullSynchronization = false;
            if (!isActiveAndEnabled)
            {
                needsChunkSynchronization = true;
                return true;
            }

            if (!SynchronizeDisplayedChunks())
            {
                needsChunkSynchronization = true;
                return false;
            }

            needsChunkSynchronization = false;
            SubscribeToChunks();
            return true;
        }

        /// <summary>Ready 상태 청크 하나를 절대 월드 위치에 표시하고 Store의 표시 상태를 갱신합니다.</summary>
        public bool TryDisplayChunk(WorldChunkCoordinate chunk)
        {
            if (chunkStore == null || chunkStore.GetDataState(chunk) != WorldChunkDataState.Ready ||
                !chunkStore.TryGetReadyGrid(chunk, out WorldGrid chunkGrid) ||
                !TryGetChunkTileBounds(chunkGrid, out BoundsInt tileBounds))
            {
                return false;
            }

            if (chunkStore.TryGetPresentationState(chunk, out WorldChunkPresentationState state) &&
                state == WorldChunkPresentationState.Displayed)
            {
                return true;
            }

            try
            {
                RenderChunk(chunkGrid, tileBounds);
                ProcessWallColliderChanges();
                if (!chunkStore.TrySetDisplayed(chunk, true))
                {
                    ClearChunkTiles(chunkGrid, tileBounds);
                    ProcessWallColliderChanges();
                    return false;
                }

                return true;
            }
            catch (System.Exception exception)
            {
                RestoreChunkAfterFailedDisplay(chunk, chunkGrid, tileBounds, exception);
                return false;
            }
        }

        /// <summary>지정 청크의 Tilemap 타일과 벽 충돌 형상만 제거하고 Store 표시 상태를 해제합니다.</summary>
        public bool TryRemoveChunkDisplay(WorldChunkCoordinate chunk)
        {
            if (chunkStore == null)
            {
                return false;
            }

            if (!chunkStore.TryGetPresentationState(chunk, out WorldChunkPresentationState state) ||
                state == WorldChunkPresentationState.NotDisplayed)
            {
                return true;
            }

            if (!chunkStore.TryGetReadyGrid(chunk, out WorldGrid chunkGrid) ||
                !TryGetChunkTileBounds(chunkGrid, out BoundsInt tileBounds))
            {
                return false;
            }

            try
            {
                ClearChunkTiles(chunkGrid, tileBounds);
                ProcessWallColliderChanges();
                if (!chunkStore.TrySetDisplayed(chunk, false))
                {
                    RenderChunk(chunkGrid, tileBounds);
                    ProcessWallColliderChanges();
                    return false;
                }

                return true;
            }
            catch (System.Exception exception)
            {
                RestoreChunkAfterFailedRemoval(chunk, chunkGrid, tileBounds, exception);
                return false;
            }
        }
        /// <summary>이후 실패 상태를 저장된 값으로 복원합니다.</summary>

        private void RestoreAfterFailedInitialization(
            WorldGrid previousGrid,
            TileBase[] previousFloorBlock,
            TileBase[] previousWallBlock,
            System.Exception renderException)
        {
            if (previousGrid == null)
            {
                gridData = null;
                ClearTilemapsAfterFailure(renderException);
                return;
            }

            try
            {
                RenderBlocks(previousGrid, previousFloorBlock, previousWallBlock);
                gridData = previousGrid;
                needsFullSynchronization = !isActiveAndEnabled;
                if (isActiveAndEnabled)
                {
                    Subscribe();
                }

                Debug.LogError($"새 WorldGrid 표시를 적용하지 못해 기존 표시를 복원했습니다: {renderException.Message}", this);
            }
            catch (System.Exception restoreException)
            {
                gridData = null;
                ClearTilemapsAfterFailure(restoreException);
                Debug.LogError(
                    $"새 WorldGrid 표시와 기존 표시 복원에 모두 실패했습니다. 데이터 구독을 해제했습니다: {renderException.Message}; {restoreException.Message}",
                    this);
            }
        }
        /// <summary>비우기 이후 런타임 상태를 정리합니다.</summary>

        private void ClearTilemapsAfterFailure(System.Exception exception)
        {
            try
            {
                floorTilemap.ClearAllTiles();
                wallTilemap.ClearAllTiles();
            }
            catch (System.Exception clearException)
            {
                Debug.LogError(
                    $"초기화 실패 후 Tilemap을 비우지 못했습니다: {exception.Message}; {clearException.Message}",
                    this);
                return;
            }

            Debug.LogError($"WorldGrid Tilemap 초기화에 실패해 표시를 비웠습니다: {exception.Message}", this);
        }
        /// <summary>활성화 시 이벤트를 구독하고 최신 상태를 반영합니다.</summary>

        private void OnEnable()
        {
            if (chunkStore != null)
            {
                if (needsChunkSynchronization)
                {
                    needsChunkSynchronization = !SynchronizeDisplayedChunks();
                }

                SubscribeToChunks();
                return;
            }

            if (gridData == null)
            {
                return;
            }

            if (needsFullSynchronization)
            {
                SynchronizeAllCells();
                needsFullSynchronization = false;
            }

            Subscribe();
        }
        /// <summary>비활성화 시 이벤트 구독을 해제해 불필요한 호출을 막습니다.</summary>

        private void OnDisable()
        {
            Unsubscribe();
            UnsubscribeFromChunks();
            needsFullSynchronization = gridData != null;
            needsChunkSynchronization = chunkStore != null;
        }
        /// <summary>오브젝트 종료 전에 외부 이벤트 구독을 정리합니다.</summary>

        private void OnDestroy()
        {
            DestroyGeneratedTile(ref generatedCopperOreWallTile);
            DestroyGeneratedTile(ref generatedIronOreWallTile);
            foreach (TileBase[] variants in generatedWallTileVariants.Values)
            {
                for (int i = 0; i < variants.Length; i++)
                {
                    DestroyGeneratedTile(ref variants[i]);
                }
            }

            generatedWallTileVariants.Clear();
        }
        /// <summary> 설정의 유효성을 확인합니다.</summary>

        private bool ValidateTilemaps()
        {
            if (worldGrid == null || floorTilemap == null || wallTilemap == null)
            {
                Debug.LogError("Grid, Floor Tilemap, Wall Tilemap 참조를 모두 연결해야 합니다.", this);
                return false;
            }

            if (floorTilemap.GetComponent<TilemapCollider2D>() != null ||
                wallTilemap.GetComponent<TilemapCollider2D>() == null)
            {
                Debug.LogError("TilemapCollider2D는 Wall Tilemap에만 연결해야 합니다.", this);
                return false;
            }

            if (floorTilemap.GetComponentInParent<Grid>() != worldGrid ||
                wallTilemap.GetComponentInParent<Grid>() != worldGrid)
            {
                Debug.LogError("Floor와 Wall Tilemap은 지정된 Grid의 자식이어야 합니다.", this);
                return false;
            }

            if (!HasIdentityLocalTransform(floorTilemap.transform) ||
                !HasIdentityLocalTransform(wallTilemap.transform))
            {
                Debug.LogError("Floor와 Wall Tilemap의 로컬 위치·회전·스케일은 Grid 셀과 일치해야 합니다.", this);
                return false;
            }

            if (groundFloorTile == null || soilFloorTile == null || stoneFloorTile == null ||
                soilWallTile == null || stoneWallTile == null)
            {
                Debug.LogError("바닥 및 벽 종류에 대응하는 임시 Tile 에셋을 모두 연결해야 합니다.", this);
                return false;
            }

            return true;
        }
        /// <summary>표시된 청크의 타일을 현재 데이터와 맞춥니다.</summary>

        private bool SynchronizeDisplayedChunks()
        {
            WorldChunkCoordinate[] displayedChunks = chunkStore.GetDisplayedChunkCoordinates();
            var chunkGrids = new WorldGrid[displayedChunks.Length];
            var tileBounds = new BoundsInt[displayedChunks.Length];
            for (int i = 0; i < displayedChunks.Length; i++)
            {
                if (!chunkStore.TryGetReadyGrid(displayedChunks[i], out chunkGrids[i]) ||
                    !TryGetChunkTileBounds(chunkGrids[i], out tileBounds[i]))
                {
                    return false;
                }
            }

            floorTilemap.ClearAllTiles();
            wallTilemap.ClearAllTiles();

            for (int i = 0; i < displayedChunks.Length; i++)
            {
                try
                {
                    RenderChunk(chunkGrids[i], tileBounds[i]);
                }
                catch
                {
                    floorTilemap.ClearAllTiles();
                    wallTilemap.ClearAllTiles();
                    for (int chunkIndex = 0; chunkIndex < displayedChunks.Length; chunkIndex++)
                    {
                        chunkStore.TrySetDisplayed(displayedChunks[chunkIndex], false);
                    }

                    ProcessWallColliderChanges();
                    return false;
                }
            }

            ProcessWallColliderChanges();
            return true;
        }
        /// <summary>청크의 월드 셀 범위를 Tilemap 타일 경계로 변환합니다.</summary>

        private bool TryGetChunkTileBounds(WorldGrid source, out BoundsInt tileBounds)
        {
            tileBounds = default;
            if (source == null || !ValidateTilemaps())
            {
                return false;
            }

            Vector3 cellSize = worldGrid.cellSize;
            Vector3 gridScale = worldGrid.transform.lossyScale;
            bool cellSizeMatches = Mathf.Approximately(cellSize.x * gridScale.x, source.CellWidth) &&
                                   Mathf.Approximately(cellSize.y * gridScale.y, source.CellHeight) &&
                                   Mathf.Approximately(worldGrid.cellGap.x, 0f) &&
                                   Mathf.Approximately(worldGrid.cellGap.y, 0f);
            bool gridLayoutMatches = worldGrid.cellLayout == GridLayout.CellLayout.Rectangle &&
                                     worldGrid.cellSwizzle == GridLayout.CellSwizzle.XYZ &&
                                     Quaternion.Angle(worldGrid.transform.rotation, Quaternion.identity) < 0.001f;
            if (!cellSizeMatches || !gridLayoutMatches)
            {
                return false;
            }

            Vector3 worldOrigin = new Vector3(source.OriginX, source.OriginY, worldGrid.transform.position.z);
            Vector3Int tileOrigin = worldGrid.WorldToCell(worldOrigin);
            Vector3 snappedOrigin = worldGrid.CellToWorld(tileOrigin);
            if (!Mathf.Approximately(snappedOrigin.x, worldOrigin.x) ||
                !Mathf.Approximately(snappedOrigin.y, worldOrigin.y))
            {
                return false;
            }

            tileBounds = new BoundsInt(tileOrigin.x, tileOrigin.y, tileOrigin.z, source.Width, source.Height, 1);
            return true;
        }
        /// <summary>청크 데이터를 절대 셀 좌표의 바닥·벽 타일로 표시합니다.</summary>

        private void RenderChunk(WorldGrid source, BoundsInt tileBounds)
        {
            using (chunkTilemapWriteMarker.Auto())
            {
                TileBase[] floorBlock = new TileBase[source.CellCount];
                TileBase[] wallBlock = new TileBase[source.CellCount];
                PopulateBlocks(source, floorBlock, wallBlock);
                floorTilemap.SetTilesBlock(tileBounds, floorBlock);
                wallTilemap.SetTilesBlock(tileBounds, wallBlock);
            }
        }
        /// <summary>비우기 청크 타일 런타임 상태를 정리합니다.</summary>

        private void ClearChunkTiles(WorldGrid source, BoundsInt tileBounds)
        {
            using (chunkTilemapClearMarker.Auto())
            {
                TileBase[] emptyBlock = new TileBase[source.CellCount];
                floorTilemap.SetTilesBlock(tileBounds, emptyBlock);
                wallTilemap.SetTilesBlock(tileBounds, emptyBlock);
            }
        }
        /// <summary>청크 이후 실패 표시 상태를 저장된 값으로 복원합니다.</summary>

        private void RestoreChunkAfterFailedDisplay(
            WorldChunkCoordinate chunk,
            WorldGrid chunkGrid,
            BoundsInt tileBounds,
            System.Exception renderException)
        {
            try
            {
                ClearChunkTiles(chunkGrid, tileBounds);
                chunkStore?.TrySetDisplayed(chunk, false);
            }
            catch (System.Exception rollbackException)
            {
                chunkStore?.TrySetDisplayed(chunk, true);
                Debug.LogError(
                    $"청크 표시 실패 후 타일을 정리하지 못했습니다: {renderException.Message}; {rollbackException.Message}",
                    this);
                return;
            }

            TryProcessColliderAfterRollback(renderException);
        }
        /// <summary>청크 이후 실패 상태를 저장된 값으로 복원합니다.</summary>

        private void RestoreChunkAfterFailedRemoval(
            WorldChunkCoordinate chunk,
            WorldGrid chunkGrid,
            BoundsInt tileBounds,
            System.Exception removalException)
        {
            try
            {
                RenderChunk(chunkGrid, tileBounds);
            }
            catch (System.Exception rollbackException)
            {
                try
                {
                    ClearChunkTiles(chunkGrid, tileBounds);
                    chunkStore?.TrySetDisplayed(chunk, false);
                }
                catch
                {
                    // 제거와 복구가 모두 실패하면 표시 상태를 유지해 데이터 해제를 막습니다.
                }

                Debug.LogError(
                    $"청크 표시 제거 실패 후 타일을 복원하지 못했습니다: {removalException.Message}; {rollbackException.Message}",
                    this);
                TryProcessColliderAfterRollback(removalException);
                return;
            }

            chunkStore?.TrySetDisplayed(chunk, true);
            TryProcessColliderAfterRollback(removalException);
        }
        /// <summary>처리 충돌체 이후 처리를 시도하고 성공 여부를 반환합니다.</summary>

        private void TryProcessColliderAfterRollback(System.Exception operationException)
        {
            try
            {
                ProcessWallColliderChanges();
            }
            catch (System.Exception colliderException)
            {
                Debug.LogError(
                    $"Tilemap 상태는 복원했지만 벽 Collider 갱신에 실패했습니다: {operationException.Message}; {colliderException.Message}",
                    this);
            }
        }
        /// <summary>대기 중인 벽 Tilemap 변경을 물리 충돌 형상에 반영합니다.</summary>

        private void ProcessWallColliderChanges()
        {
            TilemapCollider2D wallCollider = wallTilemap.GetComponent<TilemapCollider2D>();
            if (wallCollider != null && wallCollider.enabled && wallCollider.hasTilemapChanges)
            {
                using (wallColliderRefreshMarker.Auto())
                {
                    wallCollider.ProcessTilemapChanges();
                }
            }
        }
        /// <summary>Tilemap의 원점·회전·스케일이 Grid 좌표계와 일치하는지 검사합니다.</summary>

        private static bool HasIdentityLocalTransform(Transform tilemapTransform)
        {
            return tilemapTransform.localPosition == Vector3.zero &&
                   Quaternion.Angle(tilemapTransform.localRotation, Quaternion.identity) < 0.001f &&
                   tilemapTransform.localScale == Vector3.one;
        }
        /// <summary>그리드 셀 데이터를 Tilemap 적용용 배열로 변환합니다.</summary>

        private void PopulateBlocks(
            WorldGrid source,
            TileBase[] floorBlock,
            TileBase[] wallBlock)
        {
            int width = source.Width;
            int height = source.Height;

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int index = y * width + x;
                    WorldGridCoordinate coordinate = new WorldGridCoordinate(x, y);

                    if (source.TryGetFloor(coordinate, out WorldFloorData floor))
                    {
                        floorBlock[index] = GetFloorTile(floor.Type);
                    }

                    if (source.TryGetWall(coordinate, out WorldWallData wall))
                    {
                        wallBlock[index] = GetWallTile(wall);
                    }
                }
            }
        }
        /// <summary>바닥과 벽 타일 배열을 각각의 Tilemap에 반영합니다.</summary>

        private void RenderBlocks(WorldGrid source, TileBase[] floorBlock, TileBase[] wallBlock)
        {
            floorTilemap.ClearAllTiles();
            wallTilemap.ClearAllTiles();
            BoundsInt bounds = new BoundsInt(0, 0, 0, source.Width, source.Height, 1);
            floorTilemap.SetTilesBlock(bounds, floorBlock);
            wallTilemap.SetTilesBlock(bounds, wallBlock);
        }
        /// <summary>전체 셀 데이터를 읽어 바닥과 벽 Tilemap을 다시 맞춥니다.</summary>

        private void SynchronizeAllCells()
        {
            TileBase[] floorBlock = new TileBase[gridData.CellCount];
            TileBase[] wallBlock = new TileBase[gridData.CellCount];
            PopulateBlocks(gridData, floorBlock, wallBlock);
            RenderBlocks(gridData, floorBlock, wallBlock);
        }
        /// <summary> 후속 처리를 위해 이벤트 또는 데이터를 연결합니다.</summary>

        private void Subscribe()
        {
            if (gridData != null)
            {
                gridData.CellChanged -= HandleCellChanged;
                gridData.CellChanged += HandleCellChanged;
            }
        }
        /// <summary>해제 이벤트 연결을 해제합니다.</summary>

        private void Unsubscribe()
        {
            if (gridData != null)
            {
                gridData.CellChanged -= HandleCellChanged;
            }
        }
        /// <summary>청크 월드 변경 이벤트를 구독해 표시 갱신을 연결합니다.</summary>

        private void SubscribeToChunks()
        {
            if (chunkStore != null)
            {
                chunkStore.CellChanged -= HandleChunkCellChanged;
                chunkStore.CellChanged += HandleChunkCellChanged;
            }
        }
        /// <summary>해제 에서 청크 이벤트 연결을 해제합니다.</summary>

        private void UnsubscribeFromChunks()
        {
            if (chunkStore != null)
            {
                chunkStore.CellChanged -= HandleChunkCellChanged;
            }
        }
        /// <summary>전체 월드의 변경 셀을 확인하고 해당 타일만 갱신합니다.</summary>

        private void HandleCellChanged(WorldGridChange change)
        {
            if (!isActiveAndEnabled)
            {
                // 비활성 상태에서는 Tilemap을 건드리지 않고, 다시 켤 때 최신 데이터로 전체 동기화합니다.
                needsFullSynchronization = true;
                return;
            }

            if (gridData == null)
            {
                return;
            }

            Vector3Int tileCoordinate = new Vector3Int(change.Coordinate.X, change.Coordinate.Y, 0);
            if (change.Layer == WorldGridLayer.Floor)
            {
                TileBase tile = gridData.TryGetFloor(change.Coordinate, out WorldFloorData floor)
                    ? GetFloorTile(floor.Type)
                    : null;
                SetTileIfChanged(floorTilemap, tileCoordinate, tile);
                return;
            }

            TileBase wallTile = gridData.TryGetWall(change.Coordinate, out WorldWallData wall)
                ? GetWallTile(wall)
                : null;

            // 내구도만 바뀌고 같은 Tile이 유지되는 경우 Tilemap과 Collider를 다시 갱신하지 않습니다.
            SetTileIfChanged(wallTilemap, tileCoordinate, wallTile);
        }
        /// <summary>표시 중인 청크의 변경 셀만 확인해 해당 타일을 갱신합니다.</summary>

        private void HandleChunkCellChanged(WorldCellChange change)
        {
            if (!isActiveAndEnabled)
            {
                needsChunkSynchronization = true;
                return;
            }

            if (chunkStore == null ||
                !chunkStore.TryGetChunkAddress(change.Coordinate, out WorldChunkCoordinate chunk, out _) ||
                !chunkStore.TryGetPresentationState(chunk, out WorldChunkPresentationState presentationState) ||
                presentationState != WorldChunkPresentationState.Displayed ||
                !chunkStore.TryGetReadyGrid(chunk, out WorldGrid source) ||
                !chunkStore.TryGetReadyGridWorldOrigin(chunk, out WorldCellCoordinate gridWorldOrigin) ||
                !TryGetChunkCellTileCoordinate(source, gridWorldOrigin, change.Coordinate, out Vector3Int tileCoordinate))
            {
                return;
            }

            if (change.Layer == WorldGridLayer.Floor)
            {
                TileBase tile = source.TryGetFloor(
                    GetLocalCoordinate(change.Coordinate, gridWorldOrigin),
                    out WorldFloorData floor)
                    ? GetFloorTile(floor.Type)
                    : null;
                SetTileIfChanged(floorTilemap, tileCoordinate, tile);
                return;
            }

            TileBase wallTile = source.TryGetWall(
                GetLocalCoordinate(change.Coordinate, gridWorldOrigin),
                out WorldWallData wall)
                ? GetWallTile(wall)
                : null;

            // 표시 Tile이 실제로 달라진 경우에만 Collider 재구성을 요청합니다.
            if (SetTileIfChanged(wallTilemap, tileCoordinate, wallTile) &&
                change.Kind != WorldGridChangeKind.Damaged)
            {
                ProcessWallColliderChanges();
            }
        }
        /// <summary>절대 셀 좌표를 Tilemap 좌표로 변환하고 유효성을 검사합니다.</summary>

        private bool TryGetChunkCellTileCoordinate(
            WorldGrid source,
            WorldCellCoordinate gridWorldOrigin,
            WorldCellCoordinate worldCell,
            out Vector3Int tileCoordinate)
        {
            tileCoordinate = default;
            WorldGridCoordinate localCoordinate = GetLocalCoordinate(worldCell, gridWorldOrigin);
            if (!source.IsInBounds(localCoordinate) ||
                !source.TryGetCellCenterWorldPosition(localCoordinate, out float centerX, out float centerY))
            {
                return false;
            }

            tileCoordinate = worldGrid.WorldToCell(new Vector3(centerX, centerY, worldGrid.transform.position.z));
            return true;
        }
        /// <summary>절대 셀 좌표에서 청크 그리드의 로컬 좌표를 계산합니다.</summary>

        private static WorldGridCoordinate GetLocalCoordinate(
            WorldCellCoordinate worldCell,
            WorldCellCoordinate gridWorldOrigin)
        {
            return new WorldGridCoordinate(
                (int)((long)worldCell.X - gridWorldOrigin.X),
                (int)((long)worldCell.Y - gridWorldOrigin.Y));
        }
        /// <summary>Tilemap에 이미 같은 타일이 있을 때는 쓰기를 생략합니다.</summary>

        private static bool SetTileIfChanged(Tilemap tilemap, Vector3Int coordinate, TileBase tile)
        {
            if (tilemap.GetTile(coordinate) != tile)
            {
                tilemap.SetTile(coordinate, tile);
                return true;
            }

            return false;
        }
        /// <summary>바닥 종류에 대응하는 Tile 에셋을 반환합니다.</summary>

        private TileBase GetFloorTile(FloorType type)
        {
            switch (type)
            {
                case FloorType.Ground: return groundFloorTile;
                case FloorType.Soil: return soilFloorTile;
                case FloorType.Stone: return stoneFloorTile;
                default: return null;
            }
        }
        /// <summary>벽 종류에 대응하는 Tile 에셋을 반환합니다.</summary>

        private TileBase GetWallTile(WorldWallData wall)
        {
            if (TryGetConfiguredWallTile(wall, out TileBase configuredTile))
            {
                return configuredTile;
            }

            return GetBaseWallTile(wall.Type);
        }

        /// <summary>설정된 Sprite 세트가 있으면 내구도 비율에 맞는 셀별 Tile을 반환합니다.</summary>
        private bool TryGetConfiguredWallTile(WorldWallData wall, out TileBase tile)
        {
            tile = null;
            if (wallTileSpriteSets == null)
            {
                return false;
            }

            WallTileSpriteSet spriteSet = null;
            for (int i = 0; i < wallTileSpriteSets.Length; i++)
            {
                if (wallTileSpriteSets[i] != null && wallTileSpriteSets[i].wallType == wall.Type)
                {
                    spriteSet = wallTileSpriteSets[i];
                    break;
                }
            }

            if (spriteSet == null || spriteSet.damageStageSprites == null ||
                spriteSet.damageStageSprites.Length < 4)
            {
                return false;
            }

            int stage = GetDamageStage(wall.CurrentDurability, wall.MaxDurability);
            Sprite stageSprite = spriteSet.damageStageSprites[stage];
            if (stageSprite == null)
            {
                return false;
            }

            if (!generatedWallTileVariants.TryGetValue(wall.Type, out TileBase[] variants))
            {
                variants = CreateWallTileVariants(spriteSet);
                if (variants == null)
                {
                    return false;
                }

                generatedWallTileVariants.Add(wall.Type, variants);
            }

            tile = variants[stage];
            return tile != null;
        }

        /// <summary>남은 내구도를 75%, 50%, 25% 경계의 균열 단계로 바꿉니다.</summary>
        private static int GetDamageStage(int currentDurability, int maxDurability)
        {
            if ((long)currentDurability * 4 <= maxDurability)
            {
                return 3;
            }

            if ((long)currentDurability * 2 <= maxDurability)
            {
                return 2;
            }

            if ((long)currentDurability * 4 <= (long)maxDurability * 3)
            {
                return 1;
            }

            return 0;
        }

        /// <summary>Sprite별 Tile 복제본을 준비해 원본 타일 에셋과 충돌 설정을 보존합니다.</summary>
        private TileBase[] CreateWallTileVariants(WallTileSpriteSet spriteSet)
        {
            Tile sourceTile = spriteSet.tileTemplate as Tile;
            if (sourceTile == null)
            {
                Debug.LogError($"{spriteSet.wallType}의 균열 표시 원본은 Unity Tile 에셋이어야 합니다.", this);
                return null;
            }

            var variants = new TileBase[4];
            for (int i = 0; i < variants.Length; i++)
            {
                Sprite sprite = spriteSet.damageStageSprites[i];
                if (sprite == null)
                {
                    continue;
                }

                Tile stageTile = Instantiate(sourceTile);
                stageTile.name = $"{sourceTile.name}_{spriteSet.wallType}_Damage{i}_Runtime";
                stageTile.sprite = sprite;
                stageTile.color = Color.white;
                stageTile.transform = GetCellSizedSpriteTransform(sprite);
                stageTile.hideFlags = HideFlags.HideAndDontSave;
                variants[i] = stageTile;
            }

            return variants;
        }

        /// <summary>Import PPU가 셀 크기와 달라도 Sprite가 Tilemap 셀을 채우도록 크기를 보정합니다.</summary>
        private Matrix4x4 GetCellSizedSpriteTransform(Sprite sprite)
        {
            Vector2 spriteSize = sprite.bounds.size;
            if (spriteSize.x <= 0f || spriteSize.y <= 0f)
            {
                return Matrix4x4.identity;
            }

            Vector3 scale = new Vector3(
                worldGrid.cellSize.x / spriteSize.x,
                worldGrid.cellSize.y / spriteSize.y,
                1f);
            return Matrix4x4.Scale(scale);
        }

        /// <summary>균열 Sprite 세트가 없는 벽은 기존 Tile 및 광물 색상 처리로 표시합니다.</summary>
        private TileBase GetBaseWallTile(WallType type)
        {
            switch (type)
            {
                case WallType.Soil: return soilWallTile;
                case WallType.Stone: return stoneWallTile;
                case WallType.CopperOre:
                    return GetColoredOreTile(
                        copperOreWallTile != null ? copperOreWallTile : stoneWallTile,
                        ref generatedCopperOreWallTile,
                        CopperOreColor,
                        "CopperOre");
                case WallType.IronOre:
                    return GetColoredOreTile(
                        ironOreWallTile != null ? ironOreWallTile : stoneWallTile,
                        ref generatedIronOreWallTile,
                        IronOreColor,
                        "IronOre");
                default: return (int)type > (int)WallType.Stone ? stoneWallTile : null;
            }
        }
        /// <summary>바탕 벽 Tile에 광물별 색상 표현을 적용한 Tile을 반환합니다.</summary>

        private TileBase GetColoredOreTile(
            TileBase source,
            ref TileBase cachedTile,
            Color32 color,
            string oreName)
        {
            if (source == null || cachedTile != null)
            {
                return cachedTile != null ? cachedTile : source;
            }

            // Tile 복제본은 Sprite와 ColliderType을 그대로 유지하면서 색만 바꾸므로
            // 공유 돌벽 에셋과 일반 돌벽의 외형·충돌 설정은 영향을 받지 않습니다.
            Tile sourceTile = source as Tile;
            if (sourceTile == null)
            {
                Debug.LogError($"{oreName} 표시용 원본은 Unity Tile 에셋이어야 합니다.", this);
                return source;
            }

            Tile coloredTile = Instantiate(sourceTile);
            coloredTile.name = $"{sourceTile.name}_{oreName}_Runtime";
            coloredTile.color = color;
            coloredTile.hideFlags = HideFlags.HideAndDontSave;
            cachedTile = coloredTile;
            return cachedTile;
        }
        /// <summary>생성된 타일 데이터를 제거하고 관련 상태를 정리합니다.</summary>

        private void DestroyGeneratedTile(ref TileBase tile)
        {
            if (tile == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Destroy(tile);
            }
            else
            {
                DestroyImmediate(tile);
            }

            tile = null;
        }
    }
}
