using UnityEngine;

namespace MainGame
{
    /// <summary>
    /// 挂在滚石触发器放置点的生成点子物体上，配置滚石类型、初速度大小与方向。
    /// 生成位置/旋转/尺寸取自 Transform（尺寸用 lossyScale）；初速度方向可在局部坐标系中独立配置，与滚石朝向解耦。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MiniGameRollingStoneSpawnPoint : MonoBehaviour
    {
        [SerializeField]
        private MiniGameEnum m_RockType = MiniGameEnum.滚石1;

        [SerializeField]
        [Min(0f)]
        [Tooltip("滚石初速度大小（米/秒）。")]
        private float m_InitialSpeed = 10f;

        [SerializeField]
        [Tooltip("滚石初速度方向（生成点局部坐标系）。默认 (0,0,1) 为蓝轴 forward，可与滚石自身旋转独立调整。")]
        private Vector3 m_VelocityDirectionLocal = Vector3.forward;

        public MiniGameEnum RockType => m_RockType;

        public float InitialSpeed => m_InitialSpeed;

        public Vector3 VelocityDirectionLocal => m_VelocityDirectionLocal;

        public Vector3 ResolveWorldVelocityDirection()
        {
            Vector3 localDirection = m_VelocityDirectionLocal.sqrMagnitude > 0.0001f
                ? m_VelocityDirectionLocal.normalized
                : Vector3.forward;
            Vector3 worldDirection = transform.TransformDirection(localDirection);
            return worldDirection.sqrMagnitude > 0.0001f
                ? worldDirection.normalized
                : transform.forward;
        }

        public MiniGameSpotRollingStoneSpawnData ToSpawnData()
        {
            return new MiniGameSpotRollingStoneSpawnData(
                transform.position,
                transform.rotation,
                transform.lossyScale,
                m_RockType,
                m_InitialSpeed,
                ResolveWorldVelocityDirection());
        }

#if UNITY_EDITOR
        private const float GizmoMarkerRadius = 0.9f;
        private const float GizmoVelocityArrowMinLength = 8f;
        private const float GizmoVelocityArrowSpeedScale = 0.6f;
        private const float GizmoFacingArrowLength = 4f;

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.9f, 0.45f, 0.1f, 0.85f);
            Gizmos.DrawSphere(transform.position, GizmoMarkerRadius);

            Vector3 velocityDirection = ResolveWorldVelocityDirection();
            if (velocityDirection.sqrMagnitude > 0.0001f)
            {
                float arrowLength = Mathf.Max(m_InitialSpeed * GizmoVelocityArrowSpeedScale, GizmoVelocityArrowMinLength);
                UnityEditor.Handles.color = new Color(1f, 0.55f, 0.1f, 1f);
                UnityEditor.Handles.ArrowHandleCap(
                    0,
                    transform.position,
                    Quaternion.LookRotation(velocityDirection),
                    arrowLength,
                    EventType.Repaint);
            }

            UnityEditor.Handles.color = new Color(0.2f, 0.55f, 1f, 0.7f);
            UnityEditor.Handles.ArrowHandleCap(
                0,
                transform.position,
                transform.rotation,
                GizmoFacingArrowLength,
                EventType.Repaint);
        }
#endif
    }
}
