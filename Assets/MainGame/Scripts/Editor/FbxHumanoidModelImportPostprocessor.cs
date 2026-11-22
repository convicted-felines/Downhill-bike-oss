#if UNITY_EDITOR
using System;
using UnityEditor;

namespace MainGame.Editor
{
    /// <summary>
    /// 为角色/动画目录下的 FBX 在导入时自动设置 Humanoid Rig，并从此模型创建 Avatar。
    /// Animation/FBX文件 目录混合存放人形与自行车等非人形资源，不在此自动处理。
    /// </summary>
    public sealed class FbxHumanoidModelImportPostprocessor : AssetPostprocessor
    {
        static readonly string[] TargetPathPrefixes =
        {
            "Assets/MainGame/Animation/",
            "Assets/MainGame/Model/角色模型/",
        };

        static readonly string[] ExcludedPathPrefixes =
        {
            "Assets/MainGame/Animation/FBX文件/",
        };

        void OnPreprocessModel()
        {
            if (!IsTargetFbx(assetPath))
                return;

            var importer = (ModelImporter)assetImporter;
            if (importer.animationType == ModelImporterAnimationType.Human)
                return;

            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.autoGenerateAvatarMappingIfUnspecified = true;
        }

        static bool IsTargetFbx(string path)
        {
            if (!path.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase))
                return false;

            foreach (var prefix in ExcludedPathPrefixes)
            {
                if (path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    return false;
            }

            foreach (var prefix in TargetPathPrefixes)
            {
                if (path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            return false;
        }
    }
}
#endif
