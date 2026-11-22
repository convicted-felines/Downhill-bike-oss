using MainGame;
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(StuntActionData))]
public class StuntActionDataEditor : Editor
{
    private static readonly KeyCode[] StuntKeys = { KeyCode.A, KeyCode.B, KeyCode.X, KeyCode.Y };
    private static readonly string[] StuntKeyLabels = { "A", "B", "X", "Y" };

    private SerializedProperty stuntDisplayName;

    private SerializedProperty stuntSteps;

    private SerializedProperty triggerWindow;
    private SerializedProperty keyTimeWindow;
    private SerializedProperty stuntDuration;
    private SerializedProperty animationName;
    private SerializedProperty animationSpeed;
    private SerializedProperty isPhysicalAnimation;
    private SerializedProperty physicalRotationDelta;
    private SerializedProperty stuntSoundId;
    private SerializedProperty sprintChargeReward;
    private SerializedProperty stuntScore;

    private SerializedProperty isBasicAction;

    private bool[] stepFoldouts; // 用于控制每个步骤的折叠状态

    private void OnEnable()
    {
        stuntDisplayName = serializedObject.FindProperty("stuntDisplayName");

        stuntSteps = serializedObject.FindProperty("stuntSteps");

        triggerWindow = serializedObject.FindProperty("triggerWindow");
        keyTimeWindow = serializedObject.FindProperty("keyTimeWindow");
        stuntDuration = serializedObject.FindProperty("stuntDuration");
        animationName = serializedObject.FindProperty("animationName");
        animationSpeed = serializedObject.FindProperty("animationSpeed");
        isPhysicalAnimation = serializedObject.FindProperty("isPhysicalAnimation");
        physicalRotationDelta = serializedObject.FindProperty("physicalRotationDelta");
        stuntSoundId = serializedObject.FindProperty("stuntSoundId");
        sprintChargeReward = serializedObject.FindProperty("sprintChargeReward");
        stuntScore = serializedObject.FindProperty("stuntScore");

        isBasicAction = serializedObject.FindProperty("isBasicAction");

        // 初始化折叠状态数组
        if (stepFoldouts == null || stepFoldouts.Length != stuntSteps.arraySize)
        {
            stepFoldouts = new bool[stuntSteps.arraySize];
            for (int i = 0; i < stepFoldouts.Length; i++)
            {
                stepFoldouts[i] = true; // 默认展开
            }
        }
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        EditorGUILayout.PropertyField(stuntDisplayName);

        EditorGUILayout.Space(10);
        // 基础动作配置
        EditorGUILayout.LabelField("基础动作配置", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("基础动作为单步触发的简单特技，用于空中即时反馈（如单键 A、摇杆上、摇杆上+A）。勾选后仅使用第 1 步作为触发条件。摇杆+按键时在按键按下瞬间检查摇杆值。", MessageType.Info);
        EditorGUI.indentLevel++;
        EditorGUILayout.PropertyField(isBasicAction, new GUIContent("是否为基础动作", "单步触发，用于即时视觉反馈"));
        EditorGUI.indentLevel--;
        EditorGUILayout.Space(5);

        // 触发条件相关UI
        {
            EditorGUILayout.LabelField("触发条件（按步骤顺序）", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("每步可为：仅按键、仅摇杆、或摇杆+按键（摇杆+按键时在按键按下瞬间检查摇杆值）。不能为两个按键或两个摇杆。", MessageType.Info);

            // 确保折叠状态数组大小正确
            if (stepFoldouts == null || stepFoldouts.Length != stuntSteps.arraySize)
            {
                bool[] newFoldouts = new bool[stuntSteps.arraySize];
                for (int i = 0; i < newFoldouts.Length; i++)
                {
                    if (stepFoldouts != null && i < stepFoldouts.Length)
                        newFoldouts[i] = stepFoldouts[i];
                    else
                        newFoldouts[i] = true;
                }
                stepFoldouts = newFoldouts;
            }

            // 步骤列表
            for (int stepIndex = 0; stepIndex < stuntSteps.arraySize; stepIndex++)
            {
                var stepProp = stuntSteps.GetArrayElementAtIndex(stepIndex);
                var requiredKeyProp = stepProp.FindPropertyRelative("requiredKey");
                var requiredInputProp = stepProp.FindPropertyRelative("requiredInput");

                EditorGUILayout.Space(5);
                
                stepFoldouts[stepIndex] = EditorGUILayout.Foldout(stepFoldouts[stepIndex], 
                    $"步骤 {stepIndex + 1}", true);

                if (stepFoldouts[stepIndex])
                {
                    EditorGUI.indentLevel++;

                    var keyCode = (KeyCode)requiredKeyProp.intValue;
                    bool useKey = keyCode != KeyCode.None;
                    var inputDirectionProp = requiredInputProp.FindPropertyRelative("inputDirection");
                    var dirEnum = (StuntJoystickDirection)inputDirectionProp.intValue;
                    bool useAxis = dirEnum != StuntJoystickDirection.None;

                    EditorGUILayout.BeginHorizontal();
                    bool newUseKey = EditorGUILayout.Toggle("使用按键", useKey);
                    bool newUseAxis = EditorGUILayout.Toggle("使用摇杆", useAxis);
                    EditorGUILayout.EndHorizontal();

                    if (!newUseKey && !newUseAxis)
                        EditorGUILayout.HelpBox("至少需勾选按键或摇杆其一。", MessageType.Warning);

                    if (newUseKey != useKey)
                    {
                        if (newUseKey)
                            requiredKeyProp.intValue = (int)KeyCode.A;
                        else
                            requiredKeyProp.intValue = (int)KeyCode.None;
                    }
                    if (newUseAxis != useAxis)
                    {
                        if (newUseAxis && dirEnum == StuntJoystickDirection.None)
                            inputDirectionProp.intValue = (int)StuntJoystickDirection.上;
                        else if (!newUseAxis)
                            inputDirectionProp.intValue = (int)StuntJoystickDirection.None;
                    }

                    if (newUseKey)
                    {
                        int idx = System.Array.IndexOf(StuntKeys, keyCode);
                        if (idx < 0) idx = 0; // 非 A/B/X/Y 时默认 A
                        idx = EditorGUILayout.Popup(new GUIContent("按键", "A/B/X/Y 四选一"), idx, StuntKeyLabels);
                        requiredKeyProp.intValue = (int)StuntKeys[idx];
                    }
                    if (newUseAxis)
                    {
                        inputDirectionProp.intValue = (int)(StuntJoystickDirection)EditorGUILayout.EnumPopup(
                            new GUIContent("摇杆方向", "格斗游戏风格八方向"),
                            (StuntJoystickDirection)inputDirectionProp.intValue);
                    }

                    EditorGUILayout.Space(5);
                    EditorGUILayout.BeginHorizontal();
                    if (GUILayout.Button("删除此步骤", GUILayout.Width(100)))
                    {
                        stuntSteps.DeleteArrayElementAtIndex(stepIndex);
                        // 更新折叠状态数组
                        bool[] newFoldouts = new bool[stuntSteps.arraySize];
                        for (int j = 0; j < newFoldouts.Length; j++)
                        {
                            if (j < stepIndex)
                                newFoldouts[j] = stepFoldouts[j];
                            else if (j >= stepIndex && j + 1 < stepFoldouts.Length)
                                newFoldouts[j] = stepFoldouts[j + 1];
                            else
                                newFoldouts[j] = true;
                        }
                        stepFoldouts = newFoldouts;
                        break;
                    }
                    EditorGUILayout.EndHorizontal();

                    EditorGUI.indentLevel--;
                }
            }

            EditorGUILayout.Space(10);
            if (GUILayout.Button("添加新步骤"))
            {
                stuntSteps.InsertArrayElementAtIndex(stuntSteps.arraySize);
                // 扩展折叠状态数组
                bool[] newFoldouts = new bool[stuntSteps.arraySize];
                for (int i = 0; i < newFoldouts.Length; i++)
                {
                    if (i < stepFoldouts.Length)
                        newFoldouts[i] = stepFoldouts[i];
                    else
                        newFoldouts[i] = true;
                }
                stepFoldouts = newFoldouts;
            }
        }

        // 基础动作仅允许 1 步
        if (isBasicAction.boolValue && stuntSteps.arraySize > 1)
        {
            EditorGUILayout.HelpBox("基础动作应仅配置 1 个步骤，多余步骤将被忽略。", MessageType.Warning);
        }

        EditorGUILayout.Space(15);
        EditorGUILayout.LabelField("时间与动画", EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(triggerWindow);
        EditorGUILayout.PropertyField(keyTimeWindow);
        EditorGUILayout.PropertyField(stuntDuration);
        EditorGUILayout.PropertyField(animationName);
        EditorGUILayout.PropertyField(animationSpeed);
        EditorGUILayout.PropertyField(isPhysicalAnimation, new GUIContent("是否物理动画", "勾选后自行车对实体根刚体做 DOTween 旋转，不走 Legacy 车身动画；角色仍使用 animationName。未勾选且无同名 Legacy 片段时，仅播放角色动画。"));
        if (isPhysicalAnimation.boolValue)
        {
            EditorGUI.indentLevel++;
            EditorGUILayout.PropertyField(physicalRotationDelta, new GUIContent("物理旋转增量", "特技时长内对世界坐标轴施加的欧拉角增量（度）。例如 180° 转身：(0, 180, 0)。"));
            EditorGUILayout.HelpBox(
                "物理动画直接旋转最上层物理根节点；Legacy 车身动画作用于内部子物体，二者互不干扰。特技结束、触地或摔落时仍会播放车身 idle 片段以复位子物体姿态。",
                MessageType.Info);
            EditorGUI.indentLevel--;
        }
        EditorGUILayout.PropertyField(stuntSoundId, new GUIContent("特技音效 ID", "对应 Sound 表中的音效 ID，小于 1000 时不播放"));

        EditorGUILayout.Space(15);
        EditorGUILayout.LabelField("奖励与分数", EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(sprintChargeReward, new GUIContent("冲刺蓄力值奖励", "特技完整执行结束后为自行车增加的冲刺蓄力；触地/摔落中断不发放"));
        EditorGUILayout.PropertyField(stuntScore, new GUIContent("特技分数", "供特技释放关卡等分数计算使用"));

        serializedObject.ApplyModifiedProperties();
    }

}