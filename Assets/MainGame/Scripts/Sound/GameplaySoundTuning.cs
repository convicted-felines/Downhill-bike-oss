namespace MainGame
{
    /// <summary>玩法循环/冲击音效阈值（速度→音量映射等）。</summary>
    public static class GameplaySoundTuning
    {
        /// <summary>循环音达到配置表满音量时的速度（米/秒）。</summary>
        public const float LoopSpeedForFullVolume = 40f;

        public const float BikeRollMinSpeed = 0.4f;
        public const float BikeCoastMinSpeed = 0.8f;
        public const float BikeDriveInputThreshold = 0.05f;
        public const float BikeBrakeInputThreshold = 0.05f;
        /// <summary>风声开始播放的最低速度（米/秒）。高于停止阈值，避免临界点反复启停。</summary>
        public const float WindStartSpeed = 2.5f;

        /// <summary>风声停止的速度阈值（米/秒）。须低于 <see cref="WindStartSpeed"/>。</summary>
        public const float WindStopSpeed = 1.2f;

        /// <summary>速度持续达到起播阈值超过此时长才真正 Play（秒）。过滤原地跳尖峰，高处下落仍能触发。</summary>
        public const float WindStartHoldSeconds = 0.18f;

        /// <summary>速度持续低于停止阈值超过此时长才真正 Stop（秒）。</summary>
        public const float WindStopGraceSeconds = 0.25f;

        public const float LoopFadeInSeconds = 0.12f;
        public const float LoopFadeOutSeconds = 0.3f;

        /// <summary>
        /// 车轮短暂离地仍视为贴地（秒）。低悬挂在崎岖路面上 WheelCollider 会逐帧闪烁，
        /// 若不做宽限，胎噪/空转循环会反复 Stop→Play 产生滋滋声。
        /// </summary>
        public const float GroundedAudioGraceSeconds = 0.12f;

        /// <summary>车轮落地 / 车身碰撞：低于此冲击速度不播（米/秒，沿法线闭合速度）。</summary>
        public const float ImpactMinSpeed = 2f;

        /// <summary>车轮落地 / 车身碰撞：达到配置表满音量的冲击速度（米/秒）。与循环音的 30 独立。</summary>
        public const float ImpactSpeedForFullVolume = 16f;

        /// <summary>车身碰撞冷却，避免连续刮擦刷屏。</summary>
        public const float BodyImpactCooldownSeconds = 0.5f;

        /// <summary>车身碰撞法线向上分量超过此值视为贴地刮擦，改由车轮落地逻辑处理。</summary>
        public const float BodyImpactMaxUpNormal = 0.55f;

        /// <summary>步行脚步：低于此水平速度不播（米/秒）。</summary>
        public const float FootstepMinSpeed = 0.5f;

        /// <summary>步行脚步：两次落脚间隔（秒）。</summary>
        public const float FootstepIntervalSeconds = 0.4f;

        /// <summary>线缆传送滑行时风声音量 = 配置表 Volume × 此比例。</summary>
        public const float WindCableTransferVolumeScale = 0.5f;
    }
}
