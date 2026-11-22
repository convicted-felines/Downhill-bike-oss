using UnityEngine;

namespace MainGame
{
    public abstract class CyclistActionMode
    {

        public CyclistActionMode(CyclistEntity cyclist)
        {
            _CyclistEntity = cyclist;
        }

        protected CyclistEntity _CyclistEntity;
        protected BikeController _BikeController;

        public abstract CyclistState State { get; }
        public abstract void OnEnter(object userData = null);
        public abstract void OnExit(object userData = null);
        public abstract void OnUpdate(float deltaTime);
        public abstract void OnFixedUpdate(float fixedDeltaTime);
        public abstract void OnLateUpdate(float deltaTime);


    }
}