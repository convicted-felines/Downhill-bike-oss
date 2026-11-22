using UnityEngine;

namespace MainGame
{
    /// <summary>
    /// 拾取类小游戏：玩家角色或自行车进入触发器后隐藏并发奖。
    /// 对应 <see cref="MiniGameLogicIds.Pickup"/> / <see cref="MiniGameEnum.金币拾取"/>。
    /// </summary>
    public sealed class PickupMiniGameEntity : MiniGameEntityBase
    {
        private const float EffectYOffset = 0.75f;

        private void OnTriggerEnter(Collider other)
        {
            if (!MiniGamePlayerUtility.IsMainPlayerCollider(other))
            {
                return;
            }

            TryCompleteTrigger();
        }

        protected override void TryGrantConfiguredReward()
        {
            SpawnGoldPickupEffect();
            base.TryGrantConfiguredReward();

            if (MiniGameData == null || MiniGameData.Reward <= 0 || GameEntry.Sound == null)
            {
                return;
            }

            GameEntry.Sound.PlaySound(SoundEnum.获得金币);
        }

        private void SpawnGoldPickupEffect()
        {
            if (GameEntry.Entity == null || CachedTransform == null)
            {
                return;
            }

            Vector3 effectPosition = CachedTransform.position + Vector3.up * EffectYOffset;
            GameEntry.Entity.ShowGoldPickupEffect(effectPosition);
        }
    }
}
