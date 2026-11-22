using UnityEngine;

namespace MainGame
{
    /// <summary>
    /// 挂在踢球小游戏预制体上，配置刚体球与目标触发器引用。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class KickBallMiniGamePrefabConfig : MonoBehaviour
    {
        [SerializeField]
        private Rigidbody m_Ball;

        [SerializeField]
        private Collider m_GoalTrigger;

        public Rigidbody Ball => m_Ball;

        public Collider GoalTrigger => m_GoalTrigger;

        public bool TryResolveMissingReferences()
        {
            if (m_Ball == null)
            {
                Rigidbody[] rigidbodies = GetComponentsInChildren<Rigidbody>(true);
                for (int i = 0; i < rigidbodies.Length; i++)
                {
                    Rigidbody rigidbody = rigidbodies[i];
                    if (rigidbody != null && rigidbody.gameObject.name == "ball")
                    {
                        m_Ball = rigidbody;
                        break;
                    }
                }
            }

            if (m_GoalTrigger == null)
            {
                Collider[] colliders = GetComponentsInChildren<Collider>(true);
                for (int i = 0; i < colliders.Length; i++)
                {
                    Collider collider = colliders[i];
                    if (collider != null && collider.isTrigger && collider.gameObject != m_Ball?.gameObject)
                    {
                        m_GoalTrigger = collider;
                        break;
                    }
                }
            }

            return m_Ball != null && m_GoalTrigger != null;
        }
    }
}
