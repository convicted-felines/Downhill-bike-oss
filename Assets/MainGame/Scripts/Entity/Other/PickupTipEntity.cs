using TMPro;
using UnityEngine;
using UnityGameFramework.Runtime;

namespace MainGame
{
    /// <summary>
    /// 世界空间提示：挂到 <see cref="UIComponent.WorldUIRoot"/> 下，跟随目标并面向相机。
    /// 文案由 <see cref="PickupTipEntityData.TipTranslation"/> 指定。
    /// </summary>
    public sealed class PickupTipEntity : Entity
    {
        private PickupTipEntityData m_PickupTipData;
        private TMP_Text m_TipText;

        protected override void OnInit(object userData)
        {
            base.OnInit(userData);
            m_TipText = GetComponentInChildren<TMP_Text>(true);
        }

        protected override void OnShow(object userData)
        {
            base.OnShow(userData);

            m_PickupTipData = userData as PickupTipEntityData;
            if (m_PickupTipData == null || m_PickupTipData.Target == null)
            {
                Log.Error("PickupTipEntityData is invalid.");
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

            ApplyTipText();
            RefreshTransform();
        }

        protected override void OnUpdate(float elapseSeconds, float realElapseSeconds)
        {
            base.OnUpdate(elapseSeconds, realElapseSeconds);
            RefreshTransform();
        }

        protected override void OnHide(bool isShutdown, object userData)
        {
            m_PickupTipData = null;
            base.OnHide(isShutdown, userData);
        }

        private void ApplyTipText()
        {
            if (m_TipText == null)
            {
                return;
            }

            UITranslationEnum translation = m_PickupTipData != null
                ? m_PickupTipData.TipTranslation
                : UITranslationEnum.拾取提示;
            string tip = GameEntry.Localization != null
                ? GameEntry.Localization.GetUITranslationStringByTableId(translation)
                : null;
            m_TipText.text = string.IsNullOrEmpty(tip) ? translation.ToString() : tip;
        }

        private void RefreshTransform()
        {
            if (m_PickupTipData == null || m_PickupTipData.Target == null)
            {
                return;
            }

            CachedTransform.position = m_PickupTipData.Target.TransformPoint(m_PickupTipData.LocalOffset);
            ApplyBillboardRotation();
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

    public sealed class PickupTipEntityData : EntityData
    {
        public const int LogicalTypeId = 2002;

        public PickupTipEntityData(int entityId) : base(entityId, LogicalTypeId)
        {
            TipTranslation = UITranslationEnum.拾取提示;
        }

        public Transform Target { get; set; }

        /// <summary>相对 <see cref="Target"/> 的局部偏移。</summary>
        public Vector3 LocalOffset { get; set; }

        public UITranslationEnum TipTranslation { get; set; }

        public override void Clear()
        {
            base.Clear();
            Target = null;
            LocalOffset = Vector3.zero;
            TipTranslation = UITranslationEnum.拾取提示;
        }
    }
}
