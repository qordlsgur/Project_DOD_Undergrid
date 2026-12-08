using System.Collections;
using System.Reflection;
using NUnit.Framework;
using Prohect_DOD_Undergird.DOD.World;
using Prohect_DOD_Undergird.World;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

namespace Prohect_DOD_Undergird.World.Tests
{
    /// <summary>
    /// 채굴 피해가 WorldGrid 이벤트를 거쳐 Tilemap과 벽 Collider에 반영되는지 검증합니다.
    /// </summary>
    public sealed class PlayerMiningPlayModeTests
    {
        private GameObject gridObject;
        private GameObject playerObject;
        private GameObject cameraObject;
        private Tilemap floorTilemap;
        private Tilemap wallTilemap;
        private Tile groundTile;
        private Tile wallTile;
        private Sprite tileSprite;
        private Texture2D tileTexture;
        private WorldMiningToolData toolData;
        private WorldMiningToolData fasterToolData;
        private float previousTimeScale;
        /// <summary>이 테스트는 <c>MiningWall_RemovesWallTileAndColliderAndPreservesFloor</c> 시나리오의 기대 동작을 검증합니다.</summary>

        [UnityTest]
        public IEnumerator MiningWall_RemovesWallTileAndColliderAndPreservesFloor()
        {
            BeginTimeTracking();
            CreateWorld();
            WorldGrid gridData = CreateGrid();
            Assert.IsTrue(gridData.TryPlaceWall(new WorldGridCoordinate(1, 0), WallType.Stone, 10));
            WorldGridTilemapView view = gridObject.GetComponent<WorldGridTilemapView>();
            Assert.IsTrue(view.Initialize(gridData));

            PlayerMiningController miningController = CreatePlayer();
            Assert.IsTrue(miningController.Initialize(gridData));
            toolData = ScriptableObject.CreateInstance<WorldMiningToolData>();
            SetToolField("miningPower", 10);
            SetToolField("miningInterval", 0.5f);
            SetToolField("miningRange", 1.5f);
            miningController.SetEquippedTool(toolData);

            Vector3Int wallCell = new Vector3Int(1, 0, 0);
            Assert.AreSame(wallTile, wallTilemap.GetTile(wallCell));
            Assert.IsTrue(miningController.TryMineAtWorldPosition(new Vector2(1.5f, 0.5f)));
            Assert.IsNull(wallTilemap.GetTile(wallCell));
            Assert.AreSame(groundTile, floorTilemap.GetTile(wallCell));
            Assert.IsTrue(gridData.IsWalkable(new WorldGridCoordinate(1, 0)));

            Physics2D.SyncTransforms();
            yield return new WaitForFixedUpdate();

            Assert.IsNull(
                Physics2D.OverlapPoint(new Vector2(1.5f, 0.5f)),
                "채굴된 벽 셀에는 충돌 Collider가 남아 있으면 안 됩니다.");
        }
        /// <summary>이 테스트는 <c>MiningSoilAndStone_AwardsMatchingResourcesAfterDestruction</c> 시나리오의 기대 동작을 검증합니다.</summary>

        [UnityTest]
        public IEnumerator MiningSoilAndStone_AwardsMatchingResourcesAfterDestruction()
        {
            BeginTimeTracking();
            CreateWorld();
            WorldGrid gridData = CreateGrid();
            Assert.IsTrue(gridData.TryPlaceWall(new WorldGridCoordinate(1, 0), WallType.Stone, 4));
            Assert.IsTrue(gridData.TryPlaceWall(new WorldGridCoordinate(2, 0), WallType.Soil, 4));
            Assert.IsTrue(gridObject.GetComponent<WorldGridTilemapView>().Initialize(gridData));

            PlayerMiningController miningController = CreatePlayer();
            Assert.IsTrue(miningController.Initialize(gridData));
            toolData = CreateTool(4, 0.5f, 3f);
            miningController.SetEquippedTool(toolData);

            Assert.AreEqual(0, miningController.ResourceInventory.GetAmount(WorldResourceType.Dirt));
            Assert.AreEqual(0, miningController.ResourceInventory.GetAmount(WorldResourceType.Stone));
            Assert.IsTrue(miningController.TryMineAtWorldPosition(new Vector2(1.5f, 0.5f)));
            Assert.AreEqual(1, miningController.ResourceInventory.GetAmount(WorldResourceType.Stone));
            Assert.IsTrue(miningController.TryMineAtWorldPosition(new Vector2(2.5f, 0.5f)));
            Assert.AreEqual(1, miningController.ResourceInventory.GetAmount(WorldResourceType.Dirt));
            Assert.IsFalse(miningController.TryMineAtWorldPosition(new Vector2(1.5f, 0.5f)));
            Assert.AreEqual(1, miningController.ResourceInventory.GetAmount(WorldResourceType.Stone));

            yield return null;
        }
        /// <summary>이 테스트는 <c>HandlePrimaryAction_UsesEquippedToolMiningInterval</c> 시나리오의 기대 동작을 검증합니다.</summary>

