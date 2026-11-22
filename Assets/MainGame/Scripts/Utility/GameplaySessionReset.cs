using UnityGameFramework.Runtime;

namespace MainGame
{
    /// <summary>
    /// 关卡会话清理：同场景切关时回收实体/UI/音效；跨场景时由 <see cref="ProcedureChangeScene"/> 同步整包清理。
    /// </summary>
    public static class GameplaySessionReset
    {
        private static bool s_CleanupInProgress;

        /// <summary>发起 Hide 请求（异步完成），不重置实体 Id。</summary>
        public static void BeginCleanup()
        {
            if (s_CleanupInProgress)
            {
                return;
            }

            s_CleanupInProgress = true;

            GameEntry.Sound.StopAllLoadingSounds();
            GameEntry.Sound.StopAllLoadedSounds();
            GameEntry.Entity.HideAllLoadingEntities();
            GameEntry.Entity.HideAllLoadedEntities();
            GameEntry.UI.CloseAllLoadedUIForms();
            ClearGameplayTemporaryData();

            if (GameEntry.Control != null)
            {
                GameEntry.Control.BlockAllInput = false;
                GameEntry.Control.SetMainBikeEntity(null);
                GameEntry.Control.bicycleCamera = null;
            }
        }

        /// <summary>是否已无加载中/已加载实体（Hide 流程走完）。</summary>
        public static bool IsCleanupComplete()
        {
            if (GameEntry.Entity == null)
            {
                return true;
            }

            if (GameEntry.Entity.GetAllLoadingEntityIds().Length > 0)
            {
                return false;
            }

            UnityGameFramework.Runtime.Entity[] loadedEntities = GameEntry.Entity.GetAllLoadedEntities();
            return loadedEntities == null || loadedEntities.Length == 0;
        }

        /// <summary>实体回收完成后调用：重置 Id 计数与游戏速度。</summary>
        public static void FinalizeCleanup()
        {
            GameEntry.Base.ResetNormalGameSpeed();
            s_CleanupInProgress = false;
        }

        /// <summary>跨场景切关：同步清理（场景卸载会销毁实体，无需等待 Hide 完成）。</summary>
        public static void Reset()
        {
            BeginCleanup();
            FinalizeCleanup();
        }

        private static void ClearGameplayTemporaryData()
        {
            if (GameEntry.BuiltinData == null)
            {
                return;
            }

            GameEntry.BuiltinData.SetGlobalTemporaryData("mainCyclist", null);
            GameEntry.BuiltinData.SetGlobalTemporaryData("mainBike", null);
        }
    }
}
