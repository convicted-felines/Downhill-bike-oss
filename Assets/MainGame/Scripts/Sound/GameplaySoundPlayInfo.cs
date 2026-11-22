namespace MainGame
{
    /// <summary>传入 PlaySound 的 UserData，在播放成功回调中识别循环声道。</summary>
    public sealed class GameplaySoundPlayInfo
    {
        public int OwnerEntityId;
        public GameplayLoopSoundChannel Channel;
        public int SoundId;
    }
}