        [UnityTest]
        public IEnumerator HandlePrimaryAction_UsesEquippedToolMiningInterval()
        {
            BeginTimeTracking();
            CreateWorld();
            WorldGrid gridData = CreateGrid();
            Assert.IsTrue(gridData.TryPlaceWall(new WorldGridCoordinate(1, 0), WallType.Stone, 10));
            Assert.IsTrue(gridObject.GetComponent<WorldGridTilemapView>().Initialize(gridData));
            PlayerMiningController miningController = CreatePlayer();
            Assert.IsTrue(miningController.Initialize(gridData));
            toolData = CreateTool(1, 0.35f, 1.5f);
            miningController.SetEquippedTool(toolData);
            Camera camera = CreateCamera();
            SetField(miningController, "miningCamera", camera);
            Vector3 mouseScreenPosition = camera.WorldToScreenPoint(new Vector3(1.5f, 0.5f, 0f));

            Assert.IsTrue(miningController.HandlePrimaryAction(true, mouseScreenPosition));
            Assert.IsTrue(miningController.HandlePrimaryAction(true, mouseScreenPosition));
            Assert.AreEqual(9, GetWall(gridData).CurrentDurability, "쿨다운 중에는 추가 피해가 없어야 합니다.");
            Assert.IsFalse(miningController.HandlePrimaryAction(false, mouseScreenPosition));
            Assert.IsTrue(miningController.HandlePrimaryAction(true, mouseScreenPosition));
            Assert.AreEqual(9, GetWall(gridData).CurrentDurability,
                "마우스를 놓았다 다시 눌러도 기존 채굴 간격을 초기화하면 안 됩니다.");

            yield return new WaitForSeconds(0.4f);
            Assert.IsTrue(miningController.HandlePrimaryAction(true, mouseScreenPosition));
            Assert.AreEqual(8, GetWall(gridData).CurrentDurability);

            fasterToolData = ScriptableObject.CreateInstance<WorldMiningToolData>();
            SetToolField(fasterToolData, "miningPower", 1);
            SetToolField(fasterToolData, "miningInterval", 0.05f);
            SetToolField(fasterToolData, "miningRange", 1.5f);
            miningController.SetEquippedTool(fasterToolData);
            Assert.IsTrue(miningController.HandlePrimaryAction(true, mouseScreenPosition));
            Assert.AreEqual(8, GetWall(gridData).CurrentDurability,
                "장비를 바꾸어도 이전 채굴 주기가 끝나기 전에 타격하면 안 됩니다.");

            yield return new WaitForSeconds(0.4f);
            Assert.IsTrue(miningController.HandlePrimaryAction(true, mouseScreenPosition));
            Assert.AreEqual(7, GetWall(gridData).CurrentDurability,
                "기존 주기가 끝난 뒤 새 곡괭이의 피해량을 적용해야 합니다.");

            yield return new WaitForSeconds(0.1f);
            Assert.IsTrue(miningController.HandlePrimaryAction(true, mouseScreenPosition));
            Assert.AreEqual(6, GetWall(gridData).CurrentDurability,
                "새 곡괭이의 채굴 간격은 기존 타격 이후부터 적용해야 합니다.");
        }

