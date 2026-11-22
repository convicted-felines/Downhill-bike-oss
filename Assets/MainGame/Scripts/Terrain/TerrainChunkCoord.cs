using System;

namespace MainGame
{
    public readonly struct TerrainChunkCoord : IEquatable<TerrainChunkCoord>
    {
        public int X { get; }

        public int Z { get; }

        public TerrainChunkCoord(int x, int z)
        {
            X = x;
            Z = z;
        }

        public bool Equals(TerrainChunkCoord other)
        {
            return X == other.X && Z == other.Z;
        }

        public override bool Equals(object obj)
        {
            return obj is TerrainChunkCoord other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                return (X * 397) ^ Z;
            }
        }

        public static bool operator ==(TerrainChunkCoord left, TerrainChunkCoord right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(TerrainChunkCoord left, TerrainChunkCoord right)
        {
            return !left.Equals(right);
        }

        public override string ToString()
        {
            return $"({X}, {Z})";
        }
    }
}
