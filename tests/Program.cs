using MultiSelect;

// A one-row grid: cell -> item.
static string Show(string[] row) => string.Concat(row.Select(c => c ?? "."));

static bool Move(string[] row, string item, int to)
{
    if (to < 0 || to >= row.Length || row[to] != null) return false;
    var from = Array.IndexOf(row, item);
    if (from >= 0) row[from] = null!;
    row[to] = item;
    return true;
}

static void Check(string name, string expected, string actual)
{
    if (expected != actual) { Console.Error.WriteLine($"FAIL {name}: expected {expected}, got {actual}"); Environment.Exit(1); }
    Console.WriteLine($"ok   {name}");
}

string[] row = ["A", "B", "C", null!];
var start = row.ToArray();
Placement.Run(["A", "B", "C"], i => Move(row, i, Array.IndexOf(start, i) + 1));
Check("adjacent group shifts by one", ".ABC", Show(row));

row = [null!, "X", null!, null!];
var exact = new Dictionary<string, int> { ["A"] = 0, ["B"] = 1 };
Placement.Run(["A", "B"], i => Move(row, i, exact[i]), i => Move(row, i, Array.IndexOf(row, null)));
Check("blocked item falls back to free space", "AXB.", Show(row));

row = [null!, "X"];
Placement.Run(["A", "B"], i => Move(row, i, Array.IndexOf(row, null)));
Check("full grid keeps what fits", "AX", Show(row));

// Two-dimensional: 'x' is a used cell, letters are the arranged pieces.
static string Arrange(string[] rows, Piece[] pieces, Dictionary<string, Spot> layout, double x, double y)
{
    var used = new bool[rows[0].Length, rows.Length];
    for (var r = 0; r < rows.Length; r++) for (var c = 0; c < rows[0].Length; c++) used[c, r] = rows[r][c] == 'x';
    var result = rows.Select(r => r.ToCharArray()).ToArray();
    foreach (var (id, spot) in Placement.Arrange(used, [.. pieces], layout, x, y))
    {
        var piece = pieces.Single(p => p.Id == id);
        var (w, h) = spot.Turned ? (piece.Height, piece.Width) : (piece.Width, piece.Height);
        for (var r = spot.Y; r < spot.Y + h; r++)
            for (var c = spot.X; c < spot.X + w; c++)
            {
                if (result[r][c] != '.') { Console.Error.WriteLine($"FAIL {id} overlaps at {c},{r}"); Environment.Exit(1); }
                result[r][c] = id[0];
            }
    }
    return string.Join("/", result.Select(r => new string(r)));
}

Piece a = new("A", 1, 1), b = new("B", 1, 1), c = new("C", 1, 1), wide = new("W", 3, 1), big = new("Q", 2, 2);
Check("layout is kept when it fits", "A.B/...", Arrange(["...", "..."], [a, b], new() { ["A"] = new(0, 0), ["B"] = new(2, 0) }, 0.5, 0.5));
Check("blocked layout gathers next to the drop point", "ABx/...", Arrange(["..x", "..."], [a, b], new() { ["A"] = new(0, 0), ["B"] = new(2, 0) }, 0.5, 0.5));
Check("layout past the edge gathers inside", "..BA", Arrange(["...."], [a, b], new() { ["A"] = new(3, 0), ["B"] = new(4, 0) }, 3.5, 0.5));
Check("items from other grids join the kept layout", "AB.", Arrange(["..."], [a, b], new() { ["A"] = new(0, 0) }, 0.5, 0.5));
Check("occupied drop point uses free cells around it", ".Ax/..B", Arrange(["..x", "..."], [a, b], new() { ["A"] = new(2, 0), ["B"] = new(3, 0) }, 2.5, 0.5));
Check("piece turns when it cannot fit as it is", "xWx/xWx/xWx", Arrange(["x.x", "x.x", "x.x"], [wide], new() { ["W"] = new(0, 1) }, 1.5, 1.5));
Check("small dragged item gives way to a large one", "QQ/QQ/A.", Arrange(["..", "..", ".."], [a, big], new() { ["A"] = new(0, 1), ["Q"] = new(1, 1) }, 0.5, 1.5));
Check("what does not fit is left out", 2.ToString(), Arrange(["..x"], [a, b, c], [], 0.5, 0.5).Count(char.IsLetter) - 1 + "");

// Swap: the two destinations must not share a cell.
Check("swap of adjacent items does not overlap", "False", Placement.Overlap(new(2, 0), a, new(0, 0), new("P", 2, 1)).ToString());
Check("swap of a large item over its old place overlaps", "True", Placement.Overlap(new(1, 0), big, new(0, 0), new("P", 2, 1)).ToString());
Check("turned piece is measured as turned", "False", Placement.Overlap(new(0, 0, true), wide, new(1, 0), b).ToString());
