using System.Collections.Generic;
using GameFramework.Event;
using UnityEngine;
using UnityGameFramework.Runtime;

namespace MainGame
{
    public partial class BikeController
    {
        #region 实体附加/解除

        /// <summary>
        /// 当有子实体附加到此实体时调用（角色上车）。刷新控制系统特技列表（BuiltinData 全局目录 + 存档解锁 + 可选判定过滤）。
        /// </summary>
        protected override void OnAttached(EntityLogic childEntity, Transform parentTransform, object userData)
        {
            base.OnAttached(childEntity, parentTransform, userData);

            // 检查是否是骑行者实体
            CyclistEntity rider = childEntity as CyclistEntity;
            if (rider != null)
            {
                m_CurrentRider = rider;
                SetRidingState(true);
                SyncStuntConfigFromRider(rider);
                Log.Info($"角色 (EntityId: {rider.Id}) 已上车");
                if (GameEntry.Event != null)
                {
                    GameEntry.Event.Fire(this, CyclistMountedBikeEvent.Create(rider, this));
                }
            }
        }

        /// <summary>
        /// 当子实体从此实体解除时调用（角色下车）。清除控制系统的特技配置。
        /// </summary>
        protected override void OnDetached(EntityLogic childEntity, object userData)
        {
            base.OnDetached(childEntity, userData);

            // 检查是否是当前骑行者
            if (childEntity == m_CurrentRider)
            {
                Log.Info($"角色 (EntityId: {m_CurrentRider?.Id}) 已下车");
                UnavailableBike();
            }
        }

        /// <summary>
        /// 使自行车可用（角色上车）。刷新控制系统特技列表。
        /// </summary>
        /// <param name="rider">骑行者实体</param>
        public void AvailableBike(CyclistEntity rider = null)
        {
            if (rider != null)
            {
                m_CurrentRider = rider;
                SetRidingState(true);
                SyncStuntConfigFromRider(rider);
            }
        }

        /// <summary>
        /// 使自行车不可用（角色下车）。清除控制系统的特技配置。
        /// </summary>
        public void UnavailableBike()
        {
            CancelBunnyHopCharge();
            ClearStuntConfigFromControl();
            m_CurrentRider = null;
            SetRidingState(false);
        }

        /// <summary>
        /// 将特技配置同步到控制系统（全局目录 + 存档解锁 + 可选判定过滤）。
        /// </summary>
        private void SyncStuntConfigFromRider(CyclistEntity rider)
        {
            if (GameEntry.Control == null || rider == null)
            {
                return;
            }

            if (GameEntry.BuiltinData != null)
            {
                GameEntry.BuiltinData.ApplyEffectiveStuntConfigToControl();
            }
        }

        /// <summary>
        /// 无骑手时清除控制系统的特技配置。
        /// </summary>
        private void ClearStuntConfigFromControl()
        {
            if (GameEntry.Control == null)
                return;
            GameEntry.Control.SetStuntActionConfigs(null);
            GameEntry.Control.RefreshStuntInputConfigs();
        }

        /// <summary>移车对齐挂接期间：刚体运动学且关闭车轮碰撞，避免动画与场景产生意外力。</summary>
        private bool m_IsMountSequencePhysicsLocked;

        /// <summary>是否处于上车/展示等运动学锁定（车轮碰撞关闭）。</summary>
        public bool IsMountSequencePhysicsLocked => m_IsMountSequencePhysicsLocked;

        /// <summary>上车流程开始（移车至角色）：锁定为静态运动学。</summary>
        public void BeginMountSequencePhysicsLock()
        {
            m_IsMountSequencePhysicsLocked = true;
            ApplyBikePhysicsState();
            SyncControlMode();
        }

        /// <summary>上车流程被中断（未成功挂接）：恢复未骑行的动态物理。</summary>
        public void EndMountSequencePhysicsLock()
        {
            if (!m_IsMountSequencePhysicsLocked)
            {
                return;
            }

            m_IsMountSequencePhysicsLocked = false;
            ApplyBikePhysicsState();
            SyncControlMode();
        }

        /// <summary>
        /// 设置骑行状态
        /// </summary>
        private void SetRidingState(bool isRiding)
        {
            m_IsRiding = isRiding;
            if (isRiding)
            {
                // 挂接完成后允许骑行控制（OnBike 动画期间也可输入）；移车对齐阶段仍由 m_IsMountSequencePhysicsLocked 锁定。
                m_IsMountSequencePhysicsLocked = false;
            }

            if (!isRiding)
            {
                m_steerInputFiltered = 0f;
                ResetVisualLeanPose();
                // 下车后保留胎噪，仅停空转循环；胎噪由空闲模式按车速继续驱动。
                StopRiderDependentBikeSounds();
                ResetSprintCharge();
            }

            ApplyBikePhysicsState();
            SyncControlMode();
        }

        private void ApplyBikePhysicsState()
        {
            if (bikePreCon == null || bikePreCon.bikeRigigbody == null)
            {
                return;
            }

            Rigidbody rb = bikePreCon.bikeRigigbody;

            if (m_IsMountSequencePhysicsLocked)
            {
                rb.velocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
                rb.isKinematic = true;
                SetAllWheelCollidersEnabled(false);
                return;
            }

            SetAllWheelCollidersEnabled(true);

            if (m_IsRiding)
            {
                // 上车时将车体滚转角（Z）归零，避免因地形残留姿态导致骑行起始倾斜。
                Vector3 euler = transform.eulerAngles;
                transform.rotation = Quaternion.Euler(euler.x, euler.y, 0f);

                // 骑行时由脚本驱动 WheelCollider，同时保持刚体参与物理。
                rb.isKinematic = false;
                // 方案A：控制优先，冻结滚转轴避免平衡摆振。
                if (!m_cachedBaseConstraints)
                {
                    m_baseConstraints = rb.constraints;
                    m_cachedBaseConstraints = true;
                }

                rb.constraints = m_baseConstraints | RigidbodyConstraints.FreezeRotationZ;
                // 清掉滚转角速度，避免上车后因历史角速度产生回摆。
                Vector3 localAngularVelocity = transform.InverseTransformDirection(rb.angularVelocity);
                localAngularVelocity.z = 0f;
                rb.angularVelocity = transform.TransformDirection(localAngularVelocity);
                return;
            }

            // 未骑行时由刚体与车轮自然模拟，不悬停。
            rb.isKinematic = false;
            if (!m_cachedBaseConstraints)
            {
                m_baseConstraints = rb.constraints;
                m_cachedBaseConstraints = true;
            }

            rb.constraints = m_baseConstraints;
        }

        private void SetAllWheelCollidersEnabled(bool enabled)
        {
            SetWheelColliderListEnabled(bikePreCon?.frontWheelColliders, enabled);
            SetWheelColliderListEnabled(bikePreCon?.rearWheelColliders, enabled);
        }

        private static void SetWheelColliderListEnabled(List<WheelCollider> wheels, bool enabled)
        {
            if (wheels == null)
            {
                return;
            }

            for (int i = 0; i < wheels.Count; i++)
            {
                WheelCollider wheel = wheels[i];
                if (wheel != null)
                {
                    wheel.enabled = enabled;
                }
            }
        }

        #endregion
    }
}
