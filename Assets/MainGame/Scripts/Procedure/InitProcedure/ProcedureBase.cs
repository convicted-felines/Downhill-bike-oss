//------------------------------------------------------------
// Game Framework
// Copyright © 2013-2021 Jiang Yin. All rights reserved.
// Homepage: https://gameframework.cn/
// Feedback: mailto:ellan@gameframework.cn
//------------------------------------------------------------

using GameFramework.Fsm;
using GameFramework.Procedure;
using UnityGameFramework.Runtime;
using ProcedureOwner = GameFramework.Fsm.IFsm<GameFramework.Procedure.IProcedureManager>;

namespace MainGame
{

    public abstract class ProcedureBase : GameFramework.Procedure.ProcedureBase
    {

        protected int m_EnterProcedure = 1;
        protected string m_EnterScene = "Menu";


        protected void ChangeToTargetProcedure(ProcedureOwner procedureOwner, ProcedureEnum procedureId)
        {
            switch (procedureId)
            {
                case ProcedureEnum.菜单流程:
                    ChangeState<ProcedureMenu>(procedureOwner);
                    break;

                case ProcedureEnum.自由模式流程:
                    ChangeState<Procedure_FreeMode>(procedureOwner);
                    break;

                case ProcedureEnum.新手教程流程:
                    ChangeState<Procedure_Tutorial>(procedureOwner);
                    break;

                case ProcedureEnum.关卡模式流程:
                    ChangeState<Procedure_LevelGame>(procedureOwner);
                    break;

                default:
                    Log.Warning("procedure not exist '{0}'.", procedureId);
                    break;
            }
        }

    }

    /// <summary>
    /// Procedure枚举。
    /// </summary>
    public enum ProcedureEnum : int
    {
        /// <summary>
        /// 未知。
        /// <summary>
        Unknown = 0,
        /// <summary>
        /// 菜单流程
        /// </summary>
        菜单流程 = 1,
        /// <summary>
        /// 自由模式流程
        /// </summary>
        自由模式流程 = 2,
        /// <summary>
        /// 新手教程流程
        /// </summary>
        新手教程流程 = 3,
        /// <summary>
        /// 关卡模式流程
        /// </summary>
        关卡模式流程 = 4,
        /// <summary>
        /// 重开关卡流程
        /// </summary>
        重开关卡流程 = 5,
    }

}
