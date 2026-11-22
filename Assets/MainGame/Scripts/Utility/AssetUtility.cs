//------------------------------------------------------------
// Game Framework
// Copyright © 2013-2021 Jiang Yin. All rights reserved.
// Homepage: https://gameframework.cn/
// Feedback: mailto:ellan@gameframework.cn
//------------------------------------------------------------

using GameFramework;

namespace MainGame
{
    public static class AssetUtility
    {
        public static string GetConfigAsset(string assetName, bool fromBytes)
        {
            return Utility.Text.Format("Assets/MainGame/DataTables/Text/{0}.{1}", assetName, fromBytes ? "bytes" : "txt");
        }

        public static string GetDataTableAsset(string assetName, bool fromBytes)
        {
            return Utility.Text.Format("Assets/MainGame/DataTables/Text/{0}.{1}", assetName, fromBytes ? "bytes" : "txt");
        }
        public static string GetByteDataTableAsset(string assetName)
        {
            return Utility.Text.Format("Assets/MainGame/DataTables/Bytes/{0}.bytes", assetName);
        }

        public static string GetSkillDataTabelAsset(string assetName, bool fromBytes)
        {
            return Utility.Text.Format("Assets/MainGame/DataTables/Skill/{0}.{1}", assetName, fromBytes ? "bytes" : "txt");
        }
        public static string GetDictionaryAsset(string assetName, bool fromBytes)
        {
            return Utility.Text.Format("Assets/MainGame/Localization/{0}/Dictionaries/{1}.{2}", GameEntry.Localization.Language, assetName, fromBytes ? "bytes" : "xml");
        }

        public static string GetFontAsset(string assetName)
        {
            return Utility.Text.Format("Assets/MainGame/Fonts/{0}", assetName);
        }

        public static string GetSpriteAtlasAsset(string spriteAtlasName)
        {
            return Utility.Text.Format("Assets/MainGame/UI/UISprite/{0}.spriteatlasv2", spriteAtlasName);
        }
        public static string GetSceneAsset(string assetName)
        {
            return Utility.Text.Format("Assets/MainGame/Scenes/{0}.unity", assetName);
        }

        public static string GetMusicAsset(string assetName)
        {
            return Utility.Text.Format("Assets/MainGame/Music/{0}.mp3", assetName);
        }

        public static string GetSoundAsset(string assetName)
        {
            return Utility.Text.Format("Assets/MainGame/Sounds/{0}.wav", assetName);
        }

        public static string GetEntityAsset(string assetName)
        {
            return Utility.Text.Format("Assets/MainGame/Entities/{0}.prefab", assetName);
        }

        public static string GetCharacterAsset(string assetName)
        {
            return Utility.Text.Format("Assets/MainGame/Entities/Character/{0}.prefab", assetName);
        }

        public static string GetRagDoolAsset(string assetName)
        {
            return Utility.Text.Format("Assets/MainGame/Entities/RagDoll/{0}.prefab", assetName);
        }


        public static string GetBicycleAsset(string assetName)
        {
            return Utility.Text.Format("Assets/MainGame/Entities/Bicycle/{0}.prefab", assetName);
        }
        public static string GetCyclistAsset(string assetName)
        {
            return Utility.Text.Format("Assets/MainGame/Entities/Cyclist/{0}.prefab", assetName);
        }
        public static string GetAccessoryAsset(string assetName)
        {
            return Utility.Text.Format("Assets/MainGame/Entities/Accessories/{0}.prefab", assetName);
        }
         /// <summary>
        /// 获取其他不便分类的实体资源
        /// </summary>
        /// <param name="assetName"></param>
        /// <returns></returns>
        public static string GetOtherAsset(string assetName)
        {
            return Utility.Text.Format("Assets/MainGame/Entities/Other/{0}.prefab", assetName);
        }

        public static string GetMiniGameEntityAsset(string assetName)
        {
            return Utility.Text.Format("Assets/MainGame/Entities/MiniGameEntity/{0}.prefab", assetName);
        }

        public static string GetStuntAsset(string assetName)
        {
            return Utility.Text.Format("Assets/MainGame/DataTables/StuntData/{0}.asset", assetName);
        }

        public static string GetCyclingIKConfigAsset(string assetName)
        {
            return Utility.Text.Format("Assets/MainGame/DataTables/AssetConfig/{0}.asset", assetName);
        }

        public static string GetItemAsset(string assetName)
        {
            return Utility.Text.Format("Assets/MainGame/Entities/Item/{0}.prefab", assetName);
        }

        public static string GetEffectAsset(string assetName)
        {
            return Utility.Text.Format("Assets/MainGame/Entities/Effect/{0}.prefab", assetName);
        }

        public static string GetEmptyEntity()
        {
            return "Assets/MainGame/Entities/Other/EmptyEntity.prefab";
        }

        /// <summary>
        /// 关卡实体预制体路径（<paramref name="assetName"/> 为不含扩展名的文件名，位于 Entities/Levels/）。
        /// </summary>
        public static string GetLevelEntityPrefab(string assetName)
        {
            return Utility.Text.Format("Assets/MainGame/Entities/Levels/{0}.prefab", assetName);
        }

        public static string GetTerrainChunkPrefab(string assetName)
        {
            return Utility.Text.Format("Assets/MainGame/Model/Terrain/prefab/{0}.prefab", assetName);
        }

        public static string GetTerrainBoundaryWallPrefab()
        {
            return GetTerrainChunkPrefab(Constant.Terrain.BoundaryWallAssetName);
        }

        public static string GetUIFormAsset(string assetName)
        {
            return Utility.Text.Format("Assets/MainGame/UI/UIForms/{0}.prefab", assetName);
        }

        public static string GetUISoundAsset(string assetName)
        {
            return Utility.Text.Format("Assets/MainGame/UI/UISounds/{0}.wav", assetName);
        }

        public static string GetSkillIconAsset(string assetName)
        {
            return Utility.Text.Format("Assets/MainGame/UI/SkillIcons/{0}.png", assetName);
        }

        public static string GetMaterialAsset(string assetName)
        {
            return Utility.Text.Format("Assets/MainGame/Model/Materials/{0}.mat", assetName);
        }

       

    }
}
