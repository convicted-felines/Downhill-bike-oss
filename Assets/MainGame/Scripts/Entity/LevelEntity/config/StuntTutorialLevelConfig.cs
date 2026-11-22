using System.Collections.Generic;
using UnityEngine;

namespace MainGame
{
    [System.Serializable]
    public sealed class StuntTutorialRequirement
    {
        [SerializeField]
        [Tooltip("要引导的特技配置资产")]
        private StuntActionData m_Stunt;

        [SerializeField]
        [Tooltip("本关需要完整释放的次数")]
        private int m_RequiredCount = 1;

        public StuntActionData Stunt => m_Stunt;

        public int RequiredCount => Mathf.Max(1, m_RequiredCount);

        public string ResolveDisplayName()
        {
            return m_Stunt != null ? m_Stunt.stuntDisplayName : null;
        }
    }

    /// <summary>
    /// 特技指引关卡配置：出生点、跳跃触发点、滑板公园与本关需完成的特技及次数。
    /// </summary>
    public sealed class StuntTutorialLevelConfig : LevelEntityConfigBase
    {
        [SerializeField]
        private Transform m_PlayerSpawn;

        [SerializeField]
        private Transform m_jumpPoint;

        [SerializeField]
        private GameObject 滑板公园;

        [SerializeField]
        private List<StuntTutorialRequirement> m_StuntRequirements = new List<StuntTutorialRequirement>();

        public Transform PlayerSpawn => m_PlayerSpawn;

        public Transform JumpPoint => m_jumpPoint;

        public GameObject SkatePark => 滑板公园;

        public IReadOnlyList<StuntTutorialRequirement> StuntRequirements => m_StuntRequirements;
    }
}
