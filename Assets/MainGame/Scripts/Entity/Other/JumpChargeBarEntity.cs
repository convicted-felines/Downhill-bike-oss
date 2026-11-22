using UnityEngine;
using UnityEngine.UI;
using UnityGameFramework.Runtime;

namespace MainGame
{
    /// <summary>
    /// 角色跳跃蓄力条：挂到 <see cref="UIComponent.WorldUIRoot"/> 下，跟随目标世界坐标并面向相机。
    /// </summary>
    public class JumpChargeBarEntity : Entity
    {
        [SerializeField]
        private Image m_ProgressImage;

        private JumpChargeBarEntityData m_JumpChargeBarData;

        protected override void OnShow(object userData)
        {
            base.OnShow(userData);

            m_JumpChargeBarData = userData as JumpChargeBarEntityData;
            if (m_JumpChargeBarData == null || m_JumpChargeBarData.Target == null)
            {
                Log.Error("JumpChargeBarEntityData is invalid.");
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

            if (m_ProgressImage == null)
            {
                m_ProgressImage = GetComponentInChildren<Image>(true);
            }

            if (m_ProgressImage != null)
            {
                m_ProgressImage.fillAmount = 0f;
            }

            RefreshTransformAndProgress();
        }

        protected override void OnUpdate(float elapseSeconds, float realElapseSeconds)
        {
            base.OnUpdate(elapseSeconds, realElapseSeconds);
            RefreshTransformAndProgress();
        }

        protected override void OnHide(bool isShutdown, object userData)
        {
            m_JumpChargeBarData = null;
            if (m_ProgressImage != null)
            {
                m_ProgressImage.fillAmount = 0f;
            }

            base.OnHide(isShutdown, userData);
        }

        private void RefreshTransformAndProgress()
        {
            if (m_JumpChargeBarData == null || m_JumpChargeBarData.Target == null)
            {
                return;
            }

            CachedTransform.position = m_JumpChargeBarData.Target.position + m_JumpChargeBarData.WorldOffset;
            ApplyBillboardRotation();

            BikeController bike = m_JumpChargeBarData.Bike;
            if (bike != null && m_ProgressImage != null)
            {
                m_ProgressImage.fillAmount = bike.BunnyHopChargeNormalized;
            }
        }

        private void ApplyBillboardRotation()
        {
            Camera camera = ResolveCamera();
            if (camera == null)
            {
                return;
            }

            Vector3 faceForward = -camera.transform.forward;
            if (faceForward.sqrMagnitude > 1e-6f)
            {
                CachedTransform.rotation = Quaternion.LookRotation(faceForward.normalized, Vector3.up);
            }
        }

        private static Camera ResolveCamera()
        {
            if (GameEntry.Control != null
                && GameEntry.Control.bicycleCamera != null
                && GameEntry.Control.bicycleCamera.bicCamera != null)
            {
                return GameEntry.Control.bicycleCamera.bicCamera;
            }

            return Camera.main;
        }
    }

    public class JumpChargeBarEntityData : EntityData
    {
        public const int LogicalTypeId = 2001;

        public JumpChargeBarEntityData(int entityId) : base(entityId, LogicalTypeId)
        {
        }

        public Transform Target { get; set; }

        public BikeController Bike { get; set; }

        public Vector3 WorldOffset { get; set; }

        public override void Clear()
        {
            base.Clear();
            Target = null;
            Bike = null;
            WorldOffset = Vector3.zero;
        }
    }
}
