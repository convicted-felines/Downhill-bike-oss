using System.Collections.Generic;
using UnityEngine;
using UnityGameFramework.Runtime;

namespace MainGame
{
    /// <summary>
    /// 踢球玩法：按 Spot 配置放置一个或多个足球，全部进入球门后完成；球进门后隐藏。
    /// 对应 <see cref="MiniGameLogicIds.KickBall"/>。
    /// </summary>
    public sealed class KickBallMiniGameEntity : MiniGameEntityBase
    {
        private KickBallMiniGamePrefabConfig m_PrefabConfig;
        private Rigidbody m_BallTemplate;
        private Collider m_GoalTrigger;
        private MiniGameKickBallGoalTrigger m_GoalTriggerRelay;

        private readonly List<Rigidbody> m_ActiveBalls = new List<Rigidbody>();
        private readonly List<Rigidbody> m_ClonedBalls = new List<Rigidbody>();
        private readonly HashSet<Rigidbody> m_ScoredBalls = new HashSet<Rigidbody>();

        private Vector3 m_TemplateLocalPosition;
        private Quaternion m_TemplateLocalRotation;
        private Vector3 m_TemplateLocalScale;
        private bool m_HasRecordedTemplatePose;

        protected override void OnInit(object userData)
        {
            base.OnInit(userData);

            m_PrefabConfig = GetComponent<KickBallMiniGamePrefabConfig>();
            if (m_PrefabConfig == null)
            {
                Log.Error("{0}: missing {1}.", nameof(KickBallMiniGameEntity), nameof(KickBallMiniGamePrefabConfig));
                return;
            }

            if (!m_PrefabConfig.TryResolveMissingReferences())
            {
                Log.Error("{0}: failed to resolve ball or goal trigger.", nameof(KickBallMiniGameEntity));
                return;
            }

            m_BallTemplate = m_PrefabConfig.Ball;
            m_GoalTrigger = m_PrefabConfig.GoalTrigger;
            RecordTemplatePose();
        }

        protected override void OnShow(object userData)
        {
            base.OnShow(userData);

            if (m_BallTemplate == null || m_GoalTrigger == null)
            {
                return;
            }

            ClearClonedBalls();
            m_ScoredBalls.Clear();
            m_ActiveBalls.Clear();

            if (MiniGameData != null)
            {
                ApplyGoalLayout(MiniGameData.KickBallGoal);
                SetupBalls(MiniGameData.KickBallBalls);
            }
            else
            {
                SetupDefaultBall();
            }

            Physics.SyncTransforms();
            BindGoalTriggerRelay();
        }

        protected override void OnHide(bool isShutdown, object userData)
        {
            UnbindGoalTriggerRelay();
            ClearClonedBalls();
            RestoreTemplateBall();
            m_ActiveBalls.Clear();
            m_ScoredBalls.Clear();
            base.OnHide(isShutdown, userData);
        }

        internal void HandleBallEnteredGoal(Rigidbody ball)
        {
            if (ball == null || m_ScoredBalls.Contains(ball) || !m_ActiveBalls.Contains(ball))
            {
                return;
            }

            m_ScoredBalls.Add(ball);
            SpawnFogEffectAtBall(ball);
            if (GameEntry.Sound != null)
            {
                GameEntry.Sound.PlaySound(SoundEnum.获得金币);
            }

            HideBall(ball);

            if (m_ScoredBalls.Count >= m_ActiveBalls.Count)
            {
                CompleteKickBallSuccess();
            }
        }

        private const float SuccessHideDelaySeconds = 2f;

        private void CompleteKickBallSuccess()
        {
            // 限时踢球由 TimedKickBall 决定是否延迟隐藏踢球实体。
            if (MiniGameData != null && MiniGameData.Spot is TimedKickBallSessionHost)
            {
                TryCompleteTrigger();
                return;
            }

            if (MiniGameData != null && MiniGameData.RefreshTime != 0)
            {
                TryCompleteTriggerDeferredHide(SuccessHideDelaySeconds);
                return;
            }

            TryCompleteTrigger();
        }

        private static void SpawnFogEffectAtBall(Rigidbody ball)
        {
            if (ball == null || GameEntry.Entity == null)
            {
                return;
            }

            Transform ballTransform = ball.transform;
            GameEntry.Entity.ShowFogEffect(ballTransform.position, ballTransform.lossyScale);
        }

        private void RecordTemplatePose()
        {
            if (m_BallTemplate == null)
            {
                return;
            }

            Transform ballTransform = m_BallTemplate.transform;
            m_TemplateLocalPosition = ballTransform.localPosition;
            m_TemplateLocalRotation = ballTransform.localRotation;
            m_TemplateLocalScale = ballTransform.localScale;
            m_HasRecordedTemplatePose = true;
        }

        private void ApplyGoalLayout(MiniGameSpotKickBallGoalData goalLayout)
        {
            if (!goalLayout.HasValue || m_GoalTrigger == null)
            {
                return;
            }

            goalLayout.ApplyTo(m_GoalTrigger);
        }

