using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityGameFramework.Runtime;

namespace MainGame
{
    public static class ProcedureExtension 
    {
        public static ProcedureGame CurrentGameProcedure(this ProcedureComponent procedureComponent)
        {
            if(procedureComponent.CurrentProcedure is ProcedureGame procedureInstance)
            {
                return procedureInstance;
            }
            else
            {
                Log.Warning("Now procedure not gameprocedure");
                return null;
            }
        }

       
    }

}