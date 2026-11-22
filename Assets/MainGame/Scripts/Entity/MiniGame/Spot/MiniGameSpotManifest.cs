using System.Collections.Generic;
using UnityEngine;

namespace MainGame
{
    [System.Serializable]
    public sealed class MiniGameSpotManifestEntry
    {
        [SerializeField]
        private int m_SpotId;

        [SerializeField]
        private MiniGameEnum m_MiniGameType = MiniGameEnum.Unknown;

        [SerializeField]
        private UITranslationEnum m_DescriptionTranslation = UITranslationEnum.Unknown;

        [SerializeField]
        private Vector3 m_Position;

        [SerializeField]
        private Quaternion m_Rotation = Quaternion.identity;

        [SerializeField]
        private Vector3 m_Scale = Vector3.one;

        [SerializeField]
        private int m_LinkedSpotId;

        [SerializeField]
        [Min(0.1f)]
        private float m_CableTransferDuration = MiniGameSpotCableTransferConfigUtility.DefaultCableTransferDuration;

        [SerializeField]
        private bool m_HasShowcaseCameraPoint;

        [SerializeField]
        private Vector3 m_ShowcaseCameraPosition;

        [SerializeField]
        private Quaternion m_ShowcaseCameraRotation = Quaternion.identity;

        [SerializeField]
        [Min(0.1f)]
        private float m_CableRevealDuration = MiniGameSpotCableTransferConfigUtility.DefaultCableRevealDuration;

        [SerializeField]
        [Min(0.1f)]
        private float m_ShowcaseCameraMoveDuration =
            MiniGameSpotCableTransferConfigUtility.DefaultShowcaseCameraMoveDuration;

        [SerializeField]
        [Min(0f)]
        private float m_LoadDistance;

        [SerializeField]
        [Min(0)]
        private int m_Reward;

        [SerializeField]
        [Min(0)]
        private int m_StaminaCost;

        [SerializeField]
        private int m_RefreshTime;

        [SerializeField]
        [Min(1f)]
        private float m_TimeLimitSeconds;

        [SerializeField]
        [Min(0)]
        private int m_RequiredScore;

        [SerializeField]
        private MiniGameSpotWaypointData[] m_Waypoints = System.Array.Empty<MiniGameSpotWaypointData>();

        [SerializeField]
        [Min(0.1f)]
        private float m_RollingStoneSpawnCooldownSeconds = MiniGameSpotRollingStoneConfigUtility.DefaultSpawnCooldownSeconds;

        [SerializeField]
        private MiniGameSpotRollingStoneSpawnData[] m_RollingStoneSpawns =
            System.Array.Empty<MiniGameSpotRollingStoneSpawnData>();

        [SerializeField]
        private MiniGameSpotRollingStoneTriggerData m_RollingStoneTrigger;

        [SerializeField]
        private MiniGameSpotKickBallBallData[] m_KickBallBalls =
            System.Array.Empty<MiniGameSpotKickBallBallData>();

        [SerializeField]
        private MiniGameSpotKickBallGoalData m_KickBallGoal;

        [SerializeField]
        private MiniGameSpotChallengeSessionEntry[] m_ChallengeSessionSpots =
            System.Array.Empty<MiniGameSpotChallengeSessionEntry>();

        public int SpotId => m_SpotId;

        public MiniGameEnum MiniGameType => m_MiniGameType;

        public UITranslationEnum DescriptionTranslation => m_DescriptionTranslation;

        public Vector3 Position => m_Position;

        public Quaternion Rotation => m_Rotation;

        public Vector3 Scale => m_Scale;

        public int LinkedSpotId => m_LinkedSpotId;

        public float CableTransferDuration => m_CableTransferDuration;

        public bool HasShowcaseCameraPoint => m_HasShowcaseCameraPoint;

        public Vector3 ShowcaseCameraPosition => m_ShowcaseCameraPosition;

        public Quaternion ShowcaseCameraRotation => m_ShowcaseCameraRotation;

        public float CableRevealDuration => m_CableRevealDuration;

