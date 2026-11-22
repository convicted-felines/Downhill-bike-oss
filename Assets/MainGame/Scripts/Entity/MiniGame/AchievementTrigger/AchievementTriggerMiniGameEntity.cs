using UnityEngine;

namespace MainGame
{
    /// <summary>
    /// 成就触发：玩家进入触发器后解锁成就、发放放置点配置金币并隐藏，仅可交互一次（RefreshTime=-1）。
    /// 金币数量见 <see cref="MiniGameEntityData.Reward"/>（放置点 Reward 字段）。
    /// 触发后打开结果提示弹窗，文案取自 <see cref="UITranslationEnum.结语"/>。
    /// 对应 <see cref="MiniGameLogicIds.AchievementTrigger"/>。
    /// </summary>
    public sealed class AchievementTriggerMiniGameEntity : MiniGameEntityBase
    {
        private void OnTriggerEnter(Collider other)
        {
            if (!MiniGamePlayerUtility.IsMainPlayerCollider(other))
            {
                return;
            }

            GameEntry.BuiltinData?.TryObtainAchievement(AchievementEnum.比山高);

            string epilogue = GameEntry.Localization != null
                ? GameEntry.Localization.GetUITranslationStringByTableId(UITranslationEnum.结语)
                : null;
            MiniGameStartPromptUtility.TryOpenResult(
                string.IsNullOrEmpty(epilogue) ? UITranslationEnum.结语.ToString() : epilogue);

            TryCompleteTrigger();
        }
    }
}
