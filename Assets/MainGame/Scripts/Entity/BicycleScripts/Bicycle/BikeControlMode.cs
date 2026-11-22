namespace MainGame
{

    /// <summary> 骑行控制：输入、物理驱动、特技、视觉倾斜与音效。 </summary>
    public class BikeControlMode_Riding : BikeControlMode
    {
        public BikeControlMode_Riding(BikeController bike) : base(bike)
        {
        }

        public override BikeControlState State => BikeControlState.骑行;

        public override void OnUpdate(float deltaTime)
        {
            _Bike.TickGameplayUpdate(deltaTime);
        }

        public override void OnFixedUpdate(float fixedDeltaTime)
        {
            _Bike.TickGameplayFixedUpdate();
        }

        public override void OnLateUpdate(float deltaTime)
        {
            _Bike.TickWheelVisualLateUpdate();
        }
    }

    /// <summary> 上车移车对齐：运动学锁定，不同步车轮视觉（避免视觉轮脱离 DOTween 移动的车架）。 </summary>
    public class BikeControlMode_Mount : BikeControlMode
    {
        public BikeControlMode_Mount(BikeController bike) : base(bike)
        {
        }

        public override BikeControlState State => BikeControlState.上车锁定;

        public override void OnUpdate(float deltaTime)
        {
            // 上车锁定期间仍刷新（含音效：车速归零后停掉惯性胎噪）。
            _Bike.TickGameplayUpdate(deltaTime);
        }

        public override void OnFixedUpdate(float fixedDeltaTime)
        {
        }

        public override void OnLateUpdate(float deltaTime)
        {
        }
    }

    /// <summary> 未骑行：刚体自由模拟，同步车轮视觉，并按车速维持胎噪。 </summary>
    public class BikeControlMode_Idle : BikeControlMode
    {
        public BikeControlMode_Idle(BikeController bike) : base(bike)
        {
        }

        public override BikeControlState State => BikeControlState.空闲;

        public override void OnUpdate(float deltaTime)
        {
            _Bike.TickGameplayUpdate(deltaTime);
        }

        public override void OnFixedUpdate(float fixedDeltaTime)
        {
        }

        public override void OnLateUpdate(float deltaTime)
        {
            _Bike.TickWheelVisualLateUpdate();
        }
    }


    public abstract class BikeControlMode
    {
        protected BikeController _Bike;

        protected BikeControlMode(BikeController bike)
        {
            _Bike = bike;
        }

        public abstract BikeControlState State { get; }

        public virtual void OnEnter(object userData = null)
        {
        }

        public virtual void OnExit(object userData = null)
        {
        }

        public abstract void OnUpdate(float deltaTime);

        public abstract void OnFixedUpdate(float fixedDeltaTime);

        public abstract void OnLateUpdate(float deltaTime);
    }
}
