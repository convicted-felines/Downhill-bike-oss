using GameFramework;
using GameFramework.Event;
using System;
using UnityGameFramework.Runtime;
using ProcedureOwner = GameFramework.Fsm.IFsm<GameFramework.Procedure.IProcedureManager>;

namespace MainGame
{
    /// <summary>
    /// 主菜单流程：菜单 UI、展示实体/地形，以及发起切场景；不继承游戏关卡流程（无体力、限时、结算等逻辑）。
    /// 打开商店时回收菜单展示实体，关闭后再创建，以便与商店展示复用角色/车辆对象池实例。
    /// </summary>
    public class ProcedureMenu : ProcedureFlowBase
    {
        private MenuForm m_menuForm;
        private int m_MenuDisplayEntityId;
        private int m_PendingMenuDisplayRestoreFrames;

        protected override void OnEnter(ProcedureOwner procedureOwner)
        {
            PlayerLoadoutExtension.EnsureDefaults();
            UIExtension.EnsureStaminaFormEventBridge();
            GameEntry.ProgressObserver?.OnProcedureEnter(typeof(ProcedureMenu));

            GameEntry.Event.Subscribe(OpenUIFormSuccessEventArgs.EventId, OnOpenUIFormSuccess);
            ShopFormGameplayBridge.ShopOpened += OnShopFormOpenedRecycleMenuDisplay;
            ShopFormGameplayBridge.ShopClosed += OnShopFormClosedRestoreMenuDisplay;

            ShowMenuDisplayModel();
            GameEntry.UI.OpenUIForm(UIFormEnum.主界面, this);

            OpenUIFromData(procedureOwner);

            base.OnEnter(procedureOwner);
        }

        protected override void OnLeave(ProcedureOwner procedureOwner, bool isShutdown)
        {
            m_PendingMenuDisplayRestoreFrames = 0;
            HideMenuDisplayModel(isShutdown);

            ShopFormGameplayBridge.ShopClosed -= OnShopFormClosedRestoreMenuDisplay;
            ShopFormGameplayBridge.ShopOpened -= OnShopFormOpenedRecycleMenuDisplay;
            GameEntry.Event.Unsubscribe(OpenUIFormSuccessEventArgs.EventId, OnOpenUIFormSuccess);

            base.OnLeave(procedureOwner, isShutdown);
            GameEntry.ProgressObserver?.OnProcedureLeave(typeof(ProcedureMenu));
        }

        protected override void OnUpdate(ProcedureOwner procedureOwner, float elapseSeconds, float realElapseSeconds)
        {
            base.OnUpdate(procedureOwner, elapseSeconds, realElapseSeconds);
            if (m_PendingMenuDisplayRestoreFrames <= 0)
            {
                return;
            }

            m_PendingMenuDisplayRestoreFrames--;
            if (m_PendingMenuDisplayRestoreFrames > 0)
            {
                return;
            }

            ShowMenuDisplayModel();
        }

        private void OnShopFormOpenedRecycleMenuDisplay()
        {
            if (!ReferenceEquals(GameEntry.Procedure.CurrentProcedure, this))
            {
                return;
            }

            m_PendingMenuDisplayRestoreFrames = 0;
            HideMenuDisplayModel(isShutdown: false);
        }

        private void OnShopFormClosedRestoreMenuDisplay(ShopFormGameplayBridge.ShopClosedArgs args)
        {
            if (!ReferenceEquals(GameEntry.Procedure.CurrentProcedure, this))
            {
                return;
            }

            m_PendingMenuDisplayRestoreFrames = ShopFormGameplayBridge.EntityRecycleWaitFrames;
        }

        private void ShowMenuDisplayModel()
        {
            if (GameEntry.Entity == null)
            {
                return;
            }

            if (m_MenuDisplayEntityId != 0 && GameEntry.Entity.HasEntity(m_MenuDisplayEntityId))
            {
                return;
            }

            m_MenuDisplayEntityId = CommonUtility.PermanentId;
            MenuDisplayModelData data = new MenuDisplayModelData(m_MenuDisplayEntityId, 1)
            {
                AssetName = "MenuDisplayModel",
            };
            GameEntry.Entity.ShowMenuDisplayModel(data);
        }

        private void HideMenuDisplayModel(bool isShutdown)
        {
            if (m_MenuDisplayEntityId == 0 || GameEntry.Entity == null)
            {
                m_MenuDisplayEntityId = 0;
                return;
            }

            if (!isShutdown && GameEntry.Entity.HasEntity(m_MenuDisplayEntityId))
            {
                GameEntry.Entity.HideEntity(m_MenuDisplayEntityId);
            }

            m_MenuDisplayEntityId = 0;
        }

        private void OnOpenUIFormSuccess(object sender, GameEventArgs e)
        {
            OpenUIFormSuccessEventArgs ne = e as OpenUIFormSuccessEventArgs;

            if (ne != null && ne.UserData != this)
            {
                return;
            }

            if (ne.UIForm.Logic is MenuForm)
            {
                m_menuForm = (MenuForm)ne.UIForm.Logic;
            }
        }

        protected virtual void OpenUIFromData(ProcedureOwner procedureOwner)
        {
            VarInt32Array varData = procedureOwner.GetData<VarInt32Array>(WillOpenUIKey);
            if (varData == null)
            {
                return;
            }

            int[] uiFormId = varData;

            foreach (var id in uiFormId)
            {
                UIFormEnum uiId = (UIFormEnum)id;
                if (Enum.IsDefined(typeof(UIFormEnum), uiId))
                {
                    GameEntry.UI.OpenUIForm(uiId, this);
                }
            }

            procedureOwner.RemoveData(WillOpenUIKey);
        }
    }
}
