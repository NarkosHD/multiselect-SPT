namespace MultiSelect;

/// <summary>An item to place, with its size as currently rotated.</summary>
public record Piece(string Id, int Width, int Height);

/// <summary>Top left cell of a piece. Turned means rotated from its current orientation.</summary>
public readonly record struct Spot(int X, int Y, bool Turned = false);

public static class Placement
{
    /// <summary>
    /// Places items with the first strategy that works. Each strategy is retried while it makes progress,
    /// because an item may be blocked by another one of the group that has not moved yet.
    /// </summary>
    public static void Run<T>(IEnumerable<T> items, params Func<T, bool>[] strategies)
    {
        var pending = items.ToList();
        foreach (var tryPlace in strategies)
        {
            while (pending.RemoveAll(item => tryPlace(item)) > 0) { }
        }
    }

    /// <summary>
    /// Keeps the layout if all of it fits, otherwise gathers the pieces in the free cells around the drop point.
    /// The first piece is the dragged one. Pieces without room are left out.
    /// </summary>
    public static Dictionary<string, Spot> Arrange(bool[,] used, List<Piece> pieces, Dictionary<string, Spot> layout, double centerX, double centerY)
    {
        var bySize = pieces.OrderByDescending(p => p.Width * p.Height).ToList();
        if (layout.Count > 0)
        {
            var cells = (bool[,])used.Clone();
            if (pieces.Where(p => layout.ContainsKey(p.Id)).All(p => TryFill(cells, layout[p.Id], p)))
            {
                var kept = new Dictionary<string, Spot>(layout);
                Gather(cells, bySize.Where(p => !layout.ContainsKey(p.Id)), kept, centerX, centerY);
                return kept;
            }
        }

        var draggedFirst = Gather((bool[,])used.Clone(), bySize.Where(p => p != pieces[0]).Prepend(pieces[0]), [], centerX, centerY);
        if (draggedFirst.Count == pieces.Count) return draggedFirst;
        var largestFirst = Gather((bool[,])used.Clone(), bySize, [], centerX, centerY);
        return largestFirst.Count > draggedFirst.Count ? largestFirst : draggedFirst;
    }

    /// <summary>The free spot closest to a point. Turning the piece must save more than one cell of distance.</summary>
    public static Spot? Nearest(bool[,] used, Piece piece, double centerX, double centerY)
    {
        Spot? best = null;
        var bestCost = double.MaxValue;
        foreach (var turned in piece.Width == piece.Height ? new[] { false } : [false, true])
        {
            var (width, height) = Size(piece, turned);
            for (var y = 0; y + height <= used.GetLength(1); y++)
            {
                for (var x = 0; x + width <= used.GetLength(0); x++)
                {
                    var (dx, dy) = (x + width / 2.0 - centerX, y + height / 2.0 - centerY);
                    var cost = Math.Sqrt(dx * dx + dy * dy) + (turned ? 1 : 0);
                    if (cost >= bestCost || !IsFree(used, x, y, width, height)) continue;
                    (best, bestCost) = (new Spot(x, y, turned), cost);
                }
            }
        }
        return best;
    }

    public static bool Overlap(Spot a, Piece pieceA, Spot b, Piece pieceB)
    {
        var ((widthA, heightA), (widthB, heightB)) = (Size(pieceA, a.Turned), Size(pieceB, b.Turned));
        return a.X < b.X + widthB && b.X < a.X + widthA && a.Y < b.Y + heightB && b.Y < a.Y + heightA;
    }

    private static Dictionary<string, Spot> Gather(bool[,] cells, IEnumerable<Piece> pieces, Dictionary<string, Spot> placed, double centerX, double centerY)
    {
        foreach (var piece in pieces)
        {
            if (Nearest(cells, piece, centerX, centerY) is not { } spot) continue;
            TryFill(cells, spot, piece);
            placed[piece.Id] = spot;
        }
        return placed;
    }

    private static bool TryFill(bool[,] cells, Spot spot, Piece piece)
    {
        var (width, height) = Size(piece, spot.Turned);
        if (!IsFree(cells, spot.X, spot.Y, width, height)) return false;
        for (var x = spot.X; x < spot.X + width; x++)
            for (var y = spot.Y; y < spot.Y + height; y++)
                cells[x, y] = true;
        return true;
    }

    private static bool IsFree(bool[,] cells, int left, int top, int width, int height)
    {
        if (left < 0 || top < 0 || left + width > cells.GetLength(0) || top + height > cells.GetLength(1)) return false;
        for (var x = left; x < left + width; x++)
            for (var y = top; y < top + height; y++)
                if (cells[x, y]) return false;
        return true;
    }

    private static (int Width, int Height) Size(Piece piece, bool turned) =>
        turned ? (piece.Height, piece.Width) : (piece.Width, piece.Height);
}
