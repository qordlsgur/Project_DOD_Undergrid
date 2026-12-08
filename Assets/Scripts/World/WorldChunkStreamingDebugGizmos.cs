#if UNITY_EDITOR
using System.Collections.Generic;
using Prohect_DOD_Undergird.DOD.World;
using UnityEngine;

namespace Prohect_DOD_Undergird.World
{
    /// <summary>실제 청크 표시 상태와 화면 범위를 Scene View Gizmos로 보여줍니다.</summary>
    [DisallowMultipleComponent]
    public sealed class WorldChunkStreamingDebugGizmos : MonoBehaviour
    {
        /// <summary>표시 상태가 바뀐 청크의 강조 종료 시점을 보관합니다.</summary>
        private readonly struct DisplayTransition
        {
            public readonly bool IsDisplayed;
            public readonly float ChangedAt;

            /// <summary>표시 전환 방향과 전환 시각을 기록합니다.</summary>
            public DisplayTransition(bool isDisplayed, float changedAt)
            {
                IsDisplayed = isDisplayed;
                ChangedAt = changedAt;
            }
        }

        [Header("시각화")]
        [Tooltip("Scene View Gizmos와 청크 상태 라벨을 표시합니다. 기본값은 꺼짐입니다.")]
        [SerializeField] private bool showDebugVisualization;
        [Tooltip("실제 청크 상태와 플레이어·카메라 참조를 제공하는 스트리머입니다.")]
        [SerializeField] private WorldChunkStreamer streamer;

        [Header("표시 설정")]
        [SerializeField, Min(0f)] private float transitionHighlightDuration = 1.25f;
        [SerializeField, Min(0.01f)] private float playerMarkerScale = 0.22f;

        private readonly Dictionary<WorldChunkCoordinate, bool> previousDisplayStates =
            new Dictionary<WorldChunkCoordinate, bool>();
        private readonly Dictionary<WorldChunkCoordinate, DisplayTransition> displayTransitions =
            new Dictionary<WorldChunkCoordinate, DisplayTransition>();
        private bool hasSceneSnapshot;
        private long lastDisplayedCount;
        private long lastTotalCount;
        private Vector3 lastLabelPosition;

        /// <summary>Inspector에서 시각화를 켠 경우에만 true입니다.</summary>
        public bool IsVisualizationEnabled => showDebugVisualization;

        /// <summary>표시 수와 월드 내 전체 청크 수를 실제 저장소에서 조회합니다.</summary>
        public bool TryGetSceneLabelData(out Vector3 labelPosition, out long displayedCount, out long totalCount)
        {
            labelPosition = lastLabelPosition;
            displayedCount = lastDisplayedCount;
            totalCount = lastTotalCount;
            return showDebugVisualization && hasSceneSnapshot;
        }

        /// <summary>Editor Scene View 콜백에서 현재 청크 상태를 그립니다.</summary>
        public void DrawSceneGizmos()
        {
            if (!showDebugVisualization)
            {
                previousDisplayStates.Clear();
                displayTransitions.Clear();
                hasSceneSnapshot = false;
                return;
            }

            if (!TryGetWorldData(out WorldChunkStore store, out Transform player, out Camera targetCamera))
            {
                hasSceneSnapshot = false;
                return;
            }

            GetChunkRange(store, out long minimumChunkX, out long minimumChunkY,
                out long maximumChunkX, out long maximumChunkY);
            long displayedCount = 0;
            lastTotalCount = GetChunkCount(
                minimumChunkX, minimumChunkY, maximumChunkX, maximumChunkY);

            Color previousGizmoColor = Gizmos.color;
            // 저장소가 만든 실제 범위만 순회하며, 표시가 없는 청크는 데이터 생성 없이 회색으로 나타냅니다.
            for (long y = minimumChunkY; y <= maximumChunkY; y++)
            {
                for (long x = minimumChunkX; x <= maximumChunkX; x++)
                {
                    var coordinate = new WorldChunkCoordinate((int)x, (int)y);
                    bool isDisplayed = store.TryGetPresentationState(
                        coordinate, out WorldChunkPresentationState state) &&
                        state == WorldChunkPresentationState.Displayed;
                    if (isDisplayed)
                    {
                        displayedCount++;
                    }

                    DrawChunkBoundary(store, coordinate, isDisplayed);
                    TrackDisplayTransition(coordinate, isDisplayed);
                    DrawTransitionHighlight(store, coordinate);
                }
            }

            DrawCameraBounds(store, player, targetCamera);
            DrawPlayerMarker(store, player);
            Gizmos.color = previousGizmoColor;
            lastDisplayedCount = displayedCount;
            lastLabelPosition = player != null
                ? player.position + Vector3.up * store.CellHeight
                : transform.position;
            hasSceneSnapshot = true;
        }

