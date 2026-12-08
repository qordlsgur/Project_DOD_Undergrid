using System.Reflection;
using NUnit.Framework;
using Prohect_DOD_Undergird.DOD.World;
using Prohect_DOD_Undergird.World;
using UnityEngine;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

namespace Prohect_DOD_Undergird.World.Tests
{
    /// <summary>
    /// DOD 셀과 Tilemap 사이의 초기 동기화 및 변경 셀 갱신을 검증합니다.
    /// </summary>
    public sealed class WorldGridTilemapViewTests
    {
        private GameObject gridObject;
        private Tilemap floorTilemap;
        private Tilemap wallTilemap;
        private WorldGridTilemapView view;
        private TileBase groundTile;
        private TileBase soilFloorTile;
        private TileBase stoneFloorTile;
        private TileBase soilWallTile;
        private TileBase stoneWallTile;
        private Texture2D damageSpriteTexture;
        private Sprite[] stoneDamageSprites;
        /// <summary>각 테스트가 독립적으로 실행되도록 필요한 데이터와 객체를 준비합니다.</summary>

        [SetUp]
        public void SetUp()
        {
            gridObject = new GameObject("Test Grid", typeof(Grid));
            Grid grid = gridObject.GetComponent<Grid>();
            grid.cellSize = Vector3.one;
            grid.transform.position = new Vector3(-2f, -2f, 0f);

            floorTilemap = CreateTilemap("Floor", gridObject.transform, false);
            wallTilemap = CreateTilemap("Wall", gridObject.transform, true);
            view = gridObject.AddComponent<WorldGridTilemapView>();

            groundTile = CreateTile(Tile.ColliderType.None);
            soilFloorTile = CreateTile(Tile.ColliderType.None);
            stoneFloorTile = CreateTile(Tile.ColliderType.None);
            soilWallTile = CreateTile(Tile.ColliderType.Grid);
            stoneWallTile = CreateTile(Tile.ColliderType.Grid);

            SetField("worldGrid", grid);
            SetField("floorTilemap", floorTilemap);
            SetField("wallTilemap", wallTilemap);
            SetField("groundFloorTile", groundTile);
            SetField("soilFloorTile", soilFloorTile);
            SetField("stoneFloorTile", stoneFloorTile);
            SetField("soilWallTile", soilWallTile);
            SetField("stoneWallTile", stoneWallTile);
        }
        /// <summary>테스트에서 생성한 객체와 임시 상태를 정리합니다.</summary>

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(gridObject);
            if (stoneDamageSprites != null)
            {
                for (int i = 0; i < stoneDamageSprites.Length; i++)
                {
                    Object.DestroyImmediate(stoneDamageSprites[i]);
                }
            }

            if (damageSpriteTexture != null)
            {
                Object.DestroyImmediate(damageSpriteTexture);
            }

            Object.DestroyImmediate(groundTile);
            Object.DestroyImmediate(soilFloorTile);
            Object.DestroyImmediate(stoneFloorTile);
            Object.DestroyImmediate(soilWallTile);
            Object.DestroyImmediate(stoneWallTile);
        }