        /// <summary>예약 타격이 도구와 대상을 고정하고 임팩트 전에는 피해를 적용하지 않는지 검증합니다.</summary>
        [UnityTest]
        public IEnumerator ScheduledMiningHit_UsesOriginalToolAndTargetAtImpactTime()
        {
            BeginTimeTracking();
            CreateWorld();
            WorldGrid gridData = CreateGrid();
            Assert.IsTrue(gridData.TryPlaceWall(new WorldGridCoordinate(1, 0), WallType.Stone, 10));
            Assert.IsTrue(gridData.TryPlaceWall(new WorldGridCoordinate(2, 0), WallType.Stone, 10));
            Assert.IsTrue(gridObject.GetComponent<WorldGridTilemapView>().Initialize(gridData));

            PlayerMiningController miningController = CreatePlayer();
            Assert.IsTrue(miningController.Initialize(gridData));
            toolData = CreateTool(2, 0.5f, 3f);
            miningController.SetEquippedTool(toolData);
            miningController.SetMiningImpactDelay(0.16f);
            bool impactStarted = false;
            bool wallChangedAfterImpactStarted = false;
            float scheduledImpactTime = -1f;
            miningController.MiningImpactStarting += () => impactStarted = true;
            miningController.MiningActionScheduled += (_, impactTime) => scheduledImpactTime = impactTime;
            gridData.CellChanged += _ => wallChangedAfterImpactStarted = impactStarted;
            Camera camera = CreateCamera();
            SetField(miningController, "miningCamera", camera);
            Vector3 firstWallScreenPosition = camera.WorldToScreenPoint(new Vector3(1.5f, 0.5f, 0f));
            Vector3 secondWallScreenPosition = camera.WorldToScreenPoint(new Vector3(2.5f, 0.5f, 0f));

            Assert.IsTrue(miningController.HandlePrimaryAction(true, firstWallScreenPosition));
            Assert.That(scheduledImpactTime, Is.GreaterThan(Time.time),
                "채굴 피해는 요청 프레임에 즉시 적용되지 않고 예정된 임팩트 시각에 적용되어야 합니다.");
            Assert.AreEqual(10, GetWallAt(gridData, 1).CurrentDurability,
                "예약 직후에는 시각적 임팩트 전이므로 피해가 없어야 합니다.");

            fasterToolData = ScriptableObject.CreateInstance<WorldMiningToolData>();
            SetToolField(fasterToolData, "miningPower", 8);
            SetToolField(fasterToolData, "miningInterval", 0.05f);
            SetToolField(fasterToolData, "miningRange", 3f);
            miningController.SetEquippedTool(fasterToolData);
            Assert.IsTrue(miningController.HandlePrimaryAction(true, secondWallScreenPosition));
            Assert.AreEqual(10, GetWallAt(gridData, 1).CurrentDurability,
                "퀵슬롯 변경이 예정된 타격을 조기 실행하면 안 됩니다.");
            Assert.AreEqual(10, GetWallAt(gridData, 2).CurrentDurability,
                "진행 중 타격은 새 커서 대상에 중복 예약되면 안 됩니다.");

            while (Time.time < scheduledImpactTime)
            {
                yield return null;
            }

            yield return null;
            Assert.AreEqual(8, GetWallAt(gridData, 1).CurrentDurability,
                "임팩트 시점에는 예약 당시 도구의 피해량으로 원래 벽을 타격해야 합니다.");
            Assert.AreEqual(10, GetWallAt(gridData, 2).CurrentDurability,
                "예약 당시 대상이 아닌 벽은 피해를 받으면 안 됩니다.");
            Assert.IsTrue(impactStarted, "월드 피해 전에 임팩트 처리가 시작되어야 합니다.");
            Assert.IsTrue(wallChangedAfterImpactStarted,
                "벽 데이터는 임팩트 처리 이벤트가 발생한 뒤에만 변경되어야 합니다.");
        }

        /// <summary>채굴 기능이 중단되면 이미 예약한 타격도 이후 실행되지 않는지 검증합니다.</summary>
        [UnityTest]
        public IEnumerator DisablingMiningController_CancelsScheduledHit()
        {
            BeginTimeTracking();
            CreateWorld();
            WorldGrid gridData = CreateGrid();
            Assert.IsTrue(gridData.TryPlaceWall(new WorldGridCoordinate(1, 0), WallType.Stone, 10));
            Assert.IsTrue(gridObject.GetComponent<WorldGridTilemapView>().Initialize(gridData));

            PlayerMiningController miningController = CreatePlayer();
            Assert.IsTrue(miningController.Initialize(gridData));
            toolData = CreateTool(2, 0.5f, 3f);
            miningController.SetEquippedTool(toolData);
            miningController.SetMiningImpactDelay(0.16f);
            Camera camera = CreateCamera();
            SetField(miningController, "miningCamera", camera);
            Vector3 targetScreenPosition = camera.WorldToScreenPoint(new Vector3(1.5f, 0.5f, 0f));

            Assert.IsTrue(miningController.HandlePrimaryAction(true, targetScreenPosition));
            miningController.enabled = false;
            yield return new WaitForSeconds(0.2f);
            miningController.enabled = true;
            yield return null;
            yield return null;

            Assert.AreEqual(10, GetWallAt(gridData, 1).CurrentDurability,
                "비활성화된 채굴 실행기의 예약 타격은 사망 후 뒤늦게 적용되면 안 됩니다.");
        }
        /// <summary>테스트에서 생성한 객체와 임시 상태를 정리합니다.</summary>

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = previousTimeScale;
            if (playerObject != null) Object.Destroy(playerObject);
            if (cameraObject != null) Object.Destroy(cameraObject);
            if (gridObject != null) Object.Destroy(gridObject);
            if (toolData != null) Object.Destroy(toolData);
            if (fasterToolData != null) Object.Destroy(fasterToolData);
            if (wallTile != null) Object.Destroy(wallTile);
            if (groundTile != null) Object.Destroy(groundTile);
            if (tileSprite != null) Object.Destroy(tileSprite);
            if (tileTexture != null) Object.Destroy(tileTexture);
            yield return null;
        }
        /// <summary>대기 시간 검증을 위한 기준 시각을 기록합니다.</summary>

