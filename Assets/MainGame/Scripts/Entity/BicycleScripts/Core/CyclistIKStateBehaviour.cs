using UnityEngine;
using UnityGameFramework.Runtime;

namespace MainGame
{
    /// <summary>
    /// 挂在 Animator 状态上的 IK 行为：
    /// 进入状态时切换到指定 IK 配置；离开状态时不打断补间（由下一状态的 OnStateEnter 接管，避免切态时权重卡在中间值）。
    /// </summary>
    public class CyclistIKStateBehaviour : StateMachineBehaviour
    {
        [Tooltip("进入该状态时要应用的 IK 配置名称（来自 CyclingIKConfig.ikConfigs）")]
        public string ikConfigName;

        [Tooltip("进入该状态的 IK 过渡时长（秒）。< 0 时使用配置里的默认时长")]
        public float enterBlendDuration = -1f;

        public override void OnStateEnter(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
        {
            if (layerIndex != 0 || string.IsNullOrEmpty(ikConfigName))
            {
                return;
            }

            CyclistEntity cyclist = animator != null ? animator.GetComponentInParent<CyclistEntity>() : null;
            if (cyclist == null)
            {
                return;
            }

            Log.Info("set ik config: " + ikConfigName);

            cyclist.TryBlendCyclingIKByConfigName(ikConfigName, enterBlendDuration);
        }

        // 不在 OnStateExit 中 Kill 补间：下一状态 OnStateEnter 会先 Kill 再启动新补间；
        // 若在 Exit 时 Kill，切 OnBike→onbike_idle 等链路时权重会卡在 ~0.8 的中间值。
    }
}
