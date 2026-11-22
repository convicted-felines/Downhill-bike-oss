using UnityEngine;

namespace MainGame
{
    /// <summary>
    /// 滚石触发器子触发器相对实体根的局部位姿与尺寸，由场景 Spot 导出至 Manifest。
    /// </summary>
    [System.Serializable]
    public struct MiniGameSpotRollingStoneTriggerData
    {
        [SerializeField]
        private bool m_HasValue;

        [SerializeField]
        private Vector3 m_LocalPosition;

        [SerializeField]
        private Quaternion m_LocalRotation;

        [SerializeField]
        private Vector3 m_Size;

        [SerializeField]
        private Vector3 m_Center;

        public bool HasValue => m_HasValue;

        public Vector3 LocalPosition => m_LocalPosition;

        public Quaternion LocalRotation => m_LocalRotation;

        public Vector3 Size => m_Size;

        public Vector3 Center => m_Center;

        public static MiniGameSpotRollingStoneTriggerData None => default;

        public static MiniGameSpotRollingStoneTriggerData FromTrigger(Transform entityRoot, Collider trigger)
        {
            if (entityRoot == null || trigger == null)
            {
                return None;
            }

            Transform triggerTransform = trigger.transform;
            Vector3 localPosition;
            Quaternion localRotation;
            if (triggerTransform.parent == entityRoot)
            {
                localPosition = triggerTransform.localPosition;
                localRotation = triggerTransform.localRotation;
            }
            else
            {
                localPosition = entityRoot.InverseTransformPoint(triggerTransform.position);
                localRotation = Quaternion.Inverse(entityRoot.rotation) * triggerTransform.rotation;
            }

            Vector3 size = Vector3.one;
            Vector3 center = Vector3.zero;
            if (trigger is BoxCollider boxCollider)
            {
                size = boxCollider.size;
                center = boxCollider.center;
            }
            else if (trigger is SphereCollider sphereCollider)
            {
                float diameter = sphereCollider.radius * 2f;
                size = new Vector3(diameter, diameter, diameter);
                center = sphereCollider.center;
            }
            else if (trigger is CapsuleCollider capsuleCollider)
            {
                size = new Vector3(
                    capsuleCollider.radius * 2f,
                    capsuleCollider.height,
                    capsuleCollider.radius * 2f);
                center = capsuleCollider.center;
            }

            return new MiniGameSpotRollingStoneTriggerData
            {
                m_HasValue = true,
                m_LocalPosition = localPosition,
                m_LocalRotation = localRotation,
                m_Size = size,
                m_Center = center,
            };
        }

        public void ApplyTo(Collider trigger)
        {
            if (!m_HasValue || trigger == null)
            {
                return;
            }

            Transform triggerTransform = trigger.transform;
            triggerTransform.localPosition = m_LocalPosition;
            triggerTransform.localRotation = m_LocalRotation;

            if (trigger is BoxCollider boxCollider)
            {
                boxCollider.size = m_Size;
                boxCollider.center = m_Center;
                return;
            }

            if (trigger is SphereCollider sphereCollider)
            {
                sphereCollider.radius = Mathf.Max(m_Size.x, m_Size.y, m_Size.z) * 0.5f;
                sphereCollider.center = m_Center;
                return;
            }

            if (trigger is CapsuleCollider capsuleCollider)
            {
                capsuleCollider.radius = Mathf.Max(m_Size.x, m_Size.z) * 0.5f;
                capsuleCollider.height = m_Size.y;
                capsuleCollider.center = m_Center;
            }
        }
    }
}