        public float ShowcaseCameraMoveDuration => m_ShowcaseCameraMoveDuration;

        public float LoadDistance => m_LoadDistance;

        public int Reward => m_Reward;

        public int StaminaCost => m_StaminaCost;

        public int RefreshTime => m_RefreshTime;

        public float TimeLimitSeconds => m_TimeLimitSeconds;

        public int RequiredScore => m_RequiredScore;

        public MiniGameSpotWaypointData[] Waypoints => m_Waypoints ?? System.Array.Empty<MiniGameSpotWaypointData>();

        public float RollingStoneSpawnCooldownSeconds => m_RollingStoneSpawnCooldownSeconds;

        public MiniGameSpotRollingStoneSpawnData[] RollingStoneSpawns =>
            m_RollingStoneSpawns ?? System.Array.Empty<MiniGameSpotRollingStoneSpawnData>();

        public MiniGameSpotRollingStoneTriggerData RollingStoneTrigger => m_RollingStoneTrigger;

        public MiniGameSpotKickBallBallData[] KickBallBalls =>
            m_KickBallBalls ?? System.Array.Empty<MiniGameSpotKickBallBallData>();

        public MiniGameSpotKickBallGoalData KickBallGoal => m_KickBallGoal;

        public MiniGameSpotChallengeSessionEntry[] ChallengeSessionSpots =>
            m_ChallengeSessionSpots ?? System.Array.Empty<MiniGameSpotChallengeSessionEntry>();

        public float ResolveLoadDistance()
        {
            return m_LoadDistance > 0f ? m_LoadDistance : Constant.MiniGame.LoadRadius;
        }

        public void SetData(
            int spotId,
            MiniGameEnum miniGameType,
            Vector3 position,
            Quaternion rotation,
            Vector3 scale,
            int linkedSpotId = 0,
            float cableTransferDuration = 0f,
            float loadDistance = 0f,
            int reward = 0,
            int staminaCost = 0,
            UITranslationEnum descriptionTranslation = UITranslationEnum.Unknown,
            int refreshTime = 0,
            float timeLimitSeconds = 0f,
            int requiredScore = 0,
            MiniGameSpotWaypointData[] waypoints = null,
            float rollingStoneSpawnCooldownSeconds = 0f,
            MiniGameSpotRollingStoneSpawnData[] rollingStoneSpawns = null,
            MiniGameSpotRollingStoneTriggerData rollingStoneTrigger = default,
            MiniGameSpotKickBallBallData[] kickBallBalls = null,
            MiniGameSpotKickBallGoalData kickBallGoal = default,
            MiniGameSpotChallengeSessionEntry[] challengeSessionSpots = null)
        {
            m_SpotId = spotId;
            m_MiniGameType = miniGameType;
            m_DescriptionTranslation = descriptionTranslation;
            m_Position = position;
            m_Rotation = rotation;
            m_Scale = scale;
            m_LinkedSpotId = linkedSpotId;
            m_CableTransferDuration = cableTransferDuration > 0f
                ? cableTransferDuration
                : MiniGameSpotCableTransferConfigUtility.DefaultCableTransferDuration;
            m_HasShowcaseCameraPoint = false;
            m_ShowcaseCameraPosition = Vector3.zero;
            m_ShowcaseCameraRotation = Quaternion.identity;
            m_CableRevealDuration = MiniGameSpotCableTransferConfigUtility.DefaultCableRevealDuration;
            m_ShowcaseCameraMoveDuration = MiniGameSpotCableTransferConfigUtility.DefaultShowcaseCameraMoveDuration;
            m_LoadDistance = loadDistance;
            m_Reward = reward;
            m_StaminaCost = Mathf.Max(0, staminaCost);
            m_RefreshTime = refreshTime;
            m_TimeLimitSeconds = timeLimitSeconds;
            m_RequiredScore = Mathf.Max(0, requiredScore);
            m_Waypoints = waypoints ?? System.Array.Empty<MiniGameSpotWaypointData>();
            m_RollingStoneSpawnCooldownSeconds = rollingStoneSpawnCooldownSeconds > 0f
                ? rollingStoneSpawnCooldownSeconds
                : MiniGameSpotRollingStoneConfigUtility.DefaultSpawnCooldownSeconds;
            m_RollingStoneSpawns = rollingStoneSpawns ?? System.Array.Empty<MiniGameSpotRollingStoneSpawnData>();
            m_RollingStoneTrigger = rollingStoneTrigger;
            m_KickBallBalls = kickBallBalls ?? System.Array.Empty<MiniGameSpotKickBallBallData>();
            m_KickBallGoal = kickBallGoal;
            m_ChallengeSessionSpots = challengeSessionSpots ?? System.Array.Empty<MiniGameSpotChallengeSessionEntry>();
        }
    }

