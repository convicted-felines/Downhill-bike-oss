using UnityEngine;
using UnityGameFramework.Runtime;

namespace MainGame
{
    /// <summary>
    /// 路径点指引箭头：挂到 <see cref="UIComponent.WorldUIRoot"/> 下，跟随自行车根坐标，
    /// 在默认欧拉角 (90,0,0) 基础上旋转 Z，使箭头指向目标触发器。
    /// </summary>
    public sealed class DirectionalArrowEntity : Entity
    {
        private static readonly Vector3 DefaultEuler = new Vector3(90f, 0f, 0f);

        private DirectionalArrowEntityData m_ArrowData;

        protected override void OnShow(object userData)
        {
            base.OnShow(userData);

            m_ArrowData = userData as DirectionalArrowEntityData;
            if (m_ArrowData == null || m_ArrowData.FollowTarget == null)
            {
                Log.Error("DirectionalArrowEntityData is invalid.");
                return;
            }

            Transform worldUiRoot = GameEntry.UI != null ? GameEntry.UI.WorldUIRoot : null;
            if (worldUiRoot == null)
            {
                Log.Warning("WorldUIRoot is not assigned on UIComponent.");
            }
            else
            {
                CachedTransform.SetParent(worldUiRoot, false);
            }

            RefreshTransform();
        }

        protected override void OnUpdate(float elapseSeconds, float realElapseSeconds)
        {
            base.OnUpdate(elapseSeconds, realElapseSeconds);
            RefreshTransform();
        }

        protected override void OnHide(bool isShutdown, object userData)
        {
            m_ArrowData = null;
            base.OnHide(isShutdown, userData);
        }

        private void RefreshTransform()
        {
            if (m_ArrowData == null || m_ArrowData.FollowTarget == null)
            {
                return;
            }

            CachedTransform.position = m_ArrowData.FollowTarget.position;

            Vector3 toTarget = m_ArrowData.PointTarget - CachedTransform.position;
            toTarget.y = 0f;
            if (toTarget.sqrMagnitude < 1e-6f)
            {
                CachedTransform.rotation = Quaternion.Euler(DefaultEuler);
                return;
            }

            // 预制体默认 (90,0,0) 时本地 +Y 指向世界 -Z；旋转 Z 后本地 +Y → (-sin z, 0, cos z)。
            // 子节点箭头 tip 在本地 +Y（pivot 顶部），故用 Z 角让 tip 指向水平目标方向。
            float zAngle = Mathf.Atan2(-toTarget.x, toTarget.z) * Mathf.Rad2Deg;
            CachedTransform.rotation = Quaternion.Euler(DefaultEuler.x, DefaultEuler.y, zAngle);
        }
    }

    public sealed class DirectionalArrowEntityData : EntityData
    {
        public const int LogicalTypeId = 2003;

        public DirectionalArrowEntityData(int entityId) : base(entityId, LogicalTypeId)
        {
        }

        /// <summary>
        /// 跟随目标（自行车根节点）。
        /// </summary>
        public Transform FollowTarget { get; set; }

        /// <summary>
        /// 下一个要触发的路径点世界坐标。
        /// </summary>
        public Vector3 PointTarget { get; set; }

        public override void Clear()
        {
            base.Clear();
            FollowTarget = null;
            PointTarget = Vector3.zero;
        }
    }
}
