using System.Collections.Generic;
using UnityEngine;

namespace MainGame
{
    /// <summary>
    /// XZ 平面四叉树，用于按玩家位置查询附近的小游戏放置点。
    /// </summary>
    public sealed class MiniGameSpotQuadtree
    {
        private const int MaxEntriesPerNode = 8;
        private const int MaxDepth = 8;

        private sealed class Node
        {
            public Rect Bounds;
            public readonly List<MiniGameSpotManifestEntry> Entries = new List<MiniGameSpotManifestEntry>();
            public Node TopLeft;
            public Node TopRight;
            public Node BottomLeft;
            public Node BottomRight;
        }

        private Node m_Root;

        public void Rebuild(IReadOnlyList<MiniGameSpotManifestEntry> entries, Rect bounds)
        {
            m_Root = new Node { Bounds = bounds };
            if (entries == null || entries.Count == 0)
            {
                return;
            }

            for (int i = 0; i < entries.Count; i++)
            {
                MiniGameSpotManifestEntry entry = entries[i];
                if (entry == null || entry.SpotId <= 0)
                {
                    continue;
                }

                Insert(m_Root, entry, 0);
            }
        }

        public void QueryCircle(Vector3 center, float radius, List<MiniGameSpotManifestEntry> results)
        {
            results.Clear();
            if (m_Root == null || radius <= 0f)
            {
                return;
            }

            float radiusSqr = radius * radius;
            QueryCircle(m_Root, center, radiusSqr, results);
        }

        public static Rect ComputeBounds(IReadOnlyList<MiniGameSpotManifestEntry> entries, float padding)
        {
            if (entries == null || entries.Count == 0)
            {
                return new Rect(-padding, -padding, padding * 2f, padding * 2f);
            }

            float minX = float.MaxValue;
            float minZ = float.MaxValue;
            float maxX = float.MinValue;
            float maxZ = float.MinValue;
            bool hasEntry = false;

            for (int i = 0; i < entries.Count; i++)
            {
                MiniGameSpotManifestEntry entry = entries[i];
                if (entry == null)
                {
                    continue;
                }

                Vector3 position = entry.Position;
                minX = Mathf.Min(minX, position.x);
                minZ = Mathf.Min(minZ, position.z);
                maxX = Mathf.Max(maxX, position.x);
                maxZ = Mathf.Max(maxZ, position.z);
                hasEntry = true;
            }

            if (!hasEntry)
            {
                return new Rect(-padding, -padding, padding * 2f, padding * 2f);
            }

            minX -= padding;
            minZ -= padding;
            maxX += padding;
            maxZ += padding;
            return Rect.MinMaxRect(minX, minZ, maxX, maxZ);
        }

        private static void Insert(Node node, MiniGameSpotManifestEntry entry, int depth)
        {
            if (!node.Bounds.Contains(new Vector2(entry.Position.x, entry.Position.z)))
            {
                return;
            }

            if (node.Entries.Count < MaxEntriesPerNode || depth >= MaxDepth)
            {
                node.Entries.Add(entry);
                return;
            }

            if (node.TopLeft == null)
            {
                Subdivide(node);
            }

            Insert(node.TopLeft, entry, depth + 1);
            Insert(node.TopRight, entry, depth + 1);
            Insert(node.BottomLeft, entry, depth + 1);
            Insert(node.BottomRight, entry, depth + 1);
        }

        private static void Subdivide(Node node)
        {
            float halfWidth = node.Bounds.width * 0.5f;
            float halfHeight = node.Bounds.height * 0.5f;
            float midX = node.Bounds.xMin + halfWidth;
            float midZ = node.Bounds.yMin + halfHeight;

            node.TopLeft = new Node { Bounds = Rect.MinMaxRect(node.Bounds.xMin, midZ, midX, node.Bounds.yMax) };
            node.TopRight = new Node { Bounds = Rect.MinMaxRect(midX, midZ, node.Bounds.xMax, node.Bounds.yMax) };
            node.BottomLeft = new Node { Bounds = Rect.MinMaxRect(node.Bounds.xMin, node.Bounds.yMin, midX, midZ) };
            node.BottomRight = new Node { Bounds = Rect.MinMaxRect(midX, node.Bounds.yMin, node.Bounds.xMax, midZ) };

            for (int i = 0; i < node.Entries.Count; i++)
            {
                MiniGameSpotManifestEntry entry = node.Entries[i];
                Insert(node.TopLeft, entry, 0);
                Insert(node.TopRight, entry, 0);
                Insert(node.BottomLeft, entry, 0);
                Insert(node.BottomRight, entry, 0);
            }

            node.Entries.Clear();
        }

        private void QueryCircle(Node node, Vector3 center, float radiusSqr, List<MiniGameSpotManifestEntry> results)
        {
            if (node == null || !CircleIntersectsRect(center, radiusSqr, node.Bounds))
            {
                return;
            }

            for (int i = 0; i < node.Entries.Count; i++)
            {
                MiniGameSpotManifestEntry entry = node.Entries[i];
                if (entry == null)
                {
                    continue;
                }

                float dx = entry.Position.x - center.x;
                float dz = entry.Position.z - center.z;
                if (dx * dx + dz * dz <= radiusSqr)
                {
                    results.Add(entry);
                }
            }

            if (node.TopLeft != null)
            {
                QueryCircle(node.TopLeft, center, radiusSqr, results);
                QueryCircle(node.TopRight, center, radiusSqr, results);
                QueryCircle(node.BottomLeft, center, radiusSqr, results);
                QueryCircle(node.BottomRight, center, radiusSqr, results);
            }
        }

        private static bool CircleIntersectsRect(Vector3 center, float radiusSqr, Rect rect)
        {
            float closestX = Mathf.Clamp(center.x, rect.xMin, rect.xMax);
            float closestZ = Mathf.Clamp(center.z, rect.yMin, rect.yMax);
            float dx = center.x - closestX;
            float dz = center.z - closestZ;
            return dx * dx + dz * dz <= radiusSqr;
        }
    }
}
