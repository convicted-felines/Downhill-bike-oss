using UnityEngine;

namespace MainGame
{
    /// <summary>
    /// 挂在滚石触发器预制体上，配置用于检测玩家的子物体触发器。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RollingStoneTriggerMiniGamePrefabConfig : MonoBehaviour
    {
        [SerializeField]
        [Tooltip("用于检测玩家进入的触发器碰撞体，建议挂在独立子物体上以便单独调整尺寸。")]
        private Collider m_Trigger;

        public Collider Trigger => m_Trigger;

        public bool TryResolveMissingReferences()
        {
            if (m_Trigger == null)
            {
                m_Trigger = FindTriggerCollider();
            }

            return m_Trigger != null;
        }

        private Collider FindTriggerCollider()
        {
            Transform namedTrigger = transform.Find("Trigger");
            if (namedTrigger != null)
            {
                Collider namedCollider = namedTrigger.GetComponent<Collider>();
                if (namedCollider != null && namedCollider.isTrigger)
                {
                    return namedCollider;
                }
            }

            Collider[] colliders = GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < colliders.Length; i++)
            {
                Collider collider = colliders[i];
                if (collider != null && collider.isTrigger)
                {
                    return collider;
                }
            }

            return null;
        }
    }
}
