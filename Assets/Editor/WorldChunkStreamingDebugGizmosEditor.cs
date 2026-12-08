using UnityEditor;
using UnityEngine;
using Prohect_DOD_Undergird.World;

namespace Prohect_DOD_Undergird.EditorTools
{
    /// <summary>Scene View에 청크 시각화의 현재 수와 색상 범례를 표시합니다.</summary>
    public static class WorldChunkStreamingDebugGizmosEditor
    {
        /// <summary>선택 여부와 관계없이 시각화가 켜진 컴포넌트에 상태 라벨을 그립니다.</summary>
        [DrawGizmo(GizmoType.Active | GizmoType.Selected | GizmoType.NonSelected)]
        private static void DrawChunkCounts(
            WorldChunkStreamingDebugGizmos visualizer,
            GizmoType gizmoType)
        {
            if (visualizer == null)
            {
                return;
            }

            visualizer.DrawSceneGizmos();
            if (!visualizer.IsVisualizationEnabled || !visualizer.TryGetSceneLabelData(
                    out Vector3 position, out long displayedCount, out long totalCount))
            {
                return;
            }

            Color previousColor = Handles.color;
            Handles.color = Color.white;
            Handles.Label(position,
                $"표시 청크: {displayedCount} / 전체 청크: {totalCount}\n" +
                "초록: 표시됨  회색: 미표시  청록/주황: 최근 전환\n노랑: 카메라  빨강: 플레이어");
            Handles.color = previousColor;
        }
    }
}
