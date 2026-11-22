using System.Collections.Generic;
using System.IO;
using System.Linq;
using MainGame;
using UnityEditor;
using UnityEngine;



[CustomEditor(typeof(StuntDatabase))]
public class StuntDatabaseEditor : Editor
{
    private SerializedProperty stuntActions;

    private void OnEnable()
    {
        stuntActions = serializedObject.FindProperty("stuntActions");
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        EditorGUILayout.LabelField("特技动作数据库", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("在此集中管理所有特技与基础动作。特技为多步组合触发；基础动作为单步即时反馈（如单键 A、摇杆+键）。每个动作都包含 IK 权重配置。", MessageType.Info);

        // 显示列表
        for (int i = 0; i < stuntActions.arraySize; i++)
        {
            var actionProp = stuntActions.GetArrayElementAtIndex(i);

            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.PropertyField(actionProp, GUIContent.none);

            var obj = actionProp.objectReferenceValue as StuntActionData;
            if (obj != null)
            {
                string label = obj.stuntDisplayName;
                if (obj.isBasicAction)
                    label = $"[基础] {label}";
                EditorGUILayout.LabelField(label, GUILayout.MinWidth(150));
                
                // 检测重名
                bool hasDuplicateName = CheckDuplicateName(obj, i);
                // 检测键种类顺序完全相同（基础动作与特技分别检查）
                bool hasDuplicateKeySequence = CheckDuplicateKeySequence(obj, i);
                // 基础动作多步骤警告
                bool basicActionMultiStep = obj.isBasicAction && obj.stuntSteps != null && obj.stuntSteps.Count > 1;
                
                // 显示警告图标
                if (hasDuplicateName)
                {
                    var warningContent = new GUIContent("⚠", "存在重名特技");
                    EditorGUILayout.LabelField(warningContent, GUILayout.Width(20));
                }
                else if (hasDuplicateKeySequence)
                {
                    var warningContent = new GUIContent("⚠", "存在键种类顺序完全相同的特技/基础动作");
                    EditorGUILayout.LabelField(warningContent, GUILayout.Width(20));
                }
                else if (basicActionMultiStep)
                {
                    var warningContent = new GUIContent("⚠", "基础动作应仅配置 1 个步骤");
                    EditorGUILayout.LabelField(warningContent, GUILayout.Width(20));
                }
            }

            if (GUILayout.Button("X", GUILayout.Width(24)))
            {
                stuntActions.DeleteArrayElementAtIndex(i);
                serializedObject.ApplyModifiedProperties();
                return;
            }
            EditorGUILayout.EndHorizontal();
        }

        EditorGUILayout.Space(10);

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("添加新特技动作"))
        {
            CreateNewStuntAction(false);
        }
        if (GUILayout.Button("添加新基础动作"))
        {
            CreateNewStuntAction(true);
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space(15);
        if (GUILayout.Button("导出为 JSON"))
        {
            ExportToJson();
        }

        if (GUILayout.Button("从 JSON 导入"))
        {
            ImportFromJson();
        }

        serializedObject.ApplyModifiedProperties();
    }

    private void CreateNewStuntAction(bool isBasicAction)
    {
        string databasePath = AssetDatabase.GetAssetPath(target);
        string folderPath = Path.GetDirectoryName(databasePath);

        string defaultName = isBasicAction ? "NewBasicAction" : "NewStunt";
        string title = isBasicAction ? "创建新基础动作" : "创建新特技动作";

        string fullPath = EditorUtility.SaveFilePanelInProject(
            title,
            defaultName,
            "asset",
            "请选择保存位置（建议与数据库同目录）",
            folderPath
        );

        if (string.IsNullOrEmpty(fullPath))
            return; // 用户取消

        // 确保扩展名是 .asset
        if (!fullPath.EndsWith(".asset"))
        {
            fullPath += ".asset";
        }

        // 创建 ScriptableObject 实例
        StuntActionData newAction = ScriptableObject.CreateInstance<StuntActionData>();
        newAction.stuntDisplayName = Path.GetFileNameWithoutExtension(fullPath);
        newAction.isBasicAction = isBasicAction;
        if (isBasicAction)
        {
            newAction.stuntDuration = 0.3f; // 基础动作默认较短
            newAction.triggerWindow = 0.3f;
            newAction.keyTimeWindow = 0.3f;
        }

        // 创建资产文件
        AssetDatabase.CreateAsset(newAction, fullPath);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        // 添加到数据库列表
        int newIndex = stuntActions.arraySize;
        stuntActions.InsertArrayElementAtIndex(newIndex);
        stuntActions.GetArrayElementAtIndex(newIndex).objectReferenceValue = newAction;

        // 应用修改
        serializedObject.ApplyModifiedProperties();

        // 可选：自动选中新创建的资产（方便立即编辑）
        EditorGUIUtility.PingObject(newAction);


    }


    private void ExportToJson()
    {
        var database = target as StuntDatabase;
        if (database == null || database.stuntActions == null || database.stuntActions.Count == 0)
        {
            EditorUtility.DisplayDialog("导出失败", "数据库为空，无法导出。", "确定");
            return;
        }

        string defaultName = "BikeStunts";
        string databasePath = AssetDatabase.GetAssetPath(target);
        string folderPath = System.IO.Path.GetDirectoryName(databasePath);

        string fullPath = EditorUtility.SaveFilePanel(
            "导出特技动作为 JSON",
            folderPath,
            defaultName,
            "json"
        );

        if (string.IsNullOrEmpty(fullPath))
            return; // 用户取消

        if (!fullPath.EndsWith(".json"))
            fullPath += ".json";

        string json = database.ToJson();

        try
        {
            System.IO.File.WriteAllText(fullPath, json);
            EditorUtility.RevealInFinder(fullPath); // 自动打开文件所在位置
            Debug.Log($"✅ 特技动作已导出到: {fullPath}");
        }
        catch (System.Exception e)
        {
            Debug.LogError($"❌ 导出失败: {e.Message}");
            EditorUtility.DisplayDialog("错误", "导出失败：" + e.Message, "确定");
        }
    }

    private void ImportFromJson()
    {
        string databasePath = AssetDatabase.GetAssetPath(target);
        string folderPath = System.IO.Path.GetDirectoryName(databasePath);

        string fullPath = EditorUtility.OpenFilePanel(
            "选择特技动作 JSON 文件",
            folderPath,
            "json"
        );

        if (string.IsNullOrEmpty(fullPath))
            return; // 用户取消

        try
        {
            string json = System.IO.File.ReadAllText(fullPath);
            var database = target as StuntDatabase;
            database.ImportFromJson(json, folderPath);

            // 刷新 Inspector
            serializedObject.Update();
            Repaint();

            EditorUtility.DisplayDialog("成功", "特技动作已成功导入！", "确定");
            Debug.Log($"✅ 已从 {fullPath} 导入特技动作");
        }
        catch (System.Exception e)
        {
            Debug.LogError($"❌ 导入失败: {e.Message}\n{e.StackTrace}");
            EditorUtility.DisplayDialog("错误", "导入失败：" + e.Message, "确定");
        }
    }

    /// <summary>
    /// 检查是否存在重名特技
    /// </summary>
    private bool CheckDuplicateName(StuntActionData currentStunt, int currentIndex)
    {
        var database = target as StuntDatabase;
        if (database == null || database.stuntActions == null)
            return false;

        for (int i = 0; i < database.stuntActions.Count; i++)
        {
            if (i == currentIndex)
                continue;

            var otherStunt = database.stuntActions[i];
            if (otherStunt != null && 
                !string.IsNullOrEmpty(currentStunt.stuntDisplayName) &&
                !string.IsNullOrEmpty(otherStunt.stuntDisplayName) &&
                currentStunt.stuntDisplayName == otherStunt.stuntDisplayName)
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// 检查是否存在键种类顺序完全相同的特技
    /// </summary>
    private bool CheckDuplicateKeySequence(StuntActionData currentStunt, int currentIndex)
    {
        var database = target as StuntDatabase;
        if (database == null || database.stuntActions == null)
            return false;

        // 获取当前特技的键种类序列
        var currentSequence = GetKeySequence(currentStunt);

        for (int i = 0; i < database.stuntActions.Count; i++)
        {
            if (i == currentIndex)
                continue;

            var otherStunt = database.stuntActions[i];
            // 基础动作与特技分开检查，同类型才比较键序列
            if (otherStunt != null && currentStunt.isBasicAction == otherStunt.isBasicAction)
            {
                var otherSequence = GetKeySequence(otherStunt);
                if (AreSequencesEqual(currentSequence, otherSequence))
                {
                    return true;
                }
            }
        }
        return false;
    }

    /// <summary>
    /// 获取特技的键种类序列（每步：仅按键、仅摇杆、或摇杆+按键）
    /// </summary>
    private List<string> GetKeySequence(StuntActionData stunt)
    {
        var sequence = new List<string>();
        if (stunt.stuntSteps == null) return sequence;

        foreach (var step in stunt.stuntSteps)
        {
            bool hasKey = step.requiredKey != KeyCode.None;
            bool hasAxis = step.requiredInput.inputDirection != StuntJoystickDirection.None;
            if (hasKey && hasAxis)
                sequence.Add("Key:" + step.requiredKey + "+Dir:" + step.requiredInput.inputDirection);
            else if (hasKey)
                sequence.Add("Key:" + step.requiredKey.ToString());
            else if (hasAxis)
                sequence.Add("Dir:" + step.requiredInput.inputDirection);
        }
        return sequence;
    }

    /// <summary>
    /// 比较两个键序列是否完全相同（每步一个输入，顺序相同）
    /// </summary>
    private bool AreSequencesEqual(List<string> seq1, List<string> seq2)
    {
        if (seq1.Count != seq2.Count)
            return false;

        for (int i = 0; i < seq1.Count; i++)
        {
            if (seq1[i] != seq2[i])
                return false;
        }

        return true;
    }

}

