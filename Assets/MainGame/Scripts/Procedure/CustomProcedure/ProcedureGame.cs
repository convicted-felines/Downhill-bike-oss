using System;
using System.Collections.Generic;
using System.ComponentModel;
using GameFramework;
using GameFramework.Event;
using UnityEngine;
using UnityEngine.PlayerLoop;
using UnityGameFramework.Runtime;
using ProcedureOwner = GameFramework.Fsm.IFsm<GameFramework.Procedure.IProcedureManager>;

namespace MainGame
{
    /// <summary>
    /// 菜单与游戏关卡共用的基类：仅负责发起「切场景 + 切流程」请求，不包含关卡体力、限时等游戏逻辑。
    /// </summary>
    public abstract class ProcedureFlowBase : ProcedureBase
    {
        protected bool m_LeaveGame = false;
        protected ProcedureEnum m_toProcedureId = ProcedureEnum.菜单流程;
        protected string m_TargetSceneName = string.Empty;
        protected bool m_HasPendingFlowTransition = false;

        public const string WillOpenUIKey = "WillOpenUIKey";
        protected List<UIFormEnum> m_OpenUINextProcedure = new List<UIFormEnum>();

        protected override void OnEnter(ProcedureOwner procedureOwner)
        {
            base.OnEnter(procedureOwner);
            m_HasPendingFlowTransition = false;
            m_LeaveGame = false;
            m_OpenUINextProcedure.Clear();
        }

        protected override void OnUpdate(ProcedureOwner procedureOwner, float elapseSeconds, float realElapseSeconds)
        {
            base.OnUpdate(procedureOwner, elapseSeconds, realElapseSeconds);

            if (m_LeaveGame)
            {
                return;
            }

            if (m_HasPendingFlowTransition)
            {
                if (TryTransitionInSameScene(procedureOwner))
                {
                    m_HasPendingFlowTransition = false;
                    return;
                }

                int openUiCount = m_OpenUINextProcedure.Count;
                int[] uiFormId = new int[openUiCount];
                for (int i = 0; i < openUiCount; i++)
                {
                    uiFormId[i] = (int)m_OpenUINextProcedure[i];
                }

                procedureOwner.SetData<VarInt32Array>(WillOpenUIKey,uiFormId);

                procedureOwner.SetData<VarInt32>(ProcedureChangeScene.NextProcedureIdKey, (int)m_toProcedureId);
                procedureOwner.SetData<VarString>(ProcedureChangeScene.NextSceneNameKey, m_TargetSceneName);
                ChangeState<ProcedureChangeScene>(procedureOwner);
                m_LeaveGame = true;
            }
        }

        public void StartGame(ProcedureEnum procedureEnum)
        {
            if (procedureEnum == ProcedureEnum.Unknown)
            {
                return;
            }

            m_toProcedureId = procedureEnum;
            m_HasPendingFlowTransition = true;
        }

        public void StartGame(ProcedureEnum procedureEnum, string sceneName)
        {
            if (procedureEnum == ProcedureEnum.Unknown)
            {
                return;
            }

            if (sceneName == null)
            {
                Log.Warning("Scene name is invalid.");
                return;
            }

            m_toProcedureId = procedureEnum;
            m_TargetSceneName = sceneName;
            m_HasPendingFlowTransition = true;
        }

        public void StartGame(ProcedureEnum procedureEnum, SceneEnum sceneEnum)
        {
            if (procedureEnum == ProcedureEnum.Unknown)
            {
                return;
            }

            DRScene scene = GameEntry.DataTable.GetDataRow<DRScene>((int)sceneEnum);
            if (scene == null)
            {
                Log.Warning("Scene '{0}' not found.", sceneEnum);
                return;
            }

            if (string.IsNullOrEmpty(scene.AssetName))
            {
                Log.Warning("Scene '{0}' can not resolve asset name.", sceneEnum);
                return;
            }

            m_toProcedureId = procedureEnum;
            m_TargetSceneName = scene.AssetName;
            m_HasPendingFlowTransition = true;
        }