    [CreateAssetMenu(menuName = "Bike/MiniGame Spot Manifest", fileName = "MiniGameSpotManifest")]
    public sealed class MiniGameSpotManifest : ScriptableObject
    {
        private const float BoundsPadding = 50f;

        [SerializeField]
        private List<MiniGameSpotManifestEntry> m_Entries = new List<MiniGameSpotManifestEntry>();

        private Dictionary<int, MiniGameSpotManifestEntry> m_Lookup;
        private MiniGameSpotQuadtree m_Quadtree;

        public IReadOnlyList<MiniGameSpotManifestEntry> Entries => m_Entries;

        public MiniGameSpotQuadtree Quadtree
        {
            get
            {
                if (m_Quadtree == null)
                {
                    RebuildLookup();
                }

                return m_Quadtree;
            }
        }

        private void OnEnable()
        {
            RebuildLookup();
        }

        public void RebuildLookup()
        {
            m_Lookup = new Dictionary<int, MiniGameSpotManifestEntry>();
            m_Quadtree = new MiniGameSpotQuadtree();

            for (int i = 0; i < m_Entries.Count; i++)
            {
                MiniGameSpotManifestEntry entry = m_Entries[i];
                if (entry == null || entry.SpotId <= 0)
                {
                    continue;
                }

                m_Lookup[entry.SpotId] = entry;
            }

            Rect bounds = MiniGameSpotQuadtree.ComputeBounds(m_Entries, BoundsPadding);
            m_Quadtree.Rebuild(m_Entries, bounds);
        }

        public bool TryGetEntry(int spotId, out MiniGameSpotManifestEntry entry)
        {
            if (m_Lookup == null)
            {
                RebuildLookup();
            }

            return m_Lookup.TryGetValue(spotId, out entry);
        }

        public bool TryGetSpawnPointEntry(int spotId, out MiniGameSpotManifestEntry entry)
        {
            if (!TryGetEntry(spotId, out entry) || entry.MiniGameType != MiniGameEnum.出生点)
            {
                entry = null;
                return false;
            }

            return true;
        }

        public bool TryGetMinimumSpawnPointEntry(out MiniGameSpotManifestEntry entry)
        {
            entry = null;
            int minSpotId = int.MaxValue;

            for (int i = 0; i < m_Entries.Count; i++)
            {
                MiniGameSpotManifestEntry candidate = m_Entries[i];
                if (candidate == null || candidate.MiniGameType != MiniGameEnum.出生点 || candidate.SpotId <= 0)
                {
                    continue;
                }

                if (candidate.SpotId < minSpotId)
                {
                    minSpotId = candidate.SpotId;
                    entry = candidate;
                }
            }

            return entry != null;
        }

        public void QueryNear(Vector3 center, float radius, List<MiniGameSpotManifestEntry> results)
        {
            Quadtree.QueryCircle(center, radius, results);
        }

        public float GetMaxQueryRadius()
        {
            float maxRadius = Constant.MiniGame.LoadRadius;
            for (int i = 0; i < m_Entries.Count; i++)
            {
                MiniGameSpotManifestEntry entry = m_Entries[i];
                if (entry == null)
                {
                    continue;
                }

                maxRadius = Mathf.Max(maxRadius, entry.ResolveLoadDistance());
            }

            return maxRadius;
        }
    }
}