        /// <summary>내구도 구간에 따라 해당 셀의 Tile만 균열 Sprite로 바꾸고 충돌 설정을 유지하는지 검증합니다.</summary>
        [Test]
        public void DamageStages_UpdateOnlyDamagedCellAndPreserveWallCollider()
        {
            WorldGrid grid = CreateGroundGrid(4, 4);
            var damagedCoordinate = new WorldGridCoordinate(1, 1);
            var untouchedCoordinate = new WorldGridCoordinate(2, 1);
            Assert.IsTrue(grid.TryPlaceWall(damagedCoordinate, WallType.Stone, 10));
            Assert.IsTrue(grid.TryPlaceWall(untouchedCoordinate, WallType.Stone, 10));
            ConfigureStoneDamageSprites();

            Assert.IsTrue(view.Initialize(grid));
            TileBase normalTile = wallTilemap.GetTile(new Vector3Int(1, 1, 0));
            TileBase untouchedTile = wallTilemap.GetTile(new Vector3Int(2, 1, 0));
            Assert.AreSame(stoneDamageSprites[0], ((Tile)normalTile).sprite);
            Assert.AreSame(normalTile, untouchedTile);

            Assert.IsTrue(grid.TryDamageWall(damagedCoordinate, 3, out _, out bool wasDestroyed));
            Assert.IsFalse(wasDestroyed);
            TileBase crackOneTile = wallTilemap.GetTile(new Vector3Int(1, 1, 0));
            Assert.AreSame(stoneDamageSprites[1], ((Tile)crackOneTile).sprite);
            Assert.AreSame(untouchedTile, wallTilemap.GetTile(new Vector3Int(2, 1, 0)));
            Assert.AreEqual(Tile.ColliderType.Grid, ((Tile)crackOneTile).colliderType);

            Assert.IsTrue(grid.TryDamageWall(damagedCoordinate, 3, out _, out wasDestroyed));
            Assert.IsFalse(wasDestroyed);
            Assert.AreSame(stoneDamageSprites[2], ((Tile)wallTilemap.GetTile(new Vector3Int(1, 1, 0))).sprite);

            Assert.IsTrue(grid.TryDamageWall(damagedCoordinate, 2, out _, out wasDestroyed));
            Assert.IsFalse(wasDestroyed);
            Assert.AreSame(stoneDamageSprites[3], ((Tile)wallTilemap.GetTile(new Vector3Int(1, 1, 0))).sprite);
            Assert.AreSame(untouchedTile, wallTilemap.GetTile(new Vector3Int(2, 1, 0)));
        }

        /// <summary>청크 모드에서도 한 셀의 피해 단계만 바뀌고 이웃 청크 데이터를 건드리지 않는지 검증합니다.</summary>
        [Test]
        public void ChunkDamageStages_UpdateOnlyChangedTile()
        {
            // 테스트 Grid와 같은 원점을 사용해 절대 셀 좌표와 Tilemap 셀 좌표를 일치시킵니다.
            var store = new WorldChunkStore(new WorldCellBounds(0, 0, 4, 4), 4, 1f, 1f, -2f, -2f);
            WorldChunkCoordinate chunk = new WorldChunkCoordinate(0, 0);
            WorldGrid chunkGrid = CreateReadyChunk(store, chunk, new WorldGridCoordinate(1, 1));
            var untouchedCoordinate = new WorldGridCoordinate(2, 1);
            Assert.IsTrue(chunkGrid.TryPlaceWall(untouchedCoordinate, WallType.Stone, 10));
            ConfigureStoneDamageSprites();

            Assert.IsTrue(view.InitializeChunks(store));
            Assert.IsTrue(view.TryDisplayChunk(chunk));
            TileBase untouchedTile = wallTilemap.GetTile(new Vector3Int(2, 1, 0));

            Assert.IsTrue(chunkGrid.TryDamageWall(new WorldGridCoordinate(1, 1), 3, out _, out bool wasDestroyed));
            Assert.IsFalse(wasDestroyed);

            TileBase damagedTile = wallTilemap.GetTile(new Vector3Int(1, 1, 0));
            Assert.AreSame(stoneDamageSprites[1], ((Tile)damagedTile).sprite);
            Assert.AreSame(untouchedTile, wallTilemap.GetTile(new Vector3Int(2, 1, 0)));
        }

        /// <summary>테스트 벽에 사용할 4단계 Sprite와 종류별 표시 설정을 구성합니다.</summary>
        private void ConfigureStoneDamageSprites()
        {
            damageSpriteTexture = new Texture2D(4, 1, TextureFormat.RGBA32, false);
            damageSpriteTexture.SetPixels(new[] { Color.white, Color.gray, Color.red, Color.blue });
            damageSpriteTexture.Apply();
            stoneDamageSprites = new Sprite[4];
            for (int i = 0; i < stoneDamageSprites.Length; i++)
            {
                stoneDamageSprites[i] = Sprite.Create(
                    damageSpriteTexture,
                    new Rect(i, 0, 1, 1),
                    new Vector2(0.5f, 0.5f),
                    1f);
            }

            SetField("wallTileSpriteSets", new[]
            {
                new WorldGridTilemapView.WallTileSpriteSet
                {
                    wallType = WallType.Stone,
                    tileTemplate = stoneWallTile,
                    damageStageSprites = stoneDamageSprites
                }
            });
        }
        /// <summary>이 테스트는 <c>Initialize_RendersInitialBlocksAndAppliesOnlyChangedWallTiles</c> 시나리오의 기대 동작을 검증합니다.</summary>

