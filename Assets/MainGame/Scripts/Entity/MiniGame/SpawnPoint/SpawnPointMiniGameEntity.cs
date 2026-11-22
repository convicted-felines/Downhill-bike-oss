using UnityEngine;

namespace MainGame
{
    /// <summary>
    /// 出生点：玩家进入触发器后确认是否设为出生点，写入持久化供下次进入自由模式时使用。
    /// 对应 <see cref="MiniGameLogicIds.SpawnPoint"/>。
    /// </summary>
    public sealed class SpawnPointMiniGameEntity : MiniGameEntityBase, IMiniGameStartPromptHost
    {
        private bool m_SuppressPromptUntilExit;

        protected override void OnHide(bool isShutdown, object userData)
        {
            MiniGameStartPromptUtility.TryCloseForHost(this);
            m_SuppressPromptUntilExit = false;
            base.OnHide(isShutdown, userData);
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!MiniGamePlayerUtility.IsMainPlayerCollider(other) || m_SuppressPromptUntilExit)
            {
                return;
            }

            if (MiniGameData != null
                && MiniGameData.SpotId > 0
                && MiniGameData.SpotId == SpawnPointPersistenceUtility.GetSavedSpawnSpotId())
            {
                return;
            }

            MiniGameStartPromptUtility.TryOpen(
                this,
                MiniGameStartPromptUtility.BuildPromptMessage(MiniGameData),
                MiniGameData != null ? MiniGameData.StaminaCost : 0);
        }

        private void OnTriggerExit(Collider other)
        {
            if (!MiniGamePlayerUtility.IsMainPlayerCollider(other))
            {
                return;
            }

            m_SuppressPromptUntilExit = false;
            MiniGameStartPromptUtility.TryCloseForHost(this);
        }

        void IMiniGameStartPromptHost.OnStartPromptConfirmed()
        {
            if (MiniGameData == null || MiniGameData.SpotId <= 0)
            {
                return;
            }

            SpawnPointPersistenceUtility.SetSavedSpawnSpotId(MiniGameData.SpotId);
        }

        void IMiniGameStartPromptHost.OnStartPromptDismissed()
        {
            m_SuppressPromptUntilExit = true;
        }
    }
}