        public void BackToMenu()
        {
            StartGame(ProcedureEnum.菜单流程, SceneEnum.菜单场景);
        }
        public void BackToMenu_andOpenUI(UIFormEnum[] ids)
        {
            m_OpenUINextProcedure.AddRange(ids);
            BackToMenu();
        }

        public bool TryStartLevel(int levelId)
        {
            if (levelId <= 0)
            {
                return false;
            }

            DRGameLevel drLevel = GameEntry.DataTable.GetDataRow<DRGameLevel>(levelId);
            if (drLevel == null)
            {
                return false;
            }

            ProcedureEnum procedureEnum = (ProcedureEnum)drLevel.ProcedureId;
            if (procedureEnum == ProcedureEnum.Unknown || procedureEnum == ProcedureEnum.菜单流程)
            {
                return false;
            }

            DRScene drScene = GameEntry.DataTable.GetDataRow<DRScene>(drLevel.SceneId);
            if (drScene == null || string.IsNullOrEmpty(drScene.AssetName))
            {
                return false;
            }

            GameEntry.BuiltinData.SetCurrentLevelId(levelId);
            StartGame(procedureEnum, drScene.AssetName);
            return true;
        }

        private bool TryTransitionInSameScene(ProcedureOwner procedureOwner)
        {
            if (!(this is ProcedureGame procedureGame))
            {
                return false;
            }

            if (string.IsNullOrEmpty(m_TargetSceneName))
            {
                return false;
            }

            string targetSceneAssetName = AssetUtility.GetSceneAsset(m_TargetSceneName);
            if (!GameEntry.Scene.SceneIsLoaded(targetSceneAssetName)
                || GameEntry.Scene.SceneIsUnloading(targetSceneAssetName))
            {
                return false;
            }

            procedureGame.PrepareLeaveForInPlaceTransition();
            procedureOwner.SetData<VarInt32>(
                ProcedureInPlaceLevelRestart.TargetProcedureIdKey,
                (int)m_toProcedureId);
            ChangeState<ProcedureInPlaceLevelRestart>(procedureOwner);
            return true;
        }

       
        
    }

    /// <summary>
    /// 关卡向游戏流程基类：负责会话 UI、限时、结算，并按配置表加载 <see cref="LevelEntityBase"/>。
    /// </summary>
    public class ProcedureGame : ProcedureFlowBase, ILevelEntityHost
    {
        private bool m_StandardGameplayExitFlowPending = false;

        protected SceneEnum m_SceneId;
        protected GameLevelEnum m_gameLevelId;

        protected bool m_StandardLevelClearPending = false;
        private bool m_LevelEndFormShown = false;

        private int m_ConfigTimeLimitSeconds;
        private float m_LevelTimeRemainingSeconds;
        private int m_ConfigGoldReward;
        private DRGameLevel m_CurrentLevelConfig;
        private string m_CurrentLevelOtherData = string.Empty;

        protected LevelEntityBase m_ActiveLevelEntity;
        private int m_PendingLevelEntityId;
        private bool m_SubscribedLevelEntityEvents;
        private bool m_InPlaceLevelTransition;

        protected bool HasConfigLevelTimeLimit => m_ConfigTimeLimitSeconds > 0;

        private Transform m_PendingBicycleCameraFollowTarget;

        public int CurrentLevelId => GameEntry.BuiltinData != null ? GameEntry.BuiltinData.GetCurrentLevelId() : 0;

        public DRGameLevel CurrentLevelConfig => m_CurrentLevelConfig;

        public string CurrentLevelOtherData => m_CurrentLevelOtherData ?? string.Empty;

        public bool IsStandardGameplayFinished => m_StandardLevelClearPending || m_StandardGameplayExitFlowPending;

        /// <summary>来自关卡预制体 <see cref="LevelEntityConfigBase.GoldReward"/> 的通关金币基数。</summary>
        public int ConfigGoldReward => m_ConfigGoldReward;