        [Test]
        public void Initialize_RendersInitialBlocksAndAppliesOnlyChangedWallTiles()
        {
            var grid = new WorldGrid(4, 4, 1f, 1f, -2f, -2f);
            for (int y = 0; y < grid.Height; y++)
            {
                for (int x = 0; x < grid.Width; x++)
                {
                    Assert.IsTrue(grid.TryPlaceFloor(new WorldGridCoordinate(x, y), FloorType.Ground));
                }
            }

            var wallCoordinate = new WorldGridCoordinate(3, 3);
            Assert.IsTrue(grid.TryPlaceWall(wallCoordinate, WallType.Stone, 10));

            Assert.IsTrue(view.Initialize(grid));
            Assert.AreSame(groundTile, floorTilemap.GetTile(new Vector3Int(0, 0, 0)));
            Assert.AreSame(stoneWallTile, wallTilemap.GetTile(new Vector3Int(3, 3, 0)));
            Assert.IsNotNull(wallTilemap.GetComponent<TilemapCollider2D>());
            Assert.IsNull(floorTilemap.GetComponent<TilemapCollider2D>());

            Assert.IsTrue(grid.TryDamageWall(wallCoordinate, 1, out _, out bool wasDestroyed));
            Assert.IsFalse(wasDestroyed);
            Assert.AreSame(stoneWallTile, wallTilemap.GetTile(new Vector3Int(3, 3, 0)));

            Assert.IsTrue(grid.TryDamageWall(wallCoordinate, 9, out _, out wasDestroyed));
            Assert.IsTrue(wasDestroyed);
            Assert.IsNull(wallTilemap.GetTile(new Vector3Int(3, 3, 0)));
            Assert.AreSame(groundTile, floorTilemap.GetTile(new Vector3Int(3, 3, 0)));
            Assert.IsTrue(grid.IsWalkable(wallCoordinate));
        }
        /// <summary>이 테스트는 <c>CellChanged_AppliesWallPlacementAfterInitialSynchronization</c> 시나리오의 기대 동작을 검증합니다.</summary>

        [Test]
        public void CellChanged_AppliesWallPlacementAfterInitialSynchronization()
        {
            WorldGrid grid = CreateGroundGrid(4, 4);

            Assert.IsTrue(view.Initialize(grid));
            var coordinate = new WorldGridCoordinate(2, 1);
            Assert.IsTrue(grid.TryPlaceWall(coordinate, WallType.Soil, 5));
            Assert.AreSame(soilWallTile, wallTilemap.GetTile(new Vector3Int(2, 1, 0)));
        }
        /// <summary>이 테스트는 <c>Reactivate_AppliesChangesMadeWhileViewWasDisabled</c> 시나리오의 기대 동작을 검증합니다.</summary>

        [Test]
        public void Reactivate_AppliesChangesMadeWhileViewWasDisabled()
        {
            WorldGrid grid = CreateGroundGrid(4, 4);
            Assert.IsTrue(view.Initialize(grid));

            view.enabled = false;
            var coordinate = new WorldGridCoordinate(2, 2);
            Assert.IsTrue(grid.TryPlaceWall(coordinate, WallType.Stone, 8));
            Assert.IsNull(wallTilemap.GetTile(new Vector3Int(2, 2, 0)));

            view.enabled = true;

            Assert.AreSame(stoneWallTile, wallTilemap.GetTile(new Vector3Int(2, 2, 0)));
        }
        /// <summary>이 테스트는 <c>Reinitialize_WithSmallerWorld_ClearsTilesOutsideNewBounds</c> 시나리오의 기대 동작을 검증합니다.</summary>