        /// <summary>스트리머가 현재 사용하는 저장소와 플레이어·카메라를 가져옵니다.</summary>
        private bool TryGetWorldData(
            out WorldChunkStore store,
            out Transform player,
            out Camera targetCamera)
        {
            store = streamer != null ? streamer.DebugChunkStore : null;
            player = streamer != null ? streamer.DebugPlayer : null;
            targetCamera = streamer != null ? streamer.DebugCamera : null;
            return streamer != null && streamer.isActiveAndEnabled && store != null;
        }

        /// <summary>유한 월드 bounds와 청크 크기에서 그릴 청크 좌표 범위를 계산합니다.</summary>
        private static void GetChunkRange(
            WorldChunkStore store,
            out long minimumChunkX,
            out long minimumChunkY,
            out long maximumChunkX,
            out long maximumChunkY)
        {
            WorldCellBounds bounds = store.WorldBounds;
            int minimumCellX = (int)bounds.MinimumX;
            int minimumCellY = (int)bounds.MinimumY;
            int maximumCellX = (int)(bounds.MaximumXExclusive - 1L);
            int maximumCellY = (int)(bounds.MaximumYExclusive - 1L);
            minimumChunkX = WorldChunkCoordinate.FromWorldCell(
                new WorldCellCoordinate(minimumCellX, minimumCellY), store.ChunkSize).X;
            minimumChunkY = WorldChunkCoordinate.FromWorldCell(
                new WorldCellCoordinate(minimumCellX, minimumCellY), store.ChunkSize).Y;
            maximumChunkX = WorldChunkCoordinate.FromWorldCell(
                new WorldCellCoordinate(maximumCellX, maximumCellY), store.ChunkSize).X;
            maximumChunkY = WorldChunkCoordinate.FromWorldCell(
                new WorldCellCoordinate(maximumCellX, maximumCellY), store.ChunkSize).Y;
        }

        /// <summary>월드 bounds가 포함하는 전체 청크 수를 계산합니다.</summary>
        private static long GetChunkCount(
            long minimumChunkX,
            long minimumChunkY,
            long maximumChunkX,
            long maximumChunkY)
        {
            long width = maximumChunkX - minimumChunkX + 1L;
            long height = maximumChunkY - minimumChunkY + 1L;
            return width > 0L && height > long.MaxValue / width
                ? long.MaxValue
                : width * height;
        }

        /// <summary>표시 상태에 맞는 기본색으로 청크 경계를 그립니다.</summary>
        private static void DrawChunkBoundary(
            WorldChunkStore store,
            WorldChunkCoordinate coordinate,
            bool isDisplayed)
        {
            if (!TryGetChunkRectangle(store, coordinate, out Vector3 minimum, out Vector3 maximum))
            {
                return;
            }

            Gizmos.color = isDisplayed ? Color.green : Color.gray;
            DrawRectangle(minimum, maximum);
        }

        /// <summary>실제 표시 상태가 이전 Scene View 갱신과 달라졌는지 기록합니다.</summary>
        private void TrackDisplayTransition(WorldChunkCoordinate coordinate, bool isDisplayed)
        {
            if (previousDisplayStates.TryGetValue(coordinate, out bool previousState) &&
                previousState != isDisplayed)
            {
                displayTransitions[coordinate] = new DisplayTransition(isDisplayed, Time.realtimeSinceStartup);
            }

            previousDisplayStates[coordinate] = isDisplayed;
        }

        /// <summary>최근 표시 전환 청크에 상태별 보조 외곽선을 잠시 표시합니다.</summary>
        private void DrawTransitionHighlight(
            WorldChunkStore store,
            WorldChunkCoordinate coordinate)
        {
            if (!displayTransitions.TryGetValue(coordinate, out DisplayTransition transition))
            {
                return;
            }

            float elapsed = Time.realtimeSinceStartup - transition.ChangedAt;
            if (transitionHighlightDuration <= 0f || elapsed >= transitionHighlightDuration)
            {
                displayTransitions.Remove(coordinate);
                return;
            }

            if (!TryGetChunkRectangle(store, coordinate, out Vector3 minimum, out Vector3 maximum))
            {
                return;
            }

            // 기본 상태색은 유지하고 외곽선을 잠시 덧그려 표시 전환만 구분합니다.
            float padding = Mathf.Min(store.CellWidth, store.CellHeight) * 0.035f;
            minimum.x -= padding;
            minimum.y -= padding;
            maximum.x += padding;
            maximum.y += padding;
            Gizmos.color = transition.IsDisplayed ? Color.cyan : new Color(1f, 0.45f, 0f, 1f);
            DrawRectangle(minimum, maximum);
        }

