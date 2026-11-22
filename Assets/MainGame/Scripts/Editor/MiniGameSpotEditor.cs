#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace MainGame.Editor
{
    [CustomEditor(typeof(MiniGameSpot))]
    public sealed class MiniGameSpotEditor : UnityEditor.Editor
    {
        private SerializedProperty m_MiniGameType;
        private SerializedProperty m_DescriptionTranslation;
        private SerializedProperty m_SpotId;
        private SerializedProperty m_LinkedSpot;
        private SerializedProperty m_CableTransferDuration;
        private SerializedProperty m_ShowcaseCameraPoint;
        private SerializedProperty m_CableRevealDuration;
        private SerializedProperty m_ShowcaseCameraMoveDuration;
        private SerializedProperty m_LoadDistance;
        private SerializedProperty m_Reward;
        private SerializedProperty m_StaminaCost;
        private SerializedProperty m_RefreshTime;
        private SerializedProperty m_WaypointsParent;
        private SerializedProperty m_ChallengeSessionSpotsParent;
        private SerializedProperty m_TimeLimitSeconds;
        private SerializedProperty m_RequiredScore;
        private SerializedProperty m_RollingStoneSpawnPointsParent;
        private SerializedProperty m_RollingStoneSpawnCooldownSeconds;
        private SerializedProperty m_KickBallBallsParent;

        private void OnEnable()
        {
            m_MiniGameType = serializedObject.FindProperty("m_MiniGameType");
            m_DescriptionTranslation = serializedObject.FindProperty("m_DescriptionTranslation");
            m_SpotId = serializedObject.FindProperty("m_SpotId");
            m_LinkedSpot = serializedObject.FindProperty("m_LinkedSpot");
            m_CableTransferDuration = serializedObject.FindProperty("m_CableTransferDuration");
            m_ShowcaseCameraPoint = serializedObject.FindProperty("m_ShowcaseCameraPoint");
            m_CableRevealDuration = serializedObject.FindProperty("m_CableRevealDuration");
            m_ShowcaseCameraMoveDuration = serializedObject.FindProperty("m_ShowcaseCameraMoveDuration");
            m_LoadDistance = serializedObject.FindProperty("m_LoadDistance");
            m_Reward = serializedObject.FindProperty("m_Reward");
            m_StaminaCost = serializedObject.FindProperty("m_StaminaCost");
            m_RefreshTime = serializedObject.FindProperty("m_RefreshTime");
            m_WaypointsParent = serializedObject.FindProperty("m_WaypointsParent");
            m_ChallengeSessionSpotsParent = serializedObject.FindProperty("m_ChallengeSessionSpotsParent");
            m_TimeLimitSeconds = serializedObject.FindProperty("m_TimeLimitSeconds");
            m_RequiredScore = serializedObject.FindProperty("m_RequiredScore");
            m_RollingStoneSpawnPointsParent = serializedObject.FindProperty("m_RollingStoneSpawnPointsParent");
            m_RollingStoneSpawnCooldownSeconds = serializedObject.FindProperty("m_RollingStoneSpawnCooldownSeconds");
            m_KickBallBallsParent = serializedObject.FindProperty("m_KickBallBallsParent");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            EditorGUILayout.PropertyField(m_MiniGameType);
            EditorGUILayout.PropertyField(m_DescriptionTranslation);
            EditorGUILayout.PropertyField(m_SpotId);

            MiniGameEnum miniGameType = (MiniGameEnum)m_MiniGameType.intValue;
            if (MiniGameSpotCableTransferConfigUtility.IsCableTransferTowerType(miniGameType))
            {
                EditorGUILayout.Space(6f);
                EditorGUILayout.LabelField("线缆传送塔配置", EditorStyles.boldLabel);
                EditorGUILayout.PropertyField(m_LinkedSpot, new GUIContent("目标传送塔"));
                DrawLinkedSpotValidationHelpBox();
                EditorGUILayout.PropertyField(m_CableTransferDuration);
                EditorGUILayout.PropertyField(m_ShowcaseCameraPoint, new GUIContent("展示相机点"));
                EditorGUILayout.PropertyField(m_CableRevealDuration, new GUIContent("线缆延长时长"));
                EditorGUILayout.PropertyField(m_ShowcaseCameraMoveDuration, new GUIContent("相机缓动时长"));
                EditorGUILayout.HelpBox(
                    "组装完成展示：先锁定输入并将摄像机缓动到「展示相机点」，再从本塔将连接线延长到目标塔，结束后相机回位并恢复控制。未配置展示相机点时不播放展示，直接显示完整线缆。",
                    MessageType.Info);
            }

            EditorGUILayout.PropertyField(m_LoadDistance);
            EditorGUILayout.PropertyField(m_Reward);
            EditorGUILayout.PropertyField(m_StaminaCost);
            EditorGUILayout.PropertyField(m_RefreshTime);

            if (MiniGameSpotWaypointConfigUtility.IsWaypointChallengeType(miniGameType))
            {
                EditorGUILayout.Space(6f);
                EditorGUILayout.LabelField("路径点挑战配置", EditorStyles.boldLabel);
                EditorGUILayout.PropertyField(m_TimeLimitSeconds);
                EditorGUILayout.PropertyField(m_WaypointsParent);

                MiniGameSpot spot = (MiniGameSpot)target;
                MiniGameSpotWaypointData[] waypoints = spot.GetWaypointData();
                EditorGUILayout.HelpBox(
                    $"当前路径点数量：{waypoints.Length}。请在 WaypointsParent 下按顺序放置子物体作为路径点。\n" +
                    "自动对齐会按路径切线设置每道门的旋转：+X（扁门薄轴）朝向来车方向；" +
                    "第一道门朝向本玩法触发点，转弯处取前后切线中间角。对齐后可再手动微调。",
                    MessageType.Info);

                bool yawOnly = EditorGUILayout.ToggleLeft(
                    new GUIContent("仅 Y 轴转向（XZ 归零，无俯仰）", "开启后只改门板 Y 角，并对齐时把世界旋转 X/Z 归零；关闭则允许沿坡俯仰。"),
                    MiniGameWaypointOrientationUtility.YawOnly);
                if (yawOnly != MiniGameWaypointOrientationUtility.YawOnly)
                {
                    MiniGameWaypointOrientationUtility.YawOnly = yawOnly;
                }

                using (new EditorGUI.DisabledScope(spot.WaypointsParent == null || waypoints.Length == 0))
                {
                    if (GUILayout.Button("自动对齐路径点门角度", GUILayout.Height(28f)))
                    {
                        MiniGameWaypointOrientationUtility.AlignWaypointGates(spot);
                    }
                }

                EditorGUILayout.Space(4f);
                EditorGUILayout.LabelField("玩法会话子物体", EditorStyles.boldLabel);
                EditorGUILayout.PropertyField(m_ChallengeSessionSpotsParent);

                MiniGameSpotChallengeSessionEntry[] sessionSpots = spot.GetChallengeSessionSpotData();
                EditorGUILayout.HelpBox(
                    $"当前会话子物体数量：{sessionSpots.Length}。请在 ChallengeSessionSpotsParent 下放置子物体并挂载 {nameof(MiniGameSpot)}（如站立平台、滚石触发器等）；这些物体仅在玩家开始玩法时创建，完成或失败后回收，不会作为独立放置点流式加载。",
                    MessageType.Info);
            }

            if (MiniGameSpotRollingStoneConfigUtility.IsRollingStoneTriggerType(miniGameType))
            {
                EditorGUILayout.Space(6f);
                EditorGUILayout.LabelField("滚石触发器配置", EditorStyles.boldLabel);
                EditorGUILayout.PropertyField(m_RollingStoneSpawnCooldownSeconds);
                EditorGUILayout.PropertyField(m_RollingStoneSpawnPointsParent);

                MiniGameSpot spot = (MiniGameSpot)target;
                MiniGameSpotRollingStoneSpawnData[] spawnPoints = spot.GetRollingStoneSpawnData();
                EditorGUILayout.HelpBox(
                    $"当前滚石生成点数量：{spawnPoints.Length}。请在 RollingStoneSpawnPointsParent 下放置子物体，并挂载 {nameof(MiniGameRollingStoneSpawnPoint)}；Transform 决定滚石生成位置、旋转与尺寸（建议均匀缩放）。实体下唯一的 Trigger 子物体局部位置/旋转与 BoxCollider Size 会导出到 Manifest，运行时创建实体时还原。",
                    MessageType.Info);
            }

            if (MiniGameSpotKickBallConfigUtility.IsKickBallType(miniGameType))
            {
                EditorGUILayout.Space(6f);
                EditorGUILayout.LabelField(
                    MiniGameSpotKickBallConfigUtility.IsTimedKickBallType(miniGameType)
                        ? "限时踢球玩法配置"
                        : "踢球玩法配置",
                    EditorStyles.boldLabel);

                if (MiniGameSpotKickBallConfigUtility.IsTimedKickBallType(miniGameType))
                {
                    EditorGUILayout.PropertyField(m_TimeLimitSeconds);
                }

                EditorGUILayout.PropertyField(m_KickBallBallsParent);

                MiniGameSpot spot = (MiniGameSpot)target;
                MiniGameSpotKickBallBallData[] balls = spot.GetKickBallBallData();
                MiniGameSpotKickBallGoalData goal = spot.GetKickBallGoalData();
                string timedHint = MiniGameSpotKickBallConfigUtility.IsTimedKickBallType(miniGameType)
                    ? "运行时先创建一般任务点，确认后生成踢球实体并开始倒计时。\n"
                    : string.Empty;
                EditorGUILayout.HelpBox(
                    timedHint +
                    $"当前足球数量：{balls.Length}；球门布局：{(goal.HasValue ? "已捕获" : "未找到")}。\n" +
                    $"请在 KickBallBallsParent 下放置子物体并挂载 {nameof(MiniGameKickBallBallPoint)}；Transform 决定足球位置、旋转与尺寸。\n" +
                    "请在本放置点下放置名为 Goal 或 球门 的触发器子物体，其局部位置/旋转与 Collider Size 会导出到 Manifest，运行时还原到实体球门。",
                    MessageType.Info);
            }

            if (MiniGameSpotStuntScoringConfigUtility.IsStuntScoringType(miniGameType))
            {
                EditorGUILayout.Space(6f);
                EditorGUILayout.LabelField("特技计分玩法配置", EditorStyles.boldLabel);
                EditorGUILayout.PropertyField(m_TimeLimitSeconds);
                EditorGUILayout.PropertyField(m_RequiredScore);
                EditorGUILayout.HelpBox(
                    "运行时使用一般任务点：进入触发区弹出开始提示，确认后限时累计完整特技分数；时间结束时判断是否达到过关分数。\n" +
                    "开始弹窗固定显示「特技玩法提示」；DescriptionTranslation 可留 Unknown，或填额外补充说明。",
                    MessageType.Info);
            }

            serializedObject.ApplyModifiedProperties();
        }

        private void DrawLinkedSpotValidationHelpBox()
        {
            MiniGameSpot spot = (MiniGameSpot)target;
            MiniGameSpot linkedSpot = spot.LinkedSpot;
            if (linkedSpot == null)
            {
                EditorGUILayout.HelpBox("未指定目标传送塔时，导出 LinkedSpotId=0，运行时不会显示线缆/传送。", MessageType.Info);
                return;
            }

            if (linkedSpot == spot)
            {
                EditorGUILayout.HelpBox("目标传送塔不能指向自身。", MessageType.Error);
                return;
            }

            if (!MiniGameSpotCableTransferConfigUtility.IsCableTransferTowerType(linkedSpot.MiniGameType))
            {
                EditorGUILayout.HelpBox(
                    $"目标「{linkedSpot.name}」类型为 {linkedSpot.MiniGameType}，必须是线缆传送塔。",
                    MessageType.Error);
                return;
            }

            if (linkedSpot.SpotId <= 0)
            {
                EditorGUILayout.HelpBox(
                    $"目标「{linkedSpot.name}」的 SpotId={linkedSpot.SpotId} 无效，请先分配有效 SpotId。",
                    MessageType.Error);
                return;
            }

            if (linkedSpot.SpotId == spot.SpotId)
            {
                EditorGUILayout.HelpBox(
                    $"目标「{linkedSpot.name}」的 SpotId 与当前点相同（{spot.SpotId}）。",
                    MessageType.Error);
                return;
            }

            EditorGUILayout.HelpBox(
                $"导出时 LinkedSpotId = {linkedSpot.SpotId}（来自「{linkedSpot.name}」）。自动递增 SpotId 后无需再改此引用。",
                MessageType.Info);
        }
    }
}
#endif
