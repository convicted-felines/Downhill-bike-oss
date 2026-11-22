using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using UnityEngine;
using UnityGameFramework.Runtime;

namespace MainGame
{
    public abstract class InputManagerBase
    {
        public InputManagerBase(ControlComponent cont)
        {
            controlComponent = cont;
        }
        protected ControlComponent controlComponent = null;
        public abstract void UpdataInput(ref InputData inputData);
        public abstract void OnEnable();
        public abstract void OnDisable();
    }



}