        private void SetupBalls(MiniGameSpotKickBallBallData[] ballData)
        {
            if (ballData == null || ballData.Length == 0)
            {
                SetupDefaultBall();
                return;
            }

            ApplyBallPose(m_BallTemplate, ballData[0]);
            ShowBall(m_BallTemplate);
            m_ActiveBalls.Add(m_BallTemplate);

            Transform ballParent = m_BallTemplate.transform.parent;
            for (int i = 1; i < ballData.Length; i++)
            {
                Rigidbody clone = CloneBall(ballParent);
                if (clone == null)
                {
                    continue;
                }

                ApplyBallPose(clone, ballData[i]);
                ShowBall(clone);
                m_ClonedBalls.Add(clone);
                m_ActiveBalls.Add(clone);
            }
        }

        private void SetupDefaultBall()
        {
            RestoreTemplateBall();
            ShowBall(m_BallTemplate);
            m_ActiveBalls.Add(m_BallTemplate);
        }

        private Rigidbody CloneBall(Transform parent)
        {
            if (m_BallTemplate == null)
            {
                return null;
            }

            GameObject cloneObject = Object.Instantiate(m_BallTemplate.gameObject, parent);
            cloneObject.name = m_BallTemplate.gameObject.name;
            Rigidbody clone = cloneObject.GetComponent<Rigidbody>();
            if (clone == null)
            {
                Object.Destroy(cloneObject);
                Log.Warning("{0}: cloned ball missing Rigidbody.", nameof(KickBallMiniGameEntity));
                return null;
            }

            return clone;
        }

        private static void ApplyBallPose(Rigidbody ball, MiniGameSpotKickBallBallData ballData)
        {
            if (ball == null)
            {
                return;
            }

            Transform ballTransform = ball.transform;
            ballTransform.position = ballData.Position;
            ballTransform.rotation = ballData.Rotation;
            ApplyWorldScale(ballTransform, ballData.Scale);
            ResetBallPhysics(ball);
        }

        private static void ApplyWorldScale(Transform target, Vector3 worldScale)
        {
            Transform parent = target.parent;
            if (parent == null)
            {
                target.localScale = worldScale;
                return;
            }

            Vector3 parentLossy = parent.lossyScale;
            target.localScale = new Vector3(
                SafeDivide(worldScale.x, parentLossy.x),
                SafeDivide(worldScale.y, parentLossy.y),
                SafeDivide(worldScale.z, parentLossy.z));
        }

        private static float SafeDivide(float value, float divisor)
        {
            return Mathf.Abs(divisor) > 0.0001f ? value / divisor : value;
        }

        private static void ResetBallPhysics(Rigidbody ball)
        {
            if (ball == null)
            {
                return;
            }

            ball.velocity = Vector3.zero;
            ball.angularVelocity = Vector3.zero;
            ball.WakeUp();
        }

        private static void ShowBall(Rigidbody ball)
        {
            if (ball == null)
            {
                return;
            }

            if (!ball.gameObject.activeSelf)
            {
                ball.gameObject.SetActive(true);
            }

            ResetBallPhysics(ball);
        }

        private static void HideBall(Rigidbody ball)
        {
            if (ball == null)
            {
                return;
            }

            ball.velocity = Vector3.zero;
            ball.angularVelocity = Vector3.zero;
            ball.gameObject.SetActive(false);
        }

        private void RestoreTemplateBall()
        {
            if (!m_HasRecordedTemplatePose || m_BallTemplate == null)
            {
                return;
            }

            Transform ballTransform = m_BallTemplate.transform;
            ballTransform.localPosition = m_TemplateLocalPosition;
            ballTransform.localRotation = m_TemplateLocalRotation;
            ballTransform.localScale = m_TemplateLocalScale;
            ShowBall(m_BallTemplate);
            Physics.SyncTransforms();
        }

        private void ClearClonedBalls()
        {
            for (int i = 0; i < m_ClonedBalls.Count; i++)
            {
                Rigidbody clone = m_ClonedBalls[i];
                if (clone != null)
                {
                    Object.Destroy(clone.gameObject);
                }
            }

            m_ClonedBalls.Clear();
        }

        private void BindGoalTriggerRelay()
        {
            if (m_GoalTrigger == null)
            {
                return;
            }

            if (m_GoalTriggerRelay == null)
            {
                m_GoalTriggerRelay = m_GoalTrigger.GetComponent<MiniGameKickBallGoalTrigger>();
                if (m_GoalTriggerRelay == null)
                {
                    m_GoalTriggerRelay = m_GoalTrigger.gameObject.AddComponent<MiniGameKickBallGoalTrigger>();
                }
            }

            m_GoalTriggerRelay.Bind(this);
        }

        private void UnbindGoalTriggerRelay()
        {
            if (m_GoalTriggerRelay != null)
            {
                m_GoalTriggerRelay.Unbind();
            }
        }
    }
}
