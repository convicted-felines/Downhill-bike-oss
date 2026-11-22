using ProcedureOwner = GameFramework.Fsm.IFsm<GameFramework.Procedure.IProcedureManager>;

namespace MainGame
{
    /// <summary>
    /// 新手教程流程：首次进入时按 <see cref="GameLevelEnum.序章0"/>（GameLevel id=1）加载关卡配置。
    /// </summary>
    public class Procedure_Tutorial : ProcedureGame
    {
        private const int DefaultTutorialLevelId = (int)GameLevelEnum.序章0;

        protected override void OnEnter(ProcedureOwner procedureOwner)
        {
            if (CurrentLevelId <= 0)
            {
                GameEntry.BuiltinData.SetCurrentLevelId(DefaultTutorialLevelId);
            }

            base.OnEnter(procedureOwner);
        }
    }
}
