using UnityGameFramework.Runtime;
using ProcedureOwner = GameFramework.Fsm.IFsm<GameFramework.Procedure.IProcedureManager>;

namespace MainGame
{
    /// <summary>
    /// 同场景切关：不卸载场景、不走 <see cref="ProcedureChangeScene"/>，
    /// 等待上一关实体全部 Hide 回池后，再重新进入目标 <see cref="ProcedureGame"/> 子流程。
    /// </summary>
    public class ProcedureInPlaceLevelRestart : ProcedureBase
    {
        public const string TargetProcedureIdKey = "InPlaceRestart.TargetProcedureId";

        private ProcedureEnum m_TargetProcedureId = ProcedureEnum.Unknown;

        protected override void OnEnter(ProcedureOwner procedureOwner)
        {
            base.OnEnter(procedureOwner);

            int procedureId = procedureOwner.GetData<VarInt32>(TargetProcedureIdKey);
            m_TargetProcedureId = (ProcedureEnum)procedureId;
            if (m_TargetProcedureId == ProcedureEnum.Unknown)
            {
                Log.Error("ProcedureInPlaceLevelRestart: invalid target procedure id.");
                return;
            }

            GameplaySessionReset.BeginCleanup();
        }

        protected override void OnUpdate(ProcedureOwner procedureOwner, float elapseSeconds, float realElapseSeconds)
        {
            base.OnUpdate(procedureOwner, elapseSeconds, realElapseSeconds);

            if (m_TargetProcedureId == ProcedureEnum.Unknown)
            {
                ChangeState<ProcedureMenu>(procedureOwner);
                return;
            }

            if (!GameplaySessionReset.IsCleanupComplete())
            {
                return;
            }

            GameplaySessionReset.FinalizeCleanup();
            ChangeToTargetProcedure(procedureOwner, m_TargetProcedureId);
        }
    }
}
