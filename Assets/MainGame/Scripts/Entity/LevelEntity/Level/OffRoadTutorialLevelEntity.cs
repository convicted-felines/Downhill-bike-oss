namespace MainGame
{
    /// <summary>
    /// 越野教程关卡：在竞速关卡基础上，按提示文本引导玩家依次经过路径点。
    /// </summary>
    public sealed class OffRoadTutorialLevelEntity : RacingLevelEntity
    {
        private const float InitialTipDurationSeconds = 10f;

        protected override void ShowInitialTip()
        {
            ShowInfoTip(
                GameEntry.Localization.GetUITranslationStringByTableId(UITranslationEnum.序章2提示语句),
                InitialTipDurationSeconds);
        }

        protected override void ShowMountedTip()
        {
            ShowInfoTip(
                GameEntry.Localization.GetUITranslationStringByTableId(UITranslationEnum.序章1提示语句),
                -1f);
        }
    }
}
