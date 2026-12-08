using UnityEditor;
using UnityEngine;
using Prohect_DOD_Undergird.Combat;

namespace Prohect_DOD_Undergird.EditorTools
{
    /// <summary>
    /// CombatReceiver가 보유한 DOD 체력 값을 Inspector에서 읽기 전용으로 표시합니다.
    /// </summary>
    [CustomEditor(typeof(CombatReceiver))]
    public class CombatReceiverEditor : Editor
    {
        /// <summary>활성화 시 이벤트를 구독하고 최신 상태를 반영합니다.</summary>
        private void OnEnable()
        {
            // DOD 체력은 직렬화된 필드가 아니므로 Play Mode에서 최신 값을 보이도록 Inspector를 갱신합니다.
            EditorApplication.update += RepaintDuringPlayMode;
        }
        /// <summary>비활성화 시 이벤트 구독을 해제해 불필요한 호출을 막습니다.</summary>

        private void OnDisable()
        {
            EditorApplication.update -= RepaintDuringPlayMode;
        }
        /// <summary>플레이 모드에서 Inspector 값이 바뀌면 에디터 화면을 다시 그립니다.</summary>

        private void RepaintDuringPlayMode()
        {
            if (Application.isPlaying)
            {
                Repaint();
            }
        }
        /// <summary>선택한 CombatReceiver의 현재 체력과 최대 체력을 표시합니다.</summary>

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            CombatReceiver receiver = (CombatReceiver)target;
            using (new EditorGUI.DisabledScope(true))
            {
                EditorGUILayout.IntField("Current Health", receiver.CurrentHealth);
                EditorGUILayout.IntField("Max Health", receiver.MaxHealth);
            }
        }
    }
}