        public bool StandardGameplayExitFlowPending
        {
            get { return m_StandardGameplayExitFlowPending; }
            set { m_StandardGameplayExitFlowPending = value; }
        }

        public bool StandardLevelClearPending
        {
            get { return m_StandardLevelClearPending; }
            set { m_StandardLevelClearPending = value; }
        }

        protected virtual bool UseStandardLevelResultForms => true;

        protected virtual bool ShouldLoadLevelEntityOnEnter => true;

        public LevelEntityBase ActiveLevelEntity => m_ActiveLevelEntity;

        internal void PrepareLeaveForInPlaceTransition()
        {
            m_InPlaceLevelTransition = true;
        }

        public void RequestEarlyBicycleCamera()
        {
            GameEntry.Entity.ShowBicycleCamera();
        }

        public void RetargetBicycleCameraTo(Entity cyclist)
        {
            RetargetBicycleCameraToCyclist(cyclist);
        }

        protected void RetargetBicycleCameraToCyclist(Entity cyclist)
        {
            if (cyclist == null)
            {
                return;
            }

            Transform rider = cyclist.CachedTransform;
            BicycleCamera camera = GameEntry.Control != null ? GameEntry.Control.bicycleCamera : null;
            if (camera != null && camera.Available)
            {
                camera.SetFollowCyclist(rider);
                m_PendingBicycleCameraFollowTarget = null;
            }
            else
            {
                m_PendingBicycleCameraFollowTarget = rider;
            }
        }

        protected virtual void LoadGameUIForm()
        {
            GameEntry.UI.LoadGameControl();
            GameEntry.UI.OpenUIForm(UIFormEnum.特技输入显示窗口);
            GameEntry.UI.OpenUIForm(UIFormEnum.游戏选项窗口);
        }

        protected void ApplyPendingBicycleCameraFollowIfNeeded(ShowEntitySuccessEventArgs ne)
        {
            if (ne == null || m_PendingBicycleCameraFollowTarget == null)
            {
                return;
            }

            if (ne.EntityLogicType != typeof(BicycleCamera))
            {
                return;
            }

            if (GameEntry.Control != null && GameEntry.Control.bicycleCamera != null && GameEntry.Control.bicycleCamera.Available)
            {
                GameEntry.Control.bicycleCamera.SetFollowCyclist(m_PendingBicycleCameraFollowTarget);
                m_PendingBicycleCameraFollowTarget = null;
            }
        }

        protected void ClearBicycleCameraFollow()
        {
            m_PendingBicycleCameraFollowTarget = null;
            if (GameEntry.Control != null && GameEntry.Control.bicycleCamera != null)
            {
                GameEntry.Control.bicycleCamera.ClearFollowCyclist();
            }
        }

        protected override void OnEnter(ProcedureOwner procedureOwner)
        {
            base.OnEnter(procedureOwner);
            GameEntry.ProgressObserver?.OnProcedureEnter(GetType());
            m_LevelEndFormShown = false;
            m_StandardGameplayExitFlowPending = false;
            m_StandardLevelClearPending = false;
            m_ConfigTimeLimitSeconds = 0;
            m_LevelTimeRemainingSeconds = 0f;
            m_ConfigGoldReward = 0;
            m_CurrentLevelConfig = null;
            m_CurrentLevelOtherData = string.Empty;
            m_ActiveLevelEntity = null;
            m_PendingLevelEntityId = 0;

            ApplyLevelConfigOnEnter();
            LoadGameUIForm();
            SubscribeLevelEntityEvents();
            if (ShouldLoadLevelEntityOnEnter)
            {
                if (!TryLoadLevelEntityFromConfig())
                {
                    LoadFallbackLevelEntity();
                }
            }
        }

        /// <summary>配置表无 levelId 或未匹配到表行时，由子类提供默认关卡实体（如教程、菜单进入的自由模式）。</summary>
        protected virtual void LoadFallbackLevelEntity()
        {
        }

