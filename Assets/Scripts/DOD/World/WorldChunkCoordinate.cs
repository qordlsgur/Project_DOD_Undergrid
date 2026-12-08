using System;

namespace Prohect_DOD_Undergird.DOD.World
{
    /// <summary>청크의 네 변을 식별합니다.</summary>
    public enum WorldChunkSide : byte
    {
        West,
        East,
        South,
        North
    }

    /// <summary>
    /// 절대 월드 셀 좌표를 기준으로 한 청크 주소입니다. 음수 좌표도 바닥 나눗셈으로 처리합니다.
    /// </summary>
    public readonly struct WorldChunkCoordinate : IEquatable<WorldChunkCoordinate>
    {
        public int X { get; }
        public int Y { get; }
        /// <summary>절대 셀 좌표를 청크 좌표로 변환합니다.</summary>

        public WorldChunkCoordinate(int x, int y)
        {
            X = x;
            Y = y;
        }
        /// <summary>절대 셀 좌표를 청크 좌표로 변환합니다.</summary>

        public static WorldChunkCoordinate FromWorldCell(WorldCellCoordinate worldCell, int chunkSize)
        {
            ValidateChunkSize(chunkSize);
            return new WorldChunkCoordinate(
                FloorDivide(worldCell.X, chunkSize),
                FloorDivide(worldCell.Y, chunkSize));
        }
        /// <summary>절대 셀 좌표를 청크 내부 좌표로 변환합니다.</summary>

        public WorldGridCoordinate ToLocalCell(WorldCellCoordinate worldCell, int chunkSize)
        {
            ValidateChunkSize(chunkSize);
            WorldChunkCoordinate actualChunk = FromWorldCell(worldCell, chunkSize);
            if (actualChunk != this)
            {
                throw new ArgumentOutOfRangeException(nameof(worldCell), "월드 셀이 이 청크에 속하지 않습니다.");
            }

            long localX = (long)worldCell.X - (long)X * chunkSize;
            long localY = (long)worldCell.Y - (long)Y * chunkSize;
            if (localX < 0 || localX >= chunkSize || localY < 0 || localY >= chunkSize ||
                localX > int.MaxValue || localY > int.MaxValue)
            {
                throw new ArgumentOutOfRangeException(nameof(worldCell), "월드 셀을 청크 로컬 좌표로 표현할 수 없습니다.");
            }

            return new WorldGridCoordinate((int)localX, (int)localY);
        }
        /// <summary>청크 좌표와 내부 좌표를 절대 셀 좌표로 변환합니다.</summary>

        public WorldCellCoordinate ToWorldCell(WorldGridCoordinate localCell, int chunkSize)
        {
            ValidateChunkSize(chunkSize);
            if (localCell.X < 0 || localCell.X >= chunkSize || localCell.Y < 0 || localCell.Y >= chunkSize)
            {
                throw new ArgumentOutOfRangeException(nameof(localCell), "청크 로컬 좌표가 청크 경계를 벗어났습니다.");
            }

            long worldX = (long)X * chunkSize + localCell.X;
            long worldY = (long)Y * chunkSize + localCell.Y;
            if (worldX < int.MinValue || worldX > int.MaxValue ||
                worldY < int.MinValue || worldY > int.MaxValue)
            {
                throw new OverflowException("청크 로컬 좌표가 WorldCellCoordinate의 표현 범위를 벗어났습니다.");
            }

            return new WorldCellCoordinate((int)worldX, (int)worldY);
        }
        /// <summary>좌표와 청크 범위 값이 같은지 비교합니다.</summary>

        public bool Equals(WorldChunkCoordinate other)
        {
            return X == other.X && Y == other.Y;
        }
        /// <summary>좌표와 청크 범위 값이 같은지 비교합니다.</summary>

        public override bool Equals(object obj)
        {
            return obj is WorldChunkCoordinate other && Equals(other);
        }
        /// <summary>값 비교에 일관된 해시 코드를 반환합니다.</summary>

        public override int GetHashCode()
        {
            unchecked
            {
                return (X * 397) ^ Y;
            }
        }

        public static bool operator ==(WorldChunkCoordinate left, WorldChunkCoordinate right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(WorldChunkCoordinate left, WorldChunkCoordinate right)
        {
            return !left.Equals(right);
        }
        /// <summary>음수 입력에서도 수학적 내림을 보장하는 정수 나눗셈을 합니다.</summary>

        private static int FloorDivide(int value, int divisor)
        {
            int quotient = value / divisor;
            int remainder = value % divisor;
            return remainder < 0 ? quotient - 1 : quotient;
        }
        /// <summary>청크 크기 설정의 유효성을 확인합니다.</summary>

        private static void ValidateChunkSize(int chunkSize)
        {
            if (chunkSize <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(chunkSize), "청크 크기는 1 이상이어야 합니다.");
            }
        }
    }
}
