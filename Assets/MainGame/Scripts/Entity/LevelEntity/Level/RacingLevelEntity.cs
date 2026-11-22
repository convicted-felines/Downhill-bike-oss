namespace MainGame
{
    /// <summary>
    /// 竞速关卡通用实体：沿路径点行驶，依次经过全部路径点后通关。
    /// 车型由预制体 <see cref="RacingLevelConfig.SpawnBikeType"/> 配置；子类可覆盖提示文案（如教程关）。
    /// </summary>
    public class RacingLevelEntity : WaypointTutorialLevelEntityBase
    {
        private const float MountedTipCloseDelaySeconds = 2f;

        protected override float MountedTipCloseDelayAfterFirstWaypoint => MountedTipCloseDelaySeconds;
    }
}
