using UnityEngine;
using System.Collections.Generic;

namespace MainGame
{
    /// <summary>
    /// IK权重配置集合
    /// 支持多个命名IK配置，外部根据名称调用对应的IK配置值
    /// </summary>
    [CreateAssetMenu(menuName = "Bike/Cycling IK Config")]
    public class CyclingIKConfig : ScriptableObject
    {
        [Header("IK配置列表")]
        [Tooltip("可添加多个不同名称的IK配置")]
        public List<NamedIKConfigEntry> ikConfigs = new List<NamedIKConfigEntry>();

        /// <summary>
        /// 根据名称获取IK权重配置
        /// </summary>
        /// <param name="name">配置名称</param>
        /// <returns>对应的IK权重配置，如果不存在则返回默认配置</returns>
        public IKWeightConfig GetIKWeights(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                Debug.LogWarning($"[CyclingIKConfig] 配置名称为空，返回默认配置");
                return new IKWeightConfig();
            }

            var entry = ikConfigs.Find(e => e.name == name);
            if (entry == null)
            {
                Debug.LogWarning($"[CyclingIKConfig] 未找到名称为 '{name}' 的IK配置，返回默认配置");
                return new IKWeightConfig();
            }

            return entry.config;
        }

        /// <summary>
        /// 根据配置名获取 IK 配置及默认补间时长。
        /// </summary>
        public bool TryGetIKConfig(
            string name,
            out IKWeightConfig ikWeights,
            out float enterBlendDuration)
        {
            ikWeights = null;
            enterBlendDuration = 0f;

            if (string.IsNullOrEmpty(name))
            {
                return false;
            }

            if (ikConfigs == null || ikConfigs.Count == 0)
            {
                return false;
            }

            var entry = ikConfigs.Find(e => e != null && e.name == name);
            if (entry == null || entry.config == null)
            {
                return false;
            }

            ikWeights = entry.config;
            enterBlendDuration = Mathf.Max(0f, entry.enterBlendDuration);
            return true;
        }

        /// <summary>
        /// 检查指定名称的配置是否存在
        /// </summary>
        /// <param name="name">配置名称</param>
        /// <returns>如果存在返回true，否则返回false</returns>
        public bool HasIKConfig(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            return ikConfigs.Exists(e => e.name == name);
        }
    }

    /// <summary>
    /// 命名IK配置条目
    /// </summary>
    [System.Serializable]
    public class NamedIKConfigEntry
    {
        [Tooltip("配置名称（用于外部调用）")]
        public string name;

        [Tooltip("IK权重配置")]
        public IKWeightConfig config = new IKWeightConfig();

        [Tooltip("切入该 IK 配置的默认补间时长（秒）")]
        [Min(0f)]
        public float enterBlendDuration = 0.2f;
    }


    /// <summary>
    /// 统一的IK权重配置结构，用于骑行和特技状态
    /// </summary>
    [System.Serializable]
    public class IKWeightConfig
    {
        [Tooltip("整体 IK 权重（0~1）")]
        [Range(0f, 1f)] public float globalIkWeight = 1f;

        [Tooltip("臀部 IK 整体约束权重（MultiParent 总权重）")]
        [Range(0f, 1f)] public float hipsWeight = 1f;

        [Tooltip("臀部 IK 车座源权重（三源混合时与跳跃点、起跳点共同归一化）")]
        [Range(0f, 1f)] public float hipsSeatWeight = 1f;

        [Tooltip("臀部 IK 跳跃点权重（蓄力参考点，MultiParent 第二源）")]
        [Range(0f, 1f)] public float hipsLeapPointWeight = 0f;

        [Tooltip("臀部 IK 起跳点权重（起跳对齐点，MultiParent 第三源）")]
        [Range(0f, 1f)] public float hipsTakeoffPointWeight = 0f;

        [Tooltip("胸部 IK 权重")]
        [Range(0f, 1f)] public float chestWeight = 1f;

        [Tooltip("左脚 IK 权重（踏板）")]
        [Range(0f, 1f)] public float leftFootWeight = 1f;

        [Tooltip("右脚 IK 权重（踏板）")]
        [Range(0f, 1f)] public float rightFootWeight = 1f;

        [Tooltip("左脚待机 IK 权重（地面）")]
        [Range(0f, 1f)] public float leftFootIdleWeight = 0f;

        [Tooltip("左手 IK 权重")]
        [Range(0f, 1f)] public float leftHandWeight = 1f;

        [Tooltip("右手 IK 权重")]
        [Range(0f, 1f)] public float rightHandWeight = 1f;

        [Tooltip("头部 IK 权重")]
        [Range(0f, 1f)] public float headWeight = 1f;

    }
}

