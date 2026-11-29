using System;
using System.Collections.Generic;

namespace ReversiGameSystem.Game;

internal enum DiscColor
{
    Empty,
    Black,
    White
}

internal sealed class ReversiBoard
{
    internal const int Size = 8;

    private static readonly (int Row, int Column)[] Directions =
    {
        (-1, -1), (-1, 0), (-1, 1),
        (0, -1), (0, 1),
        (1, -1), (1, 0), (1, 1)
    };

    private readonly DiscColor[,] _cells = new DiscColor[Size, Size];

    internal DiscColor this[int row, int column]
    {
        get
        {
            if (row < 0 || row >= Size)
            {
                throw new ArgumentOutOfRangeException(nameof(row), row,
                    "The row must be within the board.");
            }

            if (column < 0 || column >= Size)
            {
                throw new ArgumentOutOfRangeException(nameof(column), column,
                    "The column must be within the board.");
            }

            return _cells[row, column];
        }
    }

    internal static ReversiBoard CreateInitial()
    {
        ReversiBoard board = new ReversiBoard();
        int center = Size / 2;
        int precedingCenter = center - 1;
        board._cells[precedingCenter, precedingCenter] = DiscColor.White;
        board._cells[precedingCenter, center] = DiscColor.Black;
        board._cells[center, precedingCenter] = DiscColor.Black;
        board._cells[center, center] = DiscColor.White;
        return board;
    }

    internal static ReversiBoard FromRows(params string[] rows)
    {
        if (rows == null || rows.Length != Size)
        {
            throw new ArgumentException("A board requires exactly eight rows.", nameof(rows));
        }

        ReversiBoard board = new ReversiBoard();
        for (int row = 0; row < Size; row++)
        {
            board.ReadRow(rows[row], row);
        }

        return board;
    }

    private void ReadRow(string rowCells, int row)
    {
        if (rowCells == null || rowCells.Length != Size)
        {
            throw new ArgumentException(
                "Every board row requires exactly eight cells.", nameof(rowCells));
        }

        for (int column = 0; column < Size; column++)
        {
            _cells[row, column] = rowCells[column] switch
            {
                '.' => DiscColor.Empty,
                'B' => DiscColor.Black,
                'W' => DiscColor.White,
                _ => throw new ArgumentException(
                    "Board cells must use '.', 'B', or 'W'.", nameof(rowCells))
            };
        }
    }

    internal int Count(DiscColor color)
    {
        int count = 0;
        for (int row = 0; row < Size; row++)
        {
            for (int column = 0; column < Size; column++)
            {
                if (_cells[row, column] == color)
                {
                    count++;
                }
            }
        }

        return count;
    }

    internal IReadOnlyList<BoardPosition> GetValidMoves(DiscColor color)
    {
        List<BoardPosition> positions = new List<BoardPosition>();
        if (color == DiscColor.Empty)
        {
            return positions;
        }

        for (int row = 0; row < Size; row++)
        {
            for (int column = 0; column < Size; column++)
            {
                BoardPosition position = new BoardPosition(row, column);
                if (_cells[row, column] == DiscColor.Empty
                    && GetFlippedPositions(color, position).Count > 0)
                {
                    positions.Add(position);
                }
            }
        }

        return positions;
    }

    internal static DiscColor GetOpponent(DiscColor color)
    {
        return color switch
        {
            DiscColor.Black => DiscColor.White,
            DiscColor.White => DiscColor.Black,
            _ => throw new ArgumentOutOfRangeException(nameof(color))
        };
    }

    private IReadOnlyList<BoardPosition> GetFlippedPositions(
        DiscColor color,
        BoardPosition position)
    {
        List<BoardPosition> flippedPositions = new List<BoardPosition>();
        DiscColor opponent = GetOpponent(color);
        foreach ((int rowDirection, int columnDirection) in Directions)
        {
            List<BoardPosition> line = new List<BoardPosition>();
            int row = position.Row + rowDirection;
            int column = position.Column + columnDirection;
            while (IsInside(row, column) && _cells[row, column] == opponent)
            {
                line.Add(new BoardPosition(row, column));
                row += rowDirection;
                column += columnDirection;
            }

            if (line.Count > 0
                && IsInside(row, column)
                && _cells[row, column] == color)
            {
                flippedPositions.AddRange(line);
            }
        }

        return flippedPositions;
    }

    private static bool IsInside(int row, int column)
    {
        return row >= 0 && row < Size && column >= 0 && column < Size;
    }
}
