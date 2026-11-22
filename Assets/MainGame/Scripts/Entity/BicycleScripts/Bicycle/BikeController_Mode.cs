using System.Collections.Generic;
using UnityGameFramework.Runtime;

namespace MainGame
{
    public partial class BikeController
    {
        private BikeControlState m_ControlState = BikeControlState.空闲;
        private BikeControlMode m_CurrentControlMode;
        private readonly Dictionary<BikeControlState, BikeControlMode> m_ControlModeCache = new Dictionary<BikeControlState, BikeControlMode>();

        public BikeControlState ControlState => m_ControlState;

        private void InitControlMode()
        {
            m_ControlState = BikeControlState.空闲;
            m_CurrentControlMode = null;
            SyncControlMode();
        }

        private BikeControlState ResolveControlState()
        {
            if (m_IsMountSequencePhysicsLocked)
            {
                return BikeControlState.上车锁定;
            }

            if (m_IsRiding)
            {
                return BikeControlState.骑行;
            }

            return BikeControlState.空闲;
        }

        private void SyncControlMode()
        {
            BikeControlState target = ResolveControlState();
            if (m_CurrentControlMode != null && m_ControlState == target)
            {
                RefreshCapabilities();
                return;
            }

            m_CurrentControlMode?.OnExit();
            m_ControlState = target;
            m_CurrentControlMode = GetOrCreateControlMode(target);
            if (m_CurrentControlMode == null)
            {
                Log.Error($"无法创建自行车控制模式 {target}");
                RefreshCapabilities();
                return;
            }

            m_CurrentControlMode.OnEnter();
            RefreshCapabilities();
        }

        private BikeControlMode GetOrCreateControlMode(BikeControlState state)
        {
            if (m_ControlModeCache.TryGetValue(state, out BikeControlMode cachedMode))
            {
                return cachedMode;
            }

            BikeControlMode newMode = CreateControlModeInstance(state);
            if (newMode != null)
            {
                m_ControlModeCache[state] = newMode;
            }

            return newMode;
        }

        private BikeControlMode CreateControlModeInstance(BikeControlState state)
        {
            switch (state)
            {
                case BikeControlState.空闲:
                    return new BikeControlMode_Idle(this);
                case BikeControlState.上车锁定:
                    return new BikeControlMode_Mount(this);
                case BikeControlState.骑行:
                    return new BikeControlMode_Riding(this);
                default:
                    Log.Error($"未知的自行车控制模式: {state}");
                    return null;
            }
        }
    }
}