        protected override void OnLeave(ProcedureOwner procedureOwner, bool isShutdown)
        {
            UnsubscribeLevelEntityEvents();
            m_PendingBicycleCameraFollowTarget = null;
            m_ActiveLevelEntity = null;
            m_PendingLevelEntityId = 0;
            GameEntry.ProgressObserver?.OnProcedureLeave(GetType());
            base.OnLeave(procedureOwner, isShutdown);

            bool keepLevelId = m_InPlaceLevelTransition
                || (!isShutdown && m_LeaveGame && m_HasPendingFlowTransition && m_toProcedureId != ProcedureEnum.菜单流程);
            if (!keepLevelId)
            {
                GameEntry.BuiltinData.SetCurrentLevelId(0);
            }

            m_InPlaceLevelTransition = false;
        }

        protected override void OnUpdate(ProcedureOwner procedureOwner, float elapseSeconds, float realElapseSeconds)
        {
            base.OnUpdate(procedureOwner, elapseSeconds, realElapseSeconds);

            if (m_LeaveGame)
            {
                return;
            }

            UpdateLevelTimeLimit(realElapseSeconds);

            if (UseStandardLevelResultForms && !m_LevelEndFormShown)
            {
                if (m_StandardLevelClearPending)
                {
                    m_LevelEndFormShown = true;
                    OnGameEnd();
                    GameEntry.UI.OpenUIForm(UIFormEnum.关卡结束弹窗, new LevelEndFormData { ProcedureGame = this, IsVictory = true });
                }
                else if (m_StandardGameplayExitFlowPending)
                {
                    m_LevelEndFormShown = true;
                    OnGameEnd();
                    GameEntry.UI.OpenUIForm(UIFormEnum.关卡结束弹窗, new LevelEndFormData { ProcedureGame = this, IsVictory = false });
                }
            }
        }

        public void NotifyLevelEntityReady(LevelEntityBase levelEntity, LevelEntityConfigBase config)
        {
            m_ActiveLevelEntity = levelEntity;

            int timeLimitSeconds = m_CurrentLevelConfig != null ? m_CurrentLevelConfig.TimeLimit : 0;
            if (timeLimitSeconds > 0)
            {
                ApplyLevelTimeLimit(timeLimitSeconds);
            }

            if (config != null)
            {
                m_ConfigGoldReward = config.GoldReward;
            }

            ProgressObserverBridge.NotifyLevelReady(levelEntity);
        }

        public void NotifyLevelEntityLoadFailed(string reason)
        {
            Log.Error("ProcedureGame: level entity load failed ({0}).", reason);
            StartGame(ProcedureEnum.菜单流程, SceneEnum.菜单场景);
        }

        public void NotifyLevelComplete(object userData = null)
        {
            HandleLevelEntityCompleted(userData);
        }

        public void NotifyLevelFailed(object userData = null)
        {
            HandleLevelEntityFailed(userData);
        }

        public int SpawnCyclistFromLoadout(Vector3 position, Quaternion rotation)
        {
            return GameEntry.Entity.SpawnCyclistFromLoadout(position, rotation);
        }

        public int SpawnBikeFromLoadout(Vector3 position, Quaternion rotation)
        {
            return GameEntry.Entity.SpawnBikeFromLoadout(position, rotation);
        }

        public void SetInputMode(InputMode mode)
        {
            GameEntry.Control.SetInputManager(mode);
        }

        public void SetBlockAllInput(bool block)
        {
            if (GameEntry.Control != null)
            {
                GameEntry.Control.BlockAllInput = block;
            }
        }

        protected virtual void HandleLevelEntityCompleted(object userData)
        {
            int levelId = CurrentLevelId;
            if (levelId > 0)
            {
                GameEntry.Setting.MarkLevelCompleted(levelId);
            }

            StandardLevelClearPending = true;
        }

        protected virtual void HandleLevelEntityFailed(object userData)
        {
            StandardGameplayExitFlowPending = true;
            if (GameEntry.Control != null)
            {
                GameEntry.Control.BlockAllInput = true;
            }
        }