        [Test]
        public void Reinitialize_WithSmallerWorld_ClearsTilesOutsideNewBounds()
        {
            WorldGrid largerGrid = CreateGroundGrid(4, 4);
            var oldWallCoordinate = new WorldGridCoordinate(3, 3);
            Assert.IsTrue(largerGrid.TryPlaceWall(oldWallCoordinate, WallType.Stone, 8));
            Assert.IsTrue(view.Initialize(largerGrid));
            Assert.AreSame(groundTile, floorTilemap.GetTile(new Vector3Int(3, 3, 0)));
            Assert.AreSame(stoneWallTile, wallTilemap.GetTile(new Vector3Int(3, 3, 0)));

            WorldGrid smallerGrid = CreateGroundGrid(2, 2);
            Assert.IsTrue(view.Initialize(smallerGrid));

            Assert.AreSame(groundTile, floorTilemap.GetTile(new Vector3Int(1, 1, 0)));
            Assert.IsNull(floorTilemap.GetTile(new Vector3Int(3, 3, 0)));
            Assert.IsNull(wallTilemap.GetTile(new Vector3Int(3, 3, 0)));

            Assert.IsTrue(largerGrid.TryPlaceWall(new WorldGridCoordinate(2, 2), WallType.Soil, 3));
            Assert.IsNull(wallTilemap.GetTile(new Vector3Int(2, 2, 0)));
        }
        /// <summary>이 테스트는 <c>Initialize_InvalidSource_PreservesCurrentViewAndSubscription</c> 시나리오의 기대 동작을 검증합니다.</summary>

        [Test]
        public void Initialize_InvalidSource_PreservesCurrentViewAndSubscription()
        {
            WorldGrid grid = CreateGroundGrid(4, 4);
            Assert.IsTrue(view.Initialize(grid));

            Assert.IsFalse(view.Initialize(null));
            Assert.AreSame(groundTile, floorTilemap.GetTile(new Vector3Int(0, 0, 0)));

            var coordinate = new WorldGridCoordinate(1, 1);
            Assert.IsTrue(grid.TryPlaceWall(coordinate, WallType.Stone, 5));
            Assert.AreSame(stoneWallTile, wallTilemap.GetTile(new Vector3Int(1, 1, 0)));
        }
        /// <summary>이 테스트는 <c>InitializeChunks_RendersNegativeAndPartialChunksAtGridWorldPositions</c> 시나리오의 기대 동작을 검증합니다.</summary>

        [Test]
        public void InitializeChunks_RendersNegativeAndPartialChunksAtGridWorldPositions()
        {
            var bounds = new WorldCellBounds(-3, -3, 2, 2);
            var store = new WorldChunkStore(bounds, 4, 1f, 1f);
            WorldChunkCoordinate negativeChunk = new WorldChunkCoordinate(-1, -1);
            WorldChunkCoordinate positiveChunk = new WorldChunkCoordinate(0, 0);
            CreateReadyChunk(store, negativeChunk, new WorldGridCoordinate(1, 1));
            CreateReadyChunk(store, positiveChunk, new WorldGridCoordinate(1, 1));

            Assert.IsTrue(view.InitializeChunks(store));
            Assert.IsTrue(view.TryDisplayChunk(negativeChunk));
            Assert.IsTrue(view.TryDisplayChunk(positiveChunk));

            Assert.AreSame(groundTile, floorTilemap.GetTile(new Vector3Int(-1, -1, 0)));
            Assert.AreSame(stoneWallTile, wallTilemap.GetTile(new Vector3Int(0, 0, 0)));
            Assert.AreSame(groundTile, floorTilemap.GetTile(new Vector3Int(2, 2, 0)));
            Assert.AreSame(stoneWallTile, wallTilemap.GetTile(new Vector3Int(3, 3, 0)));
        }
        /// <summary>이 테스트는 <c>RemovingChunkDisplay_PreservesNeighborAndAllowsRedisplayBeforeUnload</c> 시나리오의 기대 동작을 검증합니다.</summary>