        private void BeginTimeTracking()
        {
            previousTimeScale = Time.timeScale;
            Time.timeScale = 1f;
        }
        /// <summary>테스트에서 사용할 월드 객체를 만들고 설정합니다.</summary>

        private void CreateWorld()
        {
            gridObject = new GameObject("Mining Test Grid", typeof(Grid));
            gridObject.GetComponent<Grid>().cellSize = Vector3.one;
            floorTilemap = CreateTilemap("Floor", gridObject.transform, false);
            wallTilemap = CreateTilemap("Wall", gridObject.transform, true);
            WorldGridTilemapView view = gridObject.AddComponent<WorldGridTilemapView>();
            CreateTiles();

            SetField(view, "worldGrid", gridObject.GetComponent<Grid>());
            SetField(view, "floorTilemap", floorTilemap);
            SetField(view, "wallTilemap", wallTilemap);
            SetField(view, "groundFloorTile", groundTile);
            SetField(view, "soilFloorTile", groundTile);
            SetField(view, "stoneFloorTile", groundTile);
            SetField(view, "soilWallTile", wallTile);
            SetField(view, "stoneWallTile", wallTile);
        }
        /// <summary>테스트에서 사용할 플레이어 객체를 만들고 설정합니다.</summary>

        private PlayerMiningController CreatePlayer()
        {
            playerObject = new GameObject("Mining Test Player");
            playerObject.transform.position = new Vector3(0.5f, 0.5f, 0f);
            return playerObject.AddComponent<PlayerMiningController>();
        }
        /// <summary>테스트에서 사용할 그리드 객체를 만들고 설정합니다.</summary>

        private WorldGrid CreateGrid()
        {
            var gridData = new WorldGrid(3, 1, 1f, 1f);
            for (int x = 0; x < gridData.Width; x++)
            {
                Assert.IsTrue(gridData.TryPlaceFloor(new WorldGridCoordinate(x, 0), FloorType.Ground));
            }

            return gridData;
        }
        /// <summary>테스트에서 사용할 도구 객체를 만들고 설정합니다.</summary>

        private WorldMiningToolData CreateTool(int power, float interval, float range)
        {
            toolData = ScriptableObject.CreateInstance<WorldMiningToolData>();
            SetToolField("miningPower", power);
            SetToolField("miningInterval", interval);
            SetToolField("miningRange", range);
            return toolData;
        }
        /// <summary>테스트에서 사용할 타일 객체를 만들고 설정합니다.</summary>

        private void CreateTiles()
        {
            tileTexture = new Texture2D(1, 1);
            tileTexture.SetPixel(0, 0, Color.white);
            tileTexture.Apply();
            tileSprite = Sprite.Create(tileTexture, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f), 1f);

            groundTile = ScriptableObject.CreateInstance<Tile>();
            groundTile.sprite = tileSprite;
            groundTile.colliderType = Tile.ColliderType.None;
            wallTile = ScriptableObject.CreateInstance<Tile>();
            wallTile.sprite = tileSprite;
            wallTile.colliderType = Tile.ColliderType.Grid;
        }
        /// <summary>테스트에서 사용할 카메라 객체를 만들고 설정합니다.</summary>

        private Camera CreateCamera()
        {
            cameraObject = new GameObject("Mining Test Camera");
            cameraObject.transform.position = new Vector3(0f, 0f, -10f);
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 5f;
            return camera;
        }
        /// <summary>절대 좌표 셀의 벽 데이터와 접근 상태를 조회합니다.</summary>

        private static WorldWallData GetWall(WorldGrid gridData)
        {
            Assert.IsTrue(gridData.TryGetWall(new WorldGridCoordinate(1, 0), out WorldWallData wall));
            return wall;
        }

        /// <summary>테스트에서 지정한 셀의 현재 벽 데이터를 반환합니다.</summary>
        private static WorldWallData GetWallAt(WorldGrid gridData, int x)
        {
            Assert.IsTrue(gridData.TryGetWall(new WorldGridCoordinate(x, 0), out WorldWallData wall));
            return wall;
        }
        /// <summary>테스트 대상의 비공개 설정값을 Reflection으로 지정합니다.</summary>

        private void SetToolField(string fieldName, object value)
        {
            SetField(toolData, fieldName, value);
        }
        /// <summary>테스트 대상의 비공개 설정값을 Reflection으로 지정합니다.</summary>

        private static void SetToolField(WorldMiningToolData target, string fieldName, object value)
        {
            SetField(target, fieldName, value);
        }
        /// <summary>테스트 대상의 비공개 설정값을 Reflection으로 지정합니다.</summary>

        private static void SetField(object target, string fieldName, object value)
        {
            FieldInfo field = target.GetType().GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field, $"{fieldName} 필드를 찾을 수 없습니다.");
            field.SetValue(target, value);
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
    }
}
