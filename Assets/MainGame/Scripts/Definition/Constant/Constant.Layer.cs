//------------------------------------------------------------
// Game Framework
// Copyright © 2013-2021 Jiang Yin. All rights reserved.
// Homepage: https://gameframework.cn/
// Feedback: mailto:ellan@gameframework.cn
//------------------------------------------------------------

using UnityEngine;

namespace MainGame
{
    public static partial class Constant
    {
        /// <summary>
        /// 层。
        /// </summary>
        public static class Layer
        {
            public const string DefaultLayerName = "Default";
            public static readonly int DefaultLayerId = LayerMask.NameToLayer(DefaultLayerName);

            public const string UILayerName = "UI";
            public static readonly int UILayerId = LayerMask.NameToLayer(UILayerName);

            public const string CharacterLayerName = "Character";
            public static readonly int CharacterLayerId = LayerMask.NameToLayer(CharacterLayerName);

            public const string NoCollideCharacterLayerName = "NoCollideCharacter";
            public static readonly int NoCollideCharacterLayerId = LayerMask.NameToLayer(NoCollideCharacterLayerName);

            public const string BikeLayerName = "Bike";
            public static readonly int BikeLayerId = LayerMask.NameToLayer(BikeLayerName);

            public const string CameraLayerName = "Camera";
            public static readonly int CameraLyerId=LayerMask.NameToLayer(CameraLayerName);

            public const string WallLayerName = "Wall";
            public static readonly int WallLayerId = LayerMask.NameToLayer(WallLayerName);

            /// <summary>起身缓动时临时挂到该层，并从游戏相机 cullingMask 排除（Scene 视图仍可见）。</summary>
            public const string StandUpHiddenLayerName = "StandUpHidden";
            public static readonly int StandUpHiddenLayerId = LayerMask.NameToLayer(StandUpHiddenLayerName);
        }
    }
}
