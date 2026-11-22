using UnityEngine;

namespace MainGame
{
    public sealed class FreeModeLevelConfig : LevelEntityConfigBase
    {
        [SerializeField]
        private Transform m_DefaultPlayerSpawn;

        [SerializeField]
        private MiniGameSpotManifest m_SpotManifest;

        public Transform DefaultPlayerSpawn => m_DefaultPlayerSpawn;

        public MiniGameSpotManifest SpotManifest => m_SpotManifest;
    }
}
