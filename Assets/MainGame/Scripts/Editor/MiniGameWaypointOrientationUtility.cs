#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace MainGame.Editor
{
    /// <summary>
    /// 限时/总计时路径点门自动朝向：+X 为扁门薄轴（通行轴），
    /// 统一朝向「来车方向」（第一道门指向玩法触发点，转弯处取前后切线角平分线）。
    /// </summary>
    public static class MiniGameWaypointOrientationUtility
    {
        private const float MinDirectionSqrMagnitude = 1e-8f;
        private const string YawOnlyPrefsKey = "MainGame.MiniGameWaypointOrientation.YawOnly";

        /// <summary>
        /// 仅绕 Y 轴转向（无俯仰）。为 true 时对齐会把门板世界旋转的 X/Z 归零。
        /// </summary>
        public static bool YawOnly
        {
            get => EditorPrefs.GetBool(YawOnlyPrefsKey, true);
            set => EditorPrefs.SetBool(YawOnlyPrefsKey, value);
        }

        public static int AlignWaypointGates(MiniGameSpot spot)
        {
            return AlignWaypointGates(spot, YawOnly);
        }

        public static int AlignWaypointGates(MiniGameSpot spot, bool yawOnly)
        {
            if (spot == null)
            {
                Debug.LogWarning("[路径点朝向] Spot 为空。");
                return 0;
            }

            if (!MiniGameSpotWaypointConfigUtility.IsWaypointChallengeType(spot.MiniGameType))
            {
                Debug.LogWarning(
                    $"[路径点朝向] '{spot.name}' 不是限时/总计时玩法（当前：{spot.MiniGameType}）。");
                return 0;
            }

            Transform waypointsParent = spot.WaypointsParent;
            if (waypointsParent == null)
            {
                Debug.LogWarning($"[路径点朝向] '{spot.name}' 未指定 WaypointsParent。");
                return 0;
            }

            int childCount = waypointsParent.childCount;
            if (childCount == 0)
            {
                Debug.LogWarning($"[路径点朝向] '{spot.name}' 的 WaypointsParent 下没有路径点。");
                return 0;
            }

            Vector3 triggerPosition = spot.transform.position;
            var positions = new Vector3[childCount];
            var transforms = new Transform[childCount];
            for (int i = 0; i < childCount; i++)
            {
                transforms[i] = waypointsParent.GetChild(i);
                positions[i] = transforms[i].position;
            }

            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Align MiniGame Waypoint Gates");

            int alignedCount = 0;
            for (int i = 0; i < childCount; i++)
            {
                if (!TryComputePositiveX(triggerPosition, positions, i, out Vector3 positiveX))
                {
                    Debug.LogWarning(
                        $"[路径点朝向] 路径点 '{transforms[i].name}'（索引 {i}）与相邻点过近，已跳过。");
                    continue;
                }

                if (yawOnly)
                {
                    positiveX = FlattenHorizontal(positiveX);
                    if (positiveX.sqrMagnitude < MinDirectionSqrMagnitude)
                    {
                        Debug.LogWarning(
                            $"[路径点朝向] 路径点 '{transforms[i].name}'（索引 {i}）水平切线过短，已跳过。");
                        continue;
                    }
                }

                Quaternion rotation = RotationFromPositiveX(positiveX, yawOnly);
                Undo.RecordObject(transforms[i], "Align MiniGame Waypoint Gate");
                transforms[i].rotation = rotation;
                EditorUtility.SetDirty(transforms[i]);
                alignedCount++;
            }

            Undo.CollapseUndoOperations(undoGroup);

            if (spot.gameObject.scene.IsValid())
            {
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(spot.gameObject.scene);
            }

            string modeText = yawOnly ? "仅 Y 轴（XZ 已归零）" : "允许俯仰";
            Debug.Log(
                $"[路径点朝向] '{spot.name}' 已对齐 {alignedCount}/{childCount} 个路径点门（{modeText}，+X 朝向来车方向，可再手动微调）。");
            return alignedCount;
        }

        /// <summary>
        /// 计算门的 +X：沿赛道切线的反方向（朝向来车 / 上一节点）。
        /// 非端点取单位入切与单位出切的角平分线，转弯时自动取前后门中间角。
        /// </summary>
        private static bool TryComputePositiveX(
            Vector3 triggerPosition,
            Vector3[] positions,
            int index,
            out Vector3 positiveX)
        {
            positiveX = Vector3.zero;
            Vector3 current = positions[index];
            Vector3 previous = index == 0 ? triggerPosition : positions[index - 1];

            Vector3 incoming = current - previous;
            if (incoming.sqrMagnitude < MinDirectionSqrMagnitude)
            {
                if (index + 1 >= positions.Length)
                {
                    return false;
                }

                incoming = positions[index + 1] - current;
                if (incoming.sqrMagnitude < MinDirectionSqrMagnitude)
                {
                    return false;
                }
            }

            Vector3 incomingDir = incoming.normalized;
            Vector3 travelDir = incomingDir;

            if (index + 1 < positions.Length)
            {
                Vector3 outgoing = positions[index + 1] - current;
                if (outgoing.sqrMagnitude >= MinDirectionSqrMagnitude)
                {
                    Vector3 outgoingDir = outgoing.normalized;
                    Vector3 bisector = incomingDir + outgoingDir;
                    if (bisector.sqrMagnitude >= MinDirectionSqrMagnitude)
                    {
                        travelDir = bisector.normalized;
                    }
                    else
                    {
                        // 折返接近 180° 时角平分线退化，沿用入切
                        travelDir = incomingDir;
                    }
                }
            }

            positiveX = -travelDir;
            return true;
        }

        private static Vector3 FlattenHorizontal(Vector3 direction)
        {
            return new Vector3(direction.x, 0f, direction.z);
        }

        /// <summary>
        /// 构造使 transform.right（+X）对齐 <paramref name="positiveX"/> 的旋转。
        /// <paramref name="yawOnly"/> 为 true 时强制世界欧拉 X/Z 为 0，仅保留 Y。
        /// </summary>
        private static Quaternion RotationFromPositiveX(Vector3 positiveX, bool yawOnly)
        {
            Vector3 xAxis = positiveX.normalized;
            Vector3 upHint = Vector3.up;
            if (Mathf.Abs(Vector3.Dot(xAxis, upHint)) > 0.99f)
            {
                upHint = Vector3.forward;
            }

            Vector3 zAxis = Vector3.Cross(xAxis, upHint).normalized;
            Vector3 yAxis = Vector3.Cross(zAxis, xAxis).normalized;
            Quaternion rotation = Quaternion.LookRotation(zAxis, yAxis);

            if (yawOnly)
            {
                rotation = Quaternion.Euler(0f, rotation.eulerAngles.y, 0f);
            }

            return rotation;
        }
    }
}
#endif