        protected bool TryLoadLevelEntity(int logicId, string prefabName, string otherData, int levelId)
        {
            if (!LevelEntityRegistry.TryGetLogicType(logicId, out Type logicType))
            {
                NotifyLevelEntityLoadFailed($"unknown logic id {logicId}");
                return false;
            }

            if (string.IsNullOrEmpty(prefabName))
            {
                NotifyLevelEntityLoadFailed("empty prefab name");
                return false;
            }

            LevelEntityBootstrapData data = new LevelEntityBootstrapData(CommonUtility.PermanentId, logicId)
            {
                LevelHost = this,
                PrefabAssetName = prefabName,
                LevelId = levelId,
                OtherData = otherData,
            };

            m_PendingLevelEntityId = data.Id;
            GameEntry.Entity.ShowLevelEntity(logicType, data);
            return true;
        }

        protected bool TryLoadLevelEntityFromConfig()
        {
            int levelId = CurrentLevelId;
            if (levelId <= 0)
            {
                return false;
            }

            DRGameLevel drLevel = GameEntry.DataTable.GetDataRow<DRGameLevel>(levelId);
            if (drLevel == null)
            {
                NotifyLevelEntityLoadFailed($"missing DRGameLevel row {levelId}");
                return false;
            }

            m_CurrentLevelConfig = drLevel;
            m_CurrentLevelOtherData = drLevel.OtherData ?? string.Empty;
            return TryLoadLevelEntity(drLevel.EntityLogicId, drLevel.EntityName, m_CurrentLevelOtherData, levelId);
        }

        private void ApplyLevelConfigOnEnter()
        {
            int levelId = CurrentLevelId;
            if (levelId <= 0)
            {
                return;
            }

            DRGameLevel drLevel = GameEntry.DataTable.GetDataRow<DRGameLevel>(levelId);
            if (drLevel == null)
            {
                Log.Warning("ProcedureGame: level id {0} has no DRGameLevel row.", levelId);
                return;
            }

            m_CurrentLevelConfig = drLevel;
            m_CurrentLevelOtherData = drLevel.OtherData ?? string.Empty;

            if (!GameEntry.BuiltinData.TryConsumeStaminaForLevelStart(levelId))
            {
                int required = Mathf.Max(0, drLevel.Stamina);
                PlatformResourceResolveResult resolveResult = GameEntry.Platform != null
                    ? GameEntry.Platform.HandleInsufficientStamina(required)
                    : PlatformResourceResolveResult.Unresolved;

                if (resolveResult == PlatformResourceResolveResult.ResolvedImmediately
                    && GameEntry.BuiltinData.TryConsumeStaminaForLevelStart(levelId))
                {
                    return;
                }

                Log.Warning("ProcedureGame: stamina not enough for level {0}, return to menu.", levelId);
                StartGame(ProcedureEnum.菜单流程, SceneEnum.菜单场景);
                return;
            }
        }

        private void ApplyLevelTimeLimit(int timeLimitSeconds)
        {
            m_ConfigTimeLimitSeconds = Mathf.Max(0, timeLimitSeconds);
            m_LevelTimeRemainingSeconds = m_ConfigTimeLimitSeconds;
            if (m_ConfigTimeLimitSeconds > 0)
            {
                OpenLevelTimerDisplay();
            }
        }

        private void SubscribeLevelEntityEvents()
        {
            if (m_SubscribedLevelEntityEvents || GameEntry.Event == null)
            {
                return;
            }

            GameEntry.Event.Subscribe(ShowEntitySuccessEventArgs.EventId, OnLevelEntityShowSuccess);
            GameEntry.Event.Subscribe(ShowEntityFailureEventArgs.EventId, OnLevelEntityShowFailure);
            m_SubscribedLevelEntityEvents = true;
        }

        private void UnsubscribeLevelEntityEvents()
        {
            if (!m_SubscribedLevelEntityEvents || GameEntry.Event == null)
            {
                return;
            }

            GameEntry.Event.Unsubscribe(ShowEntitySuccessEventArgs.EventId, OnLevelEntityShowSuccess);
            GameEntry.Event.Unsubscribe(ShowEntityFailureEventArgs.EventId, OnLevelEntityShowFailure);
            m_SubscribedLevelEntityEvents = false;
        }