        [Test]
        public void RemovingChunkDisplay_PreservesNeighborAndAllowsRedisplayBeforeUnload()
        {
            var store = new WorldChunkStore(new WorldCellBounds(-2, -2, 2, 2), 2, 1f, 1f);
            WorldChunkCoordinate leftChunk = new WorldChunkCoordinate(-1, -1);
            WorldChunkCoordinate rightChunk = new WorldChunkCoordinate(0, -1);
            CreateReadyChunk(store, leftChunk, new WorldGridCoordinate(0, 0));
            CreateReadyChunk(store, rightChunk, new WorldGridCoordinate(0, 0));
            Assert.IsTrue(view.InitializeChunks(store));

            Assert.IsTrue(view.TryDisplayChunk(leftChunk));
            Assert.IsTrue(view.TryDisplayChunk(rightChunk));
            Assert.IsFalse(store.TryUnloadChunk(leftChunk));
            Assert.IsTrue(view.TryRemoveChunkDisplay(leftChunk));

            Assert.IsNull(floorTilemap.GetTile(new Vector3Int(0, 0, 0)));
            Assert.IsNull(wallTilemap.GetTile(new Vector3Int(0, 0, 0)));
            Assert.AreSame(groundTile, floorTilemap.GetTile(new Vector3Int(2, 0, 0)));
            Assert.AreSame(stoneWallTile, wallTilemap.GetTile(new Vector3Int(2, 0, 0)));
            Assert.IsTrue(view.TryDisplayChunk(leftChunk));
            Assert.AreSame(stoneWallTile, wallTilemap.GetTile(new Vector3Int(0, 0, 0)));
            Assert.IsTrue(view.TryRemoveChunkDisplay(leftChunk));
            Assert.IsTrue(store.TryUnloadChunk(leftChunk));
        }
        /// <summary>이 테스트는 <c>ChunkChanges_UpdateDisplayedOnlyAndHiddenChunkUsesLatestDataOnDisplay</c> 시나리오의 기대 동작을 검증합니다.</summary>

        [Test]
        public void ChunkChanges_UpdateDisplayedOnlyAndHiddenChunkUsesLatestDataOnDisplay()
        {
            var store = new WorldChunkStore(new WorldCellBounds(-2, -2, 2, 2), 2, 1f, 1f);
            WorldChunkCoordinate displayedChunk = new WorldChunkCoordinate(-1, -1);
            WorldChunkCoordinate hiddenChunk = new WorldChunkCoordinate(0, -1);
            CreateReadyChunk(store, displayedChunk, new WorldGridCoordinate(0, 0));
            CreateReadyChunk(store, hiddenChunk, null);
            Assert.IsTrue(view.InitializeChunks(store));
            Assert.IsTrue(view.TryDisplayChunk(displayedChunk));
            var world = new WorldGridWorld(store);

            Assert.IsTrue(world.TryDamageWall(
                new WorldCellCoordinate(-2, -2),
                10,
                out _,
                out bool wasDestroyed,
                out _));
            Assert.IsTrue(wasDestroyed);
            Assert.IsNull(wallTilemap.GetTile(new Vector3Int(0, 0, 0)));
            Assert.AreSame(groundTile, floorTilemap.GetTile(new Vector3Int(0, 0, 0)));

            Assert.IsTrue(world.TryPlaceWall(new WorldCellCoordinate(0, -2), WallType.Soil, 6, out _));
            Assert.IsNull(wallTilemap.GetTile(new Vector3Int(2, 0, 0)));
            Assert.IsTrue(view.TryDisplayChunk(hiddenChunk));
            Assert.AreSame(soilWallTile, wallTilemap.GetTile(new Vector3Int(2, 0, 0)));
        }
        /// <summary>이 테스트는 <c>TryDisplayChunk_RejectsQueuedDataAndIsIdempotentWhenReady</c> 시나리오의 기대 동작을 검증합니다.</summary>

        [Test]
        public void TryDisplayChunk_RejectsQueuedDataAndIsIdempotentWhenReady()
        {
            var store = new WorldChunkStore(new WorldCellBounds(-2, -2, 2, 2), 2, 1f, 1f);
            WorldChunkCoordinate chunk = new WorldChunkCoordinate(-1, -1);
            Assert.IsTrue(store.TryQueueChunk(chunk));
            Assert.IsTrue(view.InitializeChunks(store));
            Assert.IsFalse(view.TryDisplayChunk(chunk));

            CreateReadyChunk(store, chunk, new WorldGridCoordinate(0, 0));
            Assert.IsTrue(view.TryDisplayChunk(chunk));
            Assert.IsTrue(view.TryDisplayChunk(chunk));
            Assert.AreEqual(WorldChunkPresentationState.Displayed, GetPresentationState(store, chunk));
            Assert.IsTrue(view.TryRemoveChunkDisplay(chunk));
            Assert.IsTrue(view.TryRemoveChunkDisplay(chunk));
            Assert.AreEqual(WorldChunkPresentationState.NotDisplayed, GetPresentationState(store, chunk));
        }
        /// <summary>이 테스트는 <c>InitializeChunks_WhenDisabled_DefersSynchronizationUntilEnabled</c> 시나리오의 기대 동작을 검증합니다.</summary>

