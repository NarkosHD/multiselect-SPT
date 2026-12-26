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
