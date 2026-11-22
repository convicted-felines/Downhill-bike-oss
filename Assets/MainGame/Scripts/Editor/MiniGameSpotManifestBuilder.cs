#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace MainGame.Editor
{
    public static class MiniGameSpotManifestBuilder
    {
        private const string DefaultManifestPath = "Assets/MainGame/DataTables/AssetConfig/MiniGameSpotManifest.asset";
        private const string SpotIdPropertyName = "m_SpotId";
        private const string MiniGameTypePropertyName = "m_MiniGameType";
        private const string DescriptionTranslationPropertyName = "m_DescriptionTranslation";
        private const string LinkedSpotIdPropertyName = "m_LinkedSpotId";
        private const string CableTransferDurationPropertyName = "m_CableTransferDuration";
        private const string HasShowcaseCameraPointPropertyName = "m_HasShowcaseCameraPoint";
        private const string ShowcaseCameraPositionPropertyName = "m_ShowcaseCameraPosition";
        private const string ShowcaseCameraRotationPropertyName = "m_ShowcaseCameraRotation";
        private const string CableRevealDurationPropertyName = "m_CableRevealDuration";
        private const string ShowcaseCameraMoveDurationPropertyName = "m_ShowcaseCameraMoveDuration";
        private const string LoadDistancePropertyName = "m_LoadDistance";
        private const string RewardPropertyName = "m_Reward";
        private const string StaminaCostPropertyName = "m_StaminaCost";
        private const string RefreshTimePropertyName = "m_RefreshTime";
        private const string TimeLimitSecondsPropertyName = "m_TimeLimitSeconds";
        private const string RequiredScorePropertyName = "m_RequiredScore";
        private const string WaypointsPropertyName = "m_Waypoints";
        private const string RollingStoneSpawnCooldownSecondsPropertyName = "m_RollingStoneSpawnCooldownSeconds";
        private const string RollingStoneSpawnsPropertyName = "m_RollingStoneSpawns";
        private const string RollingStoneTriggerPropertyName = "m_RollingStoneTrigger";
        private const string KickBallBallsPropertyName = "m_KickBallBalls";
        private const string KickBallGoalPropertyName = "m_KickBallGoal";
        private const string ChallengeSessionSpotsPropertyName = "m_ChallengeSessionSpots";

        [MenuItem("Tools/局内小游戏/从当前场景导出 Spot Manifest", priority = 143)]
        public static void ExportSelectedOrDefaultManifest()
        {
            MiniGameSpotManifest manifest = Selection.activeObject as MiniGameSpotManifest;
            if (manifest == null)
            {
                manifest = AssetDatabase.LoadAssetAtPath<MiniGameSpotManifest>(DefaultManifestPath);
            }

            if (manifest == null)
            {
                manifest = ScriptableObject.CreateInstance<MiniGameSpotManifest>();
                AssetDatabase.CreateAsset(manifest, DefaultManifestPath);
            }

            ExportManifest(manifest);
        }

        public static void ExportManifest(MiniGameSpotManifest manifest)
        {
            if (manifest == null)
            {
                Debug.LogError("MiniGameSpotManifestBuilder: manifest is null.");
                return;
            }

            List<MiniGameSpot> spots = MiniGameSpotEditorTool.CollectSpotsInLoadedScenes();
            if (spots.Count == 0)
            {
                Debug.LogWarning("[MiniGameSpot] 当前已加载场景中未找到 MiniGameSpot，Manifest 已清空。");
            }

            spots = spots
                .Where(spot => spot != null
                    && spot.SpotId > 0
                    && spot.MiniGameType != MiniGameEnum.Unknown
                    && !MiniGameSpotChallengeSessionUtility.IsEmbeddedChallengeSessionSpot(spot))
                .OrderBy(spot => spot.SpotId)
                .ToList();

            HashSet<int> duplicateSpotIds = new HashSet<int>(
                spots.GroupBy(spot => spot.SpotId)
                    .Where(group => group.Count() > 1)
                    .Select(group => group.Key));

            if (duplicateSpotIds.Count > 0)
            {
                Debug.LogError($"[MiniGameSpot] 导出中止：发现重复 SpotId（{string.Join(", ", duplicateSpotIds)}）。请先运行重复检查并修正。");
                return;
            }

            var linkedSpotIdBySource = new Dictionary<int, int>(spots.Count);
            var linkedSpotErrors = new List<string>();
            for (int i = 0; i < spots.Count; i++)
            {
                MiniGameSpot spot = spots[i];
                if (!TryResolveLinkedSpotId(spot, out int linkedSpotId, out string error))
                {
                    linkedSpotErrors.Add(error);
                    continue;
                }

                linkedSpotIdBySource[spot.SpotId] = linkedSpotId;
            }

            if (linkedSpotErrors.Count > 0)
            {
                Debug.LogError(
                    $"[MiniGameSpot] 导出中止：线缆传送塔 LinkedSpot 配置无效（共 {linkedSpotErrors.Count} 处）：\n- " +
                    string.Join("\n- ", linkedSpotErrors));
                return;
            }

            SerializedObject serializedObject = new SerializedObject(manifest);
            SerializedProperty entriesProperty = serializedObject.FindProperty("m_Entries");
            entriesProperty.ClearArray();

            for (int i = 0; i < spots.Count; i++)
            {
                MiniGameSpot spot = spots[i];
                Transform transform = spot.transform;

                entriesProperty.InsertArrayElementAtIndex(i);
                SerializedProperty element = entriesProperty.GetArrayElementAtIndex(i);
                element.FindPropertyRelative(SpotIdPropertyName).intValue = spot.SpotId;
                // enumValueIndex 是显示序号，非连续枚举须用 intValue 写底层值
                element.FindPropertyRelative(MiniGameTypePropertyName).intValue = (int)spot.MiniGameType;
                element.FindPropertyRelative(DescriptionTranslationPropertyName).intValue =
                    (int)spot.DescriptionTranslation;
                element.FindPropertyRelative(LinkedSpotIdPropertyName).intValue =
                    linkedSpotIdBySource.TryGetValue(spot.SpotId, out int resolvedLinkedSpotId)
                        ? resolvedLinkedSpotId
                        : 0;
                if (MiniGameSpotCableTransferConfigUtility.IsCableTransferTowerType(spot.MiniGameType))
                {
                    element.FindPropertyRelative(CableTransferDurationPropertyName).floatValue = spot.CableTransferDuration;
                    Transform showcaseCameraPoint = spot.ShowcaseCameraPoint;
                    bool hasShowcaseCameraPoint = showcaseCameraPoint != null;
                    element.FindPropertyRelative(HasShowcaseCameraPointPropertyName).boolValue = hasShowcaseCameraPoint;
                    element.FindPropertyRelative(ShowcaseCameraPositionPropertyName).vector3Value =
                        hasShowcaseCameraPoint ? showcaseCameraPoint.position : Vector3.zero;
                    element.FindPropertyRelative(ShowcaseCameraRotationPropertyName).quaternionValue =
                        hasShowcaseCameraPoint ? showcaseCameraPoint.rotation : Quaternion.identity;
                    element.FindPropertyRelative(CableRevealDurationPropertyName).floatValue = spot.CableRevealDuration;
                    element.FindPropertyRelative(ShowcaseCameraMoveDurationPropertyName).floatValue =
                        spot.ShowcaseCameraMoveDuration;
                }
                else
                {
                    element.FindPropertyRelative(CableTransferDurationPropertyName).floatValue = 0f;
                    element.FindPropertyRelative(HasShowcaseCameraPointPropertyName).boolValue = false;
                    element.FindPropertyRelative(ShowcaseCameraPositionPropertyName).vector3Value = Vector3.zero;
                    element.FindPropertyRelative(ShowcaseCameraRotationPropertyName).quaternionValue = Quaternion.identity;
                    element.FindPropertyRelative(CableRevealDurationPropertyName).floatValue = 0f;
                    element.FindPropertyRelative(ShowcaseCameraMoveDurationPropertyName).floatValue = 0f;
                }

                element.FindPropertyRelative(LoadDistancePropertyName).floatValue = spot.LoadDistance;
                element.FindPropertyRelative(RewardPropertyName).intValue = spot.Reward;
                element.FindPropertyRelative(StaminaCostPropertyName).intValue = spot.StaminaCost;
                element.FindPropertyRelative(RefreshTimePropertyName).intValue = spot.RefreshTime;
                element.FindPropertyRelative("m_Position").vector3Value = transform.position;
                element.FindPropertyRelative("m_Rotation").quaternionValue = transform.rotation;
                element.FindPropertyRelative("m_Scale").vector3Value = transform.lossyScale;

                if (MiniGameSpotWaypointConfigUtility.IsWaypointChallengeType(spot.MiniGameType))
                {
                    element.FindPropertyRelative(TimeLimitSecondsPropertyName).floatValue = spot.TimeLimitSeconds;
                    element.FindPropertyRelative(RequiredScorePropertyName).intValue = 0;
                    WriteWaypointData(element.FindPropertyRelative(WaypointsPropertyName), spot.GetWaypointData());
                    WriteChallengeSessionSpotData(
                        element.FindPropertyRelative(ChallengeSessionSpotsPropertyName),
                        spot.GetChallengeSessionSpotData());
                }
                else if (MiniGameSpotKickBallConfigUtility.IsTimedKickBallType(spot.MiniGameType))
                {
                    element.FindPropertyRelative(TimeLimitSecondsPropertyName).floatValue = spot.TimeLimitSeconds;
                    element.FindPropertyRelative(RequiredScorePropertyName).intValue = 0;
                    element.FindPropertyRelative(WaypointsPropertyName).ClearArray();
                    element.FindPropertyRelative(ChallengeSessionSpotsPropertyName).ClearArray();
                }
                else if (MiniGameSpotStuntScoringConfigUtility.IsStuntScoringType(spot.MiniGameType))
                {
                    element.FindPropertyRelative(TimeLimitSecondsPropertyName).floatValue = spot.TimeLimitSeconds;
                    element.FindPropertyRelative(RequiredScorePropertyName).intValue = spot.RequiredScore;
                    element.FindPropertyRelative(WaypointsPropertyName).ClearArray();
                    element.FindPropertyRelative(ChallengeSessionSpotsPropertyName).ClearArray();
                }
                else
                {
                    element.FindPropertyRelative(TimeLimitSecondsPropertyName).floatValue = 0f;
                    element.FindPropertyRelative(RequiredScorePropertyName).intValue = 0;
                    element.FindPropertyRelative(WaypointsPropertyName).ClearArray();
                    element.FindPropertyRelative(ChallengeSessionSpotsPropertyName).ClearArray();
                }

                if (MiniGameSpotRollingStoneConfigUtility.IsRollingStoneTriggerType(spot.MiniGameType))
                {
                    element.FindPropertyRelative(RollingStoneSpawnCooldownSecondsPropertyName).floatValue =
                        spot.RollingStoneSpawnCooldownSeconds;
                    WriteRollingStoneSpawnData(
                        element.FindPropertyRelative(RollingStoneSpawnsPropertyName),
                        spot.GetRollingStoneSpawnData());
                    WriteRollingStoneTriggerData(
                        element.FindPropertyRelative(RollingStoneTriggerPropertyName),
                        spot.GetRollingStoneTriggerData());
                }
                else
                {
                    element.FindPropertyRelative(RollingStoneSpawnCooldownSecondsPropertyName).floatValue = 0f;
                    element.FindPropertyRelative(RollingStoneSpawnsPropertyName).ClearArray();
                    WriteRollingStoneTriggerData(
                        element.FindPropertyRelative(RollingStoneTriggerPropertyName),
                        MiniGameSpotRollingStoneTriggerData.None);
                }

                if (MiniGameSpotKickBallConfigUtility.IsKickBallType(spot.MiniGameType))
                {
                    WriteKickBallBallData(
                        element.FindPropertyRelative(KickBallBallsPropertyName),
                        spot.GetKickBallBallData());
                    WriteKickBallGoalData(
                        element.FindPropertyRelative(KickBallGoalPropertyName),
                        spot.GetKickBallGoalData());
                }
                else
                {
                    element.FindPropertyRelative(KickBallBallsPropertyName).ClearArray();
                    WriteKickBallGoalData(
                        element.FindPropertyRelative(KickBallGoalPropertyName),
                        MiniGameSpotKickBallGoalData.None);
                }
            }

            serializedObject.ApplyModifiedPropertiesWithoutUndo();
            manifest.RebuildLookup();
            EditorUtility.SetDirty(manifest);
            AssetDatabase.SaveAssets();
            Debug.Log($"[MiniGameSpot] 已导出 {spots.Count} 个放置点到 {AssetDatabase.GetAssetPath(manifest)}。");
        }

        /// <summary>
        /// 从场景引用解析 LinkedSpotId；非传送塔一律写 0。配置非法时返回 false 并给出错误信息。
        /// </summary>
        private static bool TryResolveLinkedSpotId(MiniGameSpot spot, out int linkedSpotId, out string error)
        {
            linkedSpotId = 0;
            error = null;

            if (spot == null)
            {
                error = "放置点为空。";
                return false;
            }

            if (!MiniGameSpotCableTransferConfigUtility.IsCableTransferTowerType(spot.MiniGameType))
            {
                return true;
            }

            MiniGameSpot linkedSpot = spot.LinkedSpot;
            if (linkedSpot == null)
            {
                return true;
            }

            string sourceName = GetSpotDisplayName(spot);
            if (linkedSpot == spot)
            {
                error = $"{sourceName}：目标传送塔不能指向自身。";
                return false;
            }

            if (!MiniGameSpotCableTransferConfigUtility.IsCableTransferTowerType(linkedSpot.MiniGameType))
            {
                error =
                    $"{sourceName}：目标「{GetSpotDisplayName(linkedSpot)}」类型为 {linkedSpot.MiniGameType}，必须是线缆传送塔。";
                return false;
            }

            if (linkedSpot.SpotId <= 0)
            {
                error =
                    $"{sourceName}：目标「{GetSpotDisplayName(linkedSpot)}」的 SpotId={linkedSpot.SpotId} 无效。";
                return false;
            }

            if (linkedSpot.SpotId == spot.SpotId)
            {
                error =
                    $"{sourceName}：目标「{GetSpotDisplayName(linkedSpot)}」的 SpotId 与当前点相同（{spot.SpotId}）。";
                return false;
            }

            linkedSpotId = linkedSpot.SpotId;
            return true;
        }

        private static string GetSpotDisplayName(MiniGameSpot spot)
        {
            if (spot == null)
            {
                return "<null>";
            }

            return $"{spot.name} (SpotId={spot.SpotId})";
        }

        private static void WriteWaypointData(SerializedProperty waypointsProperty, MiniGameSpotWaypointData[] waypoints)
        {
            waypointsProperty.ClearArray();
            if (waypoints == null)
            {
                return;
            }

            for (int i = 0; i < waypoints.Length; i++)
            {
                waypointsProperty.InsertArrayElementAtIndex(i);
                SerializedProperty element = waypointsProperty.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("m_Position").vector3Value = waypoints[i].Position;
                element.FindPropertyRelative("m_Rotation").quaternionValue = waypoints[i].Rotation;
                element.FindPropertyRelative("m_Scale").vector3Value = waypoints[i].Scale;
            }
        }

        private static void WriteChallengeSessionSpotData(
            SerializedProperty sessionSpotsProperty,
            MiniGameSpotChallengeSessionEntry[] sessionSpots)
        {
            sessionSpotsProperty.ClearArray();
            if (sessionSpots == null)
            {
                return;
            }

            for (int i = 0; i < sessionSpots.Length; i++)
            {
                MiniGameSpotChallengeSessionEntry sessionSpot = sessionSpots[i];
                if (sessionSpot == null)
                {
                    continue;
                }

                sessionSpotsProperty.InsertArrayElementAtIndex(i);
                SerializedProperty element = sessionSpotsProperty.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("m_MiniGameType").intValue = (int)sessionSpot.MiniGameType;
                element.FindPropertyRelative("m_Position").vector3Value = sessionSpot.Position;
                element.FindPropertyRelative("m_Rotation").quaternionValue = sessionSpot.Rotation;
                element.FindPropertyRelative("m_Scale").vector3Value = sessionSpot.Scale;
                element.FindPropertyRelative("m_Reward").intValue = sessionSpot.Reward;
                element.FindPropertyRelative("m_CableTransferDuration").floatValue = sessionSpot.CableTransferDuration;
                element.FindPropertyRelative("m_RollingStoneSpawnCooldownSeconds").floatValue =
                    sessionSpot.RollingStoneSpawnCooldownSeconds;
                WriteRollingStoneSpawnData(
                    element.FindPropertyRelative("m_RollingStoneSpawns"),
                    sessionSpot.RollingStoneSpawns);
                WriteRollingStoneTriggerData(
                    element.FindPropertyRelative("m_RollingStoneTrigger"),
                    sessionSpot.RollingStoneTrigger);
                WriteKickBallBallData(
                    element.FindPropertyRelative("m_KickBallBalls"),
                    sessionSpot.KickBallBalls);
                WriteKickBallGoalData(
                    element.FindPropertyRelative("m_KickBallGoal"),
                    sessionSpot.KickBallGoal);
            }
        }

        private static void WriteRollingStoneTriggerData(
            SerializedProperty triggerProperty,
            MiniGameSpotRollingStoneTriggerData triggerData)
        {
            if (triggerProperty == null)
            {
                return;
            }

            triggerProperty.FindPropertyRelative("m_HasValue").boolValue = triggerData.HasValue;
            triggerProperty.FindPropertyRelative("m_LocalPosition").vector3Value = triggerData.LocalPosition;
            triggerProperty.FindPropertyRelative("m_LocalRotation").quaternionValue = triggerData.LocalRotation;
            triggerProperty.FindPropertyRelative("m_Size").vector3Value = triggerData.Size;
            triggerProperty.FindPropertyRelative("m_Center").vector3Value = triggerData.Center;
        }

        private static void WriteRollingStoneSpawnData(
            SerializedProperty spawnPointsProperty,
            MiniGameSpotRollingStoneSpawnData[] spawnPoints)
        {
            spawnPointsProperty.ClearArray();
            if (spawnPoints == null)
            {
                return;
            }

            for (int i = 0; i < spawnPoints.Length; i++)
            {
                spawnPointsProperty.InsertArrayElementAtIndex(i);
                SerializedProperty element = spawnPointsProperty.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("m_Position").vector3Value = spawnPoints[i].Position;
                element.FindPropertyRelative("m_Rotation").quaternionValue = spawnPoints[i].Rotation;
                element.FindPropertyRelative("m_Scale").vector3Value = spawnPoints[i].Scale;
                element.FindPropertyRelative("m_RockType").intValue = (int)spawnPoints[i].RockType;
                element.FindPropertyRelative("m_InitialSpeed").floatValue = spawnPoints[i].InitialSpeed;
                element.FindPropertyRelative("m_VelocityDirection").vector3Value = spawnPoints[i].VelocityDirection;
            }
        }

        private static void WriteKickBallGoalData(
            SerializedProperty goalProperty,
            MiniGameSpotKickBallGoalData goalData)
        {
            if (goalProperty == null)
            {
                return;
            }

            goalProperty.FindPropertyRelative("m_HasValue").boolValue = goalData.HasValue;
            goalProperty.FindPropertyRelative("m_LocalPosition").vector3Value = goalData.LocalPosition;
            goalProperty.FindPropertyRelative("m_LocalRotation").quaternionValue = goalData.LocalRotation;
            goalProperty.FindPropertyRelative("m_Size").vector3Value = goalData.Size;
            goalProperty.FindPropertyRelative("m_Center").vector3Value = goalData.Center;
        }

        private static void WriteKickBallBallData(
            SerializedProperty ballsProperty,
            MiniGameSpotKickBallBallData[] balls)
        {
            ballsProperty.ClearArray();
            if (balls == null)
            {
                return;
            }

            for (int i = 0; i < balls.Length; i++)
            {
                ballsProperty.InsertArrayElementAtIndex(i);
                SerializedProperty element = ballsProperty.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("m_Position").vector3Value = balls[i].Position;
                element.FindPropertyRelative("m_Rotation").quaternionValue = balls[i].Rotation;
                element.FindPropertyRelative("m_Scale").vector3Value = balls[i].Scale;
            }
        }
    }
}
#endif