        private void OnLevelEntityShowSuccess(object sender, GameEventArgs e)
        {
            ShowEntitySuccessEventArgs ne = e as ShowEntitySuccessEventArgs;
            if (ne == null)
            {
                return;
            }

            ApplyPendingBicycleCameraFollowIfNeeded(ne);

            if (m_PendingLevelEntityId == 0 || ne.Entity.Id != m_PendingLevelEntityId)
            {
                return;
            }

            m_PendingLevelEntityId = 0;
            m_ActiveLevelEntity = ne.Entity.Logic as LevelEntityBase;
            if (m_ActiveLevelEntity == null)
            {
                NotifyLevelEntityLoadFailed("level entity logic type mismatch");
            }
        }

        private void OnLevelEntityShowFailure(object sender, GameEventArgs e)
        {
            ShowEntityFailureEventArgs ne = e as ShowEntityFailureEventArgs;
            if (ne == null || m_PendingLevelEntityId == 0 || ne.EntityId != m_PendingLevelEntityId)
            {
                return;
            }

            m_PendingLevelEntityId = 0;
            NotifyLevelEntityLoadFailed(ne.ErrorMessage);
        }

        private void UpdateLevelTimeLimit(float realElapseSeconds)
        {
            if (m_ConfigTimeLimitSeconds <= 0 || m_StandardLevelClearPending || m_StandardGameplayExitFlowPending)
            {
                return;
            }

            m_LevelTimeRemainingSeconds -= realElapseSeconds;
            if (m_LevelTimeRemainingSeconds < 0f)
            {
                m_LevelTimeRemainingSeconds = 0f;
            }

            UpdateLevelTimerDisplay();

            if (m_LevelTimeRemainingSeconds <= 0f)
            {
                m_StandardGameplayExitFlowPending = true;
                if (GameEntry.Control != null)
                {
                    GameEntry.Control.BlockAllInput = true;
                }

                Log.Info("ProcedureGame: level time limit reached, standard gameplay exit flow pending.");
            }
        }

        private void OpenLevelTimerDisplay()
        {
            TimerForm.TimerParams timerParams = new TimerForm.TimerParams
            {
                Mode = TimerForm.TimerMode.Manual,
                StartSeconds = m_LevelTimeRemainingSeconds,
                CountdownDuration = Mathf.Max(0f, m_LevelTimeRemainingSeconds),
                AutoStart = false,
                Prefix = "剩余 ",
                Suffix = string.Empty,
                ShowMilliseconds = false,
                ForceShowHours = false,
                DisplayFormat = TimerForm.TimerDisplayFormat.MinutesSeconds
            };

            if (!GameEntry.UI.HasUIForm(UIFormEnum.计时显示窗口))
            {
                GameEntry.UI.OpenUIForm(UIFormEnum.计时显示窗口, timerParams);
                return;
            }

            TimerForm timerForm = GameEntry.UI.GetUIForm(UIFormEnum.计时显示窗口) as TimerForm;
            timerForm?.Configure(timerParams, false);
        }

        private void UpdateLevelTimerDisplay()
        {
            TimerForm timerForm = GameEntry.UI.GetUIForm(UIFormEnum.计时显示窗口) as TimerForm;
            timerForm?.UpdateDisplay(m_LevelTimeRemainingSeconds);
        }

        private void CloseLevelTimerDisplay()
        {
            if (!GameEntry.UI.HasUIForm(UIFormEnum.计时显示窗口))
            {
                return;
            }

            TimerForm timerForm = GameEntry.UI.GetUIForm(UIFormEnum.计时显示窗口) as TimerForm;
            if (timerForm != null)
            {
                GameEntry.UI.CloseUIForm(timerForm.UIForm);
            }
        }

        protected virtual void OnGameEnd()
        {
            CloseLevelTimerDisplay();
            GameEntry.Control.BlockAllGameConrol();
        }
    }
}