        /// <summary>부분 청크를 월드 bounds에 맞게 자른 뒤 월드 공간 사각형으로 변환합니다.</summary>
        private static bool TryGetChunkRectangle(
            WorldChunkStore store,
            WorldChunkCoordinate coordinate,
            out Vector3 minimum,
            out Vector3 maximum)
        {
            WorldCellBounds bounds = store.WorldBounds;
            long chunkMinimumX = (long)coordinate.X * store.ChunkSize;
            long chunkMinimumY = (long)coordinate.Y * store.ChunkSize;
            long cellMinimumX = System.Math.Max(chunkMinimumX, bounds.MinimumX);
            long cellMinimumY = System.Math.Max(chunkMinimumY, bounds.MinimumY);
            long cellMaximumX = System.Math.Min(chunkMinimumX + store.ChunkSize, bounds.MaximumXExclusive);
            long cellMaximumY = System.Math.Min(chunkMinimumY + store.ChunkSize, bounds.MaximumYExclusive);
            if (cellMaximumX <= cellMinimumX || cellMaximumY <= cellMinimumY)
            {
                minimum = default;
                maximum = default;
                return false;
            }

            minimum = new Vector3(
                store.WorldOriginX + (float)cellMinimumX * store.CellWidth,
                store.WorldOriginY + (float)cellMinimumY * store.CellHeight,
                0f);
            maximum = new Vector3(
                store.WorldOriginX + (float)cellMaximumX * store.CellWidth,
                store.WorldOriginY + (float)cellMaximumY * store.CellHeight,
                0f);
            return true;
        }

        /// <summary>월드 XY 평면에 직사각형 테두리를 그립니다.</summary>
        private static void DrawRectangle(Vector3 minimum, Vector3 maximum)
        {
            Vector3 bottomLeft = new Vector3(minimum.x, minimum.y, 0f);
            Vector3 bottomRight = new Vector3(maximum.x, minimum.y, 0f);
            Vector3 topRight = new Vector3(maximum.x, maximum.y, 0f);
            Vector3 topLeft = new Vector3(minimum.x, maximum.y, 0f);
            Gizmos.DrawLine(bottomLeft, bottomRight);
            Gizmos.DrawLine(bottomRight, topRight);
            Gizmos.DrawLine(topRight, topLeft);
            Gizmos.DrawLine(topLeft, bottomLeft);
        }

        /// <summary>스트리머가 사용하는 직교 카메라의 화면 경계를 노란색으로 그립니다.</summary>
        private static void DrawCameraBounds(
            WorldChunkStore store,
            Transform player,
            Camera targetCamera)
        {
            if (player == null || targetCamera == null || !targetCamera.isActiveAndEnabled ||
                !targetCamera.orthographic || targetCamera.aspect <= 0f)
            {
                return;
            }

            float depth = Vector3.Dot(
                player.position - targetCamera.transform.position,
                targetCamera.transform.forward);
            if (depth < targetCamera.nearClipPlane || depth > targetCamera.farClipPlane)
            {
                return;
            }

            Vector3 center = targetCamera.transform.position + targetCamera.transform.forward * depth;
            Vector3 horizontal = targetCamera.transform.right *
                                 (targetCamera.orthographicSize * targetCamera.aspect);
            Vector3 vertical = targetCamera.transform.up * targetCamera.orthographicSize;
            Vector3 bottomLeft = center - horizontal - vertical;
            Vector3 bottomRight = center + horizontal - vertical;
            Vector3 topRight = center + horizontal + vertical;
            Vector3 topLeft = center - horizontal + vertical;

            Gizmos.color = Color.yellow;
            Gizmos.DrawLine(bottomLeft, bottomRight);
            Gizmos.DrawLine(bottomRight, topRight);
            Gizmos.DrawLine(topRight, topLeft);
            Gizmos.DrawLine(topLeft, bottomLeft);
        }

        /// <summary>플레이어 위치를 빨간색 구와 십자 표시로 강조합니다.</summary>
        private void DrawPlayerMarker(WorldChunkStore store, Transform player)
        {
            if (player == null)
            {
                return;
            }

            float radius = Mathf.Min(store.CellWidth, store.CellHeight) * playerMarkerScale;
            Gizmos.color = Color.red;
            Gizmos.DrawSphere(player.position, radius);
            Gizmos.DrawLine(player.position - Vector3.right * radius * 1.5f,
                player.position + Vector3.right * radius * 1.5f);
            Gizmos.DrawLine(player.position - Vector3.up * radius * 1.5f,
                player.position + Vector3.up * radius * 1.5f);
        }
    }
}
#endif
