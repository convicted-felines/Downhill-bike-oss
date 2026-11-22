using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace MainGame
{


    [CreateAssetMenu(menuName = "Bike/Stunt Database")]
    public class StuntDatabase : ScriptableObject
    {
        [Tooltip("所有特技动作的列表")]
        public List<StuntActionData> stuntActions = new List<StuntActionData>();

        public StuntActionData GetStuntAction(string displayName)
        {
            foreach (var action in stuntActions)
            {
                if (action.stuntDisplayName == displayName)
                    return action;
            }
            return null;
        }



#if UNITY_EDITOR
        public string ToJson()
        {
            var dto = new StuntDatabaseDTO();
            foreach (var action in stuntActions)
            {
                if (action != null)
                    dto.stuntActions.Add(action.ToDTO());
            }
            return JsonUtility.ToJson(dto, true); // true = 格式化缩进
        }
#endif

#if UNITY_EDITOR
        public void ImportFromJson(string jsonContent, string saveFolderPath)
        {
            if (string.IsNullOrWhiteSpace(jsonContent))
                return;

            StuntDatabaseDTO dto = JsonUtility.FromJson<StuntDatabaseDTO>(jsonContent);
            if (dto?.stuntActions == null)
            {
                Debug.LogError("JSON 格式无效或缺少 stuntActions 字段");
                return;
            }

            foreach (var actionDto in dto.stuntActions)
            {
                if (actionDto == null) continue;

                // 创建新的 StuntActionData 资产
                StuntActionData newAction = StuntActionData.FromDTO(actionDto);

                // 生成文件名（避免冲突）
                string baseName = string.IsNullOrEmpty(actionDto.displayName) ? "ImportedStunt" : actionDto.displayName;
                string safeName = MakeValidFileName(baseName);
                string assetPath = AssetDatabase.GenerateUniqueAssetPath($"{saveFolderPath}/{safeName}.asset");

                // 创建资产
                AssetDatabase.CreateAsset(newAction, assetPath);
                stuntActions.Add(newAction);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        // 辅助方法：移除非法文件名字符
        private static string MakeValidFileName(string name)
        {
            foreach (char c in System.IO.Path.GetInvalidFileNameChars())
            {
                name = name.Replace(c, '_');
            }
            return name;
        }
#endif
    }
}