        [Test]
        public void InitializeChunks_WhenDisabled_DefersSynchronizationUntilEnabled()
        {
            var store = new WorldChunkStore(new WorldCellBounds(-2, -2, 2, 2), 2, 1f, 1f);
            WorldChunkCoordinate chunk = new WorldChunkCoordinate(-1, -1);
            CreateReadyChunk(store, chunk, new WorldGridCoordinate(0, 0));
            Assert.IsTrue(store.TrySetDisplayed(chunk, true));

            view.enabled = false;
            Assert.IsTrue(view.InitializeChunks(store));
            Assert.IsNull(floorTilemap.GetTile(new Vector3Int(0, 0, 0)));

            view.enabled = true;

            Assert.AreSame(groundTile, floorTilemap.GetTile(new Vector3Int(0, 0, 0)));
            Assert.AreSame(stoneWallTile, wallTilemap.GetTile(new Vector3Int(0, 0, 0)));
        }
        /// <summary>테스트에서 사용할 바닥 그리드 객체를 만들고 설정합니다.</summary>

        private static WorldGrid CreateGroundGrid(int width, int height)
        {
            var grid = new WorldGrid(width, height, 1f, 1f, -2f, -2f);
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    Assert.IsTrue(grid.TryPlaceFloor(new WorldGridCoordinate(x, y), FloorType.Ground));
                }
            }

            return grid;
        }
        /// <summary>테스트에서 사용할 준비 청크 객체를 만들고 설정합니다.</summary>

        private WorldGrid CreateReadyChunk(
            WorldChunkStore store,
            WorldChunkCoordinate chunk,
            WorldGridCoordinate? wallCoordinate)
        {
            WorldChunkDataState dataState = store.GetDataState(chunk);
            if (dataState == WorldChunkDataState.Unloaded || dataState == WorldChunkDataState.Failed)
            {
                Assert.IsTrue(store.TryQueueChunk(chunk));
            }
            else
            {
                Assert.AreEqual(WorldChunkDataState.Queued, dataState);
            }

            Assert.IsTrue(store.TryBeginGeneration(chunk, out WorldGrid chunkGrid));
            for (int y = 0; y < chunkGrid.Height; y++)
            {
                for (int x = 0; x < chunkGrid.Width; x++)
                {
                    Assert.IsTrue(chunkGrid.TryPlaceFloor(new WorldGridCoordinate(x, y), FloorType.Ground));
                }
            }

            if (wallCoordinate.HasValue)
            {
                Assert.IsTrue(chunkGrid.TryPlaceWall(wallCoordinate.Value, WallType.Stone, 10));
            }

            Assert.IsTrue(store.TryMarkReady(chunk));
            return chunkGrid;
        }
        /// <summary>테스트에서 확인할 표시 상태 값을 조회합니다.</summary>

        private static WorldChunkPresentationState GetPresentationState(
            WorldChunkStore store,
            WorldChunkCoordinate chunk)
        {
            Assert.IsTrue(store.TryGetPresentationState(chunk, out WorldChunkPresentationState state));
            return state;
        }
        /// <summary>테스트에서 사용할 타일맵 객체를 만들고 설정합니다.</summary>

        private static Tilemap CreateTilemap(string objectName, Transform parent, bool addCollider)
        {
            var tilemapObject = new GameObject(objectName, typeof(Tilemap), typeof(TilemapRenderer));
            tilemapObject.transform.SetParent(parent, false);
            if (addCollider)
            {
                tilemapObject.AddComponent<TilemapCollider2D>();
            }

            return tilemapObject.GetComponent<Tilemap>();
        }
        /// <summary>테스트에서 사용할 타일 객체를 만들고 설정합니다.</summary>

        private static Tile CreateTile(Tile.ColliderType colliderType)
        {
            Tile tile = ScriptableObject.CreateInstance<Tile>();
            tile.colliderType = colliderType;
            return tile;
        }
        /// <summary>테스트 대상의 비공개 설정값을 Reflection으로 지정합니다.</summary>

        private void SetField(string fieldName, object value)
        {
            FieldInfo field = typeof(WorldGridTilemapView).GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field, $"{fieldName} 필드를 찾을 수 없습니다.");
            field.SetValue(view, value);
        }
    }
}
