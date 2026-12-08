using System.Collections;
using System.Collections.Generic;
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
    /// <summary>선택 슬롯 블록 설치의 수량 처리와 기존 월드·채굴 표현 연동을 검증합니다.</summary>
    public sealed class PlayerBlockPlacementPlayModeTests
    {
        private GameObject gridObject;
        private GameObject playerObject;
        private GameObject bootstrapObject;
        private GameObject cameraObject;
        private GameObject obstacleObject;
        private Texture2D texture;
        private Sprite sprite;
        private Tile floorTile;
        private Tile wallTile;
        private Tilemap floorTilemap;
        private Tilemap wallTilemap;
        private WorldGrid grid;
        private InventoryItemData dirt;
        private InventoryItemData stone;
        private WorldMiningToolData pickaxe;
        private PlayerInventory inventory;
        private PlayerBlockPlacementController placement;
        private PlayerMiningController mining;

        /// <summary>각 테스트에 작은 실제 Tilemap 월드와 인벤토리 연결을 준비합니다.</summary>
        [UnitySetUp]
        public IEnumerator SetUp()
        {
            CreateWorld();
            CreateItemData();
            CreatePlayer();
            yield return null;
            Physics2D.SyncTransforms();
        }

        /// <summary>설치 성공 후 선택 스택만 줄고 기존 채굴 시스템으로 벽이 제거되며 바닥이 남습니다.</summary>
        [UnityTest]
        public IEnumerator DirtPlacement_ConsumesSelectedSlotAndCanBeMined()
        {
            Assert.IsTrue(inventory.TryAdd(dirt.Id, 3));
            AssertSlot(0, dirt.Id, 2);
            AssertSlot(1, dirt.Id, 1);
            placement.SetSelectedItem(dirt, 1);

            Vector3 screenCenter = cameraObject.GetComponent<Camera>().WorldToScreenPoint(
                new Vector3(2.5f, 2.5f, 0f));
            Assert.IsTrue(placement.HandlePrimaryAction(true, true, screenCenter));
            Assert.IsTrue(placement.HandlePrimaryAction(true, false, screenCenter));
            AssertSlot(0, dirt.Id, 2);
            AssertSlot(1, default, 0);
            Assert.AreEqual(2, inventory.GetItemCount(dirt.Id), "한 번의 마우스 눌림은 한 블록만 소비해야 합니다.");

            var coordinate = new WorldGridCoordinate(2, 2);
            Assert.IsTrue(grid.TryGetFloor(coordinate, out _));
            Assert.IsTrue(grid.TryGetWall(coordinate, out WorldWallData placedWall));
            Assert.AreEqual(WallType.Soil, placedWall.Type);
            Assert.AreSame(wallTile, wallTilemap.GetTile(new Vector3Int(2, 2, 0)));

            Assert.IsTrue(mining.TryMineAtWorldPosition(new Vector2(2.5f, 2.5f)));
            Assert.IsFalse(grid.TryGetWall(coordinate, out _));
            Assert.IsTrue(grid.TryGetFloor(coordinate, out _));
            Assert.AreSame(floorTile, floorTilemap.GetTile(new Vector3Int(2, 2, 0)));
            Assert.AreEqual(3, inventory.GetItemCount(dirt.Id), "채굴 보상은 기존 자원 지급 경로로 한 번만 들어와야 합니다.");

            TilemapCollider2D wallCollider = wallTilemap.GetComponent<TilemapCollider2D>();
            if (wallCollider.hasTilemapChanges)
            {
                wallCollider.ProcessTilemapChanges();
            }

            Physics2D.SyncTransforms();
            yield return new WaitForFixedUpdate();
            Assert.IsFalse(wallCollider.OverlapPoint(new Vector2(2.5f, 2.5f)));
        }

        /// <summary>돌 아이템은 기존 WallType.Stone과 같은 내구도·타일·Collider 경로로 설치됩니다.</summary>
        [Test]
        public void StonePlacement_ConsumesOneAndCreatesMineableStoneWall()
        {
            Assert.IsTrue(inventory.TryAdd(stone.Id, 2));
            placement.SetSelectedItem(stone, 0);

            Assert.IsTrue(placement.TryPlaceSelectedAtWorldPosition(new Vector2(2.5f, 2.5f)));

            Assert.AreEqual(1, inventory.GetItemCount(stone.Id));
            Assert.IsTrue(grid.TryGetWall(new WorldGridCoordinate(2, 2), out WorldWallData wall));
            Assert.AreEqual(WallType.Stone, wall.Type);
            Assert.AreEqual(10, wall.CurrentDurability);
            Assert.AreSame(wallTile, wallTilemap.GetTile(new Vector3Int(2, 2, 0)));
            Assert.IsTrue(grid.TryGetFloor(new WorldGridCoordinate(2, 2), out _));
        }

        /// <summary>기존 벽의 Tilemap Collider가 있어도 네 방향 인접 셀에는 연속 설치할 수 있습니다.</summary>
        [UnityTest]
        public IEnumerator AdjacentCells_CanBePlacedInAllFourDirectionsAroundWall()
        {
            Assert.IsTrue(grid.TryPlaceWall(new WorldGridCoordinate(2, 2), WallType.Stone, 10));
            Assert.IsTrue(inventory.TryAdd(stone.Id, 4));
            placement.SetSelectedItem(stone, 0);

            TilemapCollider2D wallCollider = wallTilemap.GetComponent<TilemapCollider2D>();
            if (wallCollider.hasTilemapChanges)
            {
                wallCollider.ProcessTilemapChanges();
            }

            Physics2D.SyncTransforms();
            yield return new WaitForFixedUpdate();

            Vector2[] targetPositions =
            {
                new Vector2(3.5f, 2.5f),
                new Vector2(1.5f, 2.5f),
                new Vector2(2.5f, 3.5f),
                new Vector2(2.5f, 1.5f)
            };
            Vector2[] playerPositions =
            {
                new Vector2(2.5f, 1.5f),
                new Vector2(2.5f, 3.5f),
                new Vector2(3.5f, 2.5f),
                new Vector2(1.5f, 2.5f)
            };

            for (int i = 0; i < targetPositions.Length; i++)
            {
                playerObject.transform.position = playerPositions[i];
                Physics2D.SyncTransforms();

                Vector2 target = targetPositions[i];
                Assert.IsTrue(grid.TryWorldToCell(target.x, target.y, out WorldGridCoordinate targetCell));
                Assert.IsTrue(grid.TryGetFloor(targetCell, out _), $"방향 {i} 대상에 바닥이 있어야 합니다.");
                Assert.IsFalse(grid.TryGetWall(targetCell, out _), $"방향 {i} 대상은 비어 있어야 합니다.");
                Assert.Less(Vector2.Distance(playerObject.transform.position, target), placement.PlacementRange,
                    $"방향 {i} 대상은 설치 거리 안이어야 합니다.");
                Assert.IsTrue(inventory.TryGetSlot(0, out InventorySlot selectedSlot));
                Assert.AreEqual(stone.Id, selectedSlot.ItemId);
                Assert.AreEqual(4 - i, selectedSlot.Amount);

                var overlapResults = new List<Collider2D>();
                var actorFilter = new ContactFilter2D();
                actorFilter.SetLayerMask((1 << 0) | (1 << 8));
                actorFilter.useTriggers = false;
                Physics2D.OverlapBox(target, Vector2.one * 0.98f, 0f, actorFilter, overlapResults);
                CollectionAssert.Contains(overlapResults, wallCollider,
                    $"방향 {i} 회귀 조건에서 인접 벽 Collider가 액터 쿼리에 포함되어야 합니다.");
                for (int resultIndex = 0; resultIndex < overlapResults.Count; resultIndex++)
                {
                    Assert.IsInstanceOf<TilemapCollider2D>(overlapResults[resultIndex],
                        $"방향 {i} 대상이 액터 충돌로 막혔습니다: {overlapResults[resultIndex].name}");
                }

                Assert.IsTrue(placement.TryPlaceSelectedAtWorldPosition(targetPositions[i]),
                    $"방향 {i}의 빈 인접 셀 설치가 기존 Wall Tilemap Collider에 막히면 안 됩니다.");

                Assert.IsTrue(grid.TryGetWall(targetCell, out WorldWallData wall));
                Assert.AreEqual(WallType.Stone, wall.Type);
                Assert.AreEqual(3 - i, inventory.GetItemCount(stone.Id));

                if (wallCollider.hasTilemapChanges)
                {
                    wallCollider.ProcessTilemapChanges();
                }

                Physics2D.SyncTransforms();
                yield return new WaitForFixedUpdate();
            }

            Assert.AreEqual(0, inventory.GetItemCount(stone.Id));
        }

        /// <summary>점유 셀에 실패한 좌클릭도 월드 행동 입력을 소비하고 재고를 보존합니다.</summary>
        [Test]
        public void FailedPlacement_KeepsSelectedItemAndClaimsPrimaryInput()
        {
            Assert.IsTrue(inventory.TryAdd(stone.Id, 2));
            placement.SetSelectedItem(stone, 0);
            Assert.IsTrue(grid.TryPlaceWall(new WorldGridCoordinate(2, 2), WallType.Stone, 10));

            Assert.IsFalse(placement.TryPlaceSelectedAtWorldPosition(new Vector2(2.5f, 2.5f)));
            Assert.IsTrue(placement.HandlePrimaryAction(true, false, Vector3.zero),
                "설치 불가 상태에서도 선택 블록이 좌클릭 입력을 소유해야 합니다.");
            Assert.AreEqual(2, inventory.GetItemCount(stone.Id));
            AssertSlot(0, stone.Id, 2);
            Assert.IsTrue(grid.TryGetWall(new WorldGridCoordinate(2, 2), out WorldWallData wall));
            Assert.AreEqual(WallType.Stone, wall.Type);
        }

        /// <summary>거리 초과와 다른 액터가 점유한 셀은 설치·소비를 모두 거부합니다.</summary>
        [Test]
        public void Placement_RejectsOutOfRangeAndActorOverlapWithoutConsumingItem()
        {
            Assert.IsTrue(inventory.TryAdd(dirt.Id, 2));
            placement.SetSelectedItem(dirt, 0);

            Assert.IsFalse(placement.TryPlaceSelectedAtWorldPosition(new Vector2(4.5f, 4.5f)));
            obstacleObject = new GameObject("Placement Obstacle", typeof(BoxCollider2D));
            obstacleObject.layer = 8;
            obstacleObject.transform.position = new Vector3(2.5f, 2.5f, 0f);
            obstacleObject.GetComponent<BoxCollider2D>().size = Vector2.one * 0.6f;
            Physics2D.SyncTransforms();

            Assert.IsFalse(placement.TryPlaceSelectedAtWorldPosition(new Vector2(2.5f, 2.5f)));
            Assert.AreEqual(2, inventory.GetItemCount(dirt.Id));
            AssertSlot(0, dirt.Id, 2);
            Assert.IsFalse(grid.TryGetWall(new WorldGridCoordinate(2, 2), out _));
        }

        /// <summary>플레이어가 서 있는 셀은 설치를 거부하고 선택 슬롯 수량을 유지합니다.</summary>
        [Test]
        public void Placement_RejectsPlayerOccupiedCellAndPreservesSelectedStack()
        {
            Assert.IsTrue(inventory.TryAdd(dirt.Id, 2));
            placement.SetSelectedItem(dirt, 0);
            Physics2D.SyncTransforms();

            Assert.IsFalse(placement.TryPlaceSelectedAtWorldPosition(playerObject.transform.position));
            Assert.AreEqual(2, inventory.GetItemCount(dirt.Id));
            AssertSlot(0, dirt.Id, 2);
            Assert.IsFalse(grid.TryGetWall(new WorldGridCoordinate(1, 2), out _));
        }

        /// <summary>생성한 테스트 오브젝트와 ScriptableObject 설정을 정리합니다.</summary>
        [UnityTearDown]
        public IEnumerator TearDown()
        {
            DestroyObject(playerObject);
            DestroyObject(bootstrapObject);
            DestroyObject(cameraObject);
            DestroyObject(obstacleObject);
            DestroyObject(gridObject);
            DestroyObject(dirt);
            DestroyObject(stone);
            DestroyObject(pickaxe);
            DestroyObject(floorTile);
            DestroyObject(wallTile);
            DestroyObject(sprite);
            DestroyObject(texture);
            yield return null;
        }

        /// <summary>바닥과 벽 Tilemap을 만들고 WorldGrid 변경 이벤트에 연결합니다.</summary>
        private void CreateWorld()
        {
            gridObject = new GameObject("Placement Test Grid", typeof(Grid));
            Grid unityGrid = gridObject.GetComponent<Grid>();
            unityGrid.cellSize = Vector3.one;
            floorTilemap = CreateTilemap("Floor", gridObject.transform, false);
            wallTilemap = CreateTilemap("Wall", gridObject.transform, true);
            WorldGridTilemapView view = gridObject.AddComponent<WorldGridTilemapView>();
            CreateTiles();
            SetField(view, "worldGrid", unityGrid);
            SetField(view, "floorTilemap", floorTilemap);
            SetField(view, "wallTilemap", wallTilemap);
            SetField(view, "groundFloorTile", floorTile);
            SetField(view, "soilFloorTile", floorTile);
            SetField(view, "stoneFloorTile", floorTile);
            SetField(view, "soilWallTile", wallTile);
            SetField(view, "stoneWallTile", wallTile);

            grid = new WorldGrid(5, 5, 1f, 1f);
            for (int y = 0; y < grid.Height; y++)
            {
                for (int x = 0; x < grid.Width; x++)
                {
                    Assert.IsTrue(grid.TryPlaceFloor(new WorldGridCoordinate(x, y), FloorType.Ground));
                }
            }

            Assert.IsTrue(view.Initialize(grid));
            bootstrapObject = new GameObject("Inactive Placement Bootstrap");
            bootstrapObject.SetActive(false);
            bootstrapObject.AddComponent<WorldGridBootstrap>();

            cameraObject = new GameObject("Placement Camera", typeof(Camera));
            cameraObject.tag = "MainCamera";
            cameraObject.transform.position = new Vector3(2.5f, 2.5f, -10f);
            cameraObject.GetComponent<Camera>().orthographic = true;
            cameraObject.GetComponent<Camera>().orthographicSize = 5f;
        }

        /// <summary>설치 아이템과 채굴 도구를 메모리 에셋으로 구성합니다.</summary>
        private void CreateItemData()
        {
            dirt = CreateItem(1003, "Dirt", WallType.Soil, 2);
            stone = CreateItem(1004, "Stone", WallType.Stone, 10);
            pickaxe = ScriptableObject.CreateInstance<WorldMiningToolData>();
            SetField(pickaxe, "toolName", "Placement Test Pickaxe");
            SetField(pickaxe, "miningPower", 10);
            SetField(pickaxe, "miningInterval", 0.5f);
            SetField(pickaxe, "miningRange", 1.5f);
        }

        /// <summary>플레이어 인벤토리, 설치 컨트롤러, 기존 채굴 컨트롤러를 같은 월드에 연결합니다.</summary>
        private void CreatePlayer()
        {
            playerObject = new GameObject("Placement Test Player");
            playerObject.SetActive(false);
            playerObject.transform.position = new Vector3(1.5f, 2.5f, 0f);
            playerObject.AddComponent<BoxCollider2D>().size = Vector2.one * 0.3f;
            inventory = playerObject.AddComponent<PlayerInventory>();
            SetField(inventory, "slotCapacity", 2);
            SetField(inventory, "itemDefinitions", new[] { dirt, stone });
            SetField(inventory, "resourceBindings", new[]
            {
                new InventoryResourceBinding(WorldResourceType.Dirt, dirt),
                new InventoryResourceBinding(WorldResourceType.Stone, stone)
            });
            Assert.IsTrue(inventory.Initialize());

            placement = playerObject.AddComponent<PlayerBlockPlacementController>();
            SetField(placement, "worldGridBootstrap", bootstrapObject.GetComponent<WorldGridBootstrap>());
            SetField(placement, "playerInventory", inventory);
            SetField(placement, "placementCamera", cameraObject.GetComponent<Camera>());
            Assert.IsTrue(placement.Initialize(grid));

            mining = playerObject.AddComponent<PlayerMiningController>();
            Assert.IsTrue(mining.Initialize(grid));
            mining.SetEquippedTool(pickaxe);
            playerObject.SetActive(true);
        }

        /// <summary>검증에 필요한 아이템 분류와 설치 벽 종류를 ScriptableObject에 설정합니다.</summary>
        private static InventoryItemData CreateItem(int id, string itemName, WallType wallType, int maxStack)
        {
            InventoryItemData item = ScriptableObject.CreateInstance<InventoryItemData>();
            SetField(item, "itemId", id);
            SetField(item, "displayName", itemName);
            SetField(item, "category", ItemCategory.Material);
            SetField(item, "maxStackOverride", maxStack);
            SetField(item, "equipmentSlot", InventoryEquipmentSlot.None);
            SetField(item, "placeableWallType", wallType);
            Assert.IsTrue(item.IsValid);
            return item;
        }

        /// <summary>단색 테스트 Sprite로 타일맵 충돌 및 표시 설정을 준비합니다.</summary>
        private void CreateTiles()
        {
            texture = new Texture2D(1, 1);
            texture.SetPixel(0, 0, Color.white);
            texture.Apply();
            sprite = Sprite.Create(texture, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f), 1f);
            floorTile = ScriptableObject.CreateInstance<Tile>();
            floorTile.sprite = sprite;
            floorTile.colliderType = Tile.ColliderType.None;
            wallTile = ScriptableObject.CreateInstance<Tile>();
            wallTile.sprite = sprite;
            wallTile.colliderType = Tile.ColliderType.Grid;
        }

        /// <summary>부모 Grid 아래에 지정된 Collider 구성을 가진 Tilemap을 만듭니다.</summary>
        private static Tilemap CreateTilemap(string name, Transform parent, bool hasCollider)
        {
            var tilemapObject = new GameObject(name, typeof(Tilemap), typeof(TilemapRenderer));
            tilemapObject.transform.SetParent(parent, false);
            if (hasCollider)
            {
                tilemapObject.AddComponent<TilemapCollider2D>();
            }

            return tilemapObject.GetComponent<Tilemap>();
        }

        /// <summary>테스트 대상의 직렬화 필드를 Reflection으로 지정합니다.</summary>
        private static void SetField(object target, string name, object value)
        {
            FieldInfo field = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field, $"{target.GetType().Name}.{name} 필드를 찾을 수 없습니다.");
            field.SetValue(target, value);
        }

        /// <summary>한 슬롯의 아이템 ID와 수량을 함께 검증합니다.</summary>
        private void AssertSlot(int index, ItemId expectedId, int expectedAmount)
        {
            Assert.IsTrue(inventory.TryGetSlot(index, out InventorySlot slot));
            Assert.AreEqual(expectedId, slot.ItemId);
            Assert.AreEqual(expectedAmount, slot.Amount);
        }

        /// <summary>Unity Object를 null-safe하게 지연 파괴합니다.</summary>
        private static void DestroyObject(Object value)
        {
            if (value != null)
            {
                Object.Destroy(value);
            }
        }
    }
}
