#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace MainGame.Editor
{
    [CustomEditor(typeof(MiniGameRollingStoneSpawnPoint))]
    public sealed class MiniGameRollingStoneSpawnPointEditor : UnityEditor.Editor
    {
        private SerializedProperty m_RockType;
        private SerializedProperty m_InitialSpeed;
        private SerializedProperty m_VelocityDirectionLocal;

        private void OnEnable()
        {
            m_RockType = serializedObject.FindProperty("m_RockType");
            m_InitialSpeed = serializedObject.FindProperty("m_InitialSpeed");
            m_VelocityDirectionLocal = serializedObject.FindProperty("m_VelocityDirectionLocal");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            EditorGUILayout.PropertyField(m_RockType);
            EditorGUILayout.PropertyField(m_InitialSpeed);
            EditorGUILayout.PropertyField(m_VelocityDirectionLocal);

            var spawnPoint = (MiniGameRollingStoneSpawnPoint)target;
            Vector3 worldDirection = spawnPoint.ResolveWorldVelocityDirection();
            EditorGUILayout.HelpBox(
                "生成位置/旋转：取自本物体 Transform。\n" +
                "初速度方向：由 Velocity Direction Local 在局部坐标系配置，与滚石朝向无关。\n" +
                $"当前世界速度方向：({worldDirection.x:F2}, {worldDirection.y:F2}, {worldDirection.z:F2})\n" +
                "Scene 视图：橙色射线=速度方向，淡蓝射线=滚石朝向（蓝轴）。",
                MessageType.Info);

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("使用局部 Forward (0,0,1)"))
            {
                m_VelocityDirectionLocal.vector3Value = Vector3.forward;
            }

            if (GUILayout.Button("使用局部 Down (0,-1,0)"))
            {
                m_VelocityDirectionLocal.vector3Value = Vector3.down;
            }

            if (GUILayout.Button("使用局部 Right (1,0,0)"))
            {
                m_VelocityDirectionLocal.vector3Value = Vector3.right;
            }
            EditorGUILayout.EndHorizontal();

            serializedObject.ApplyModifiedProperties();
        }
    }
}
#endif
