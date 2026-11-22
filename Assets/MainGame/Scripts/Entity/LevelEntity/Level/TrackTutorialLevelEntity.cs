namespace MainGame
{
    /// <summary>
    /// 赛道教程关卡：在竞速关卡基础上，按提示文本引导玩家依次经过路径点。
    /// </summary>
    public sealed class TrackTutorialLevelEntity : RacingLevelEntity
    {
        protected override void ShowInitialTip()
        {
            ShowInfoTip(
                GameEntry.Localization.GetUITranslationStringByTableId(UITranslationEnum.新手关语句2),
                -1f);
        }

        protected override void ShowMountedTip()
        {
            ShowInfoTip(
                GameEntry.Localization.GetUITranslationStringByTableId(UITranslationEnum.序章1提示语句),
                -1f);
        }
    }
}
