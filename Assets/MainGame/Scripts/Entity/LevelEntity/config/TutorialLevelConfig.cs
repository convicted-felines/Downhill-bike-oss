using UnityEngine;

namespace MainGame
{
    public sealed class TutorialLevelConfig : LevelEntityConfigBase
    {
        [SerializeField]
        private Transform m_PlayerSpawn;

        [SerializeField]
        private Transform m_WalkEndPoint;

        [SerializeField]
        private Transform m_RideEndPoint;

        [SerializeField]
        private Transform m_DisplayBike;

        public Transform PlayerSpawn => m_PlayerSpawn;

        public Transform WalkEndPoint => m_WalkEndPoint;

        public Transform RideEndPoint => m_RideEndPoint;

        public Transform DisplayBike => m_DisplayBike;
    }
}
