using UnityEngine;

namespace MainGame
{
    /// <summary>
    /// 由 <see cref="ProcedureGame"/> 实现：关卡实体请求服务与上报胜负。
    /// </summary>
    public interface ILevelEntityHost
    {
        int CurrentLevelId { get; }

        DRGameLevel CurrentLevelConfig { get; }

        string CurrentLevelOtherData { get; }

        /// <summary>关卡实体加载并就绪（Config 已解析）后回调，用于应用预制体上的限时等参数。</summary>
        void NotifyLevelEntityReady(LevelEntityBase levelEntity, LevelEntityConfigBase config);

        /// <summary>关卡实体加载或初始化失败。</summary>
        void NotifyLevelEntityLoadFailed(string reason);

        void NotifyLevelComplete(object userData = null);

        void NotifyLevelFailed(object userData = null);

        void RequestEarlyBicycleCamera();

        void RetargetBicycleCameraTo(Entity cyclist);

        int SpawnCyclistFromLoadout(Vector3 position, Quaternion rotation);

        int SpawnBikeFromLoadout(Vector3 position, Quaternion rotation);

        void SetInputMode(InputMode mode);

        void SetBlockAllInput(bool block);

        bool IsStandardGameplayFinished { get; }
    }
}
