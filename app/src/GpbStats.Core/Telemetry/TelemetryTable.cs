namespace GpbStats.Core.Telemetry;

/// <summary>Telemetry samples stored by column: one array per CSV column, all the same length.</summary>
public sealed class TelemetryTable
{
    private readonly Dictionary<string, double[]> _columns;

    public TelemetryTable(IReadOnlyDictionary<string, double[]> columns)
    {
        _columns = new Dictionary<string, double[]>(columns);
        Length = _columns.Count == 0 ? 0 : _columns.Values.First().Length;
    }

    /// <summary>Number of samples.</summary>
    public int Length { get; }

    public IEnumerable<string> ColumnNames => _columns.Keys;

    /// <summary>The samples of a column, which must exist.</summary>
    public double[] this[string column] => _columns[column];

    public bool TryGet(string column, out double[] values) => _columns.TryGetValue(column, out values!);

    /// <summary>A copy with one column added or replaced.</summary>
    public TelemetryTable With(string column, double[] values) =>
        new(new Dictionary<string, double[]>(_columns) { [column] = values });

    /// <summary>
    /// Reads the plugin's CSV: a header line, then one line per sample. Lines with a different
    /// number of fields than the header (a sample cut short when the game closed) are dropped.
    /// </summary>
    public static (IReadOnlyList<string> Header, IReadOnlyList<double[]> Rows) ParseCsv(string text)
    {
        var lines = text.Split('\n');
        var header = lines[0].TrimEnd('\r').Split(',');
        List<double[]> rows = [];
        for (var i = 1; i < lines.Length; i++)
        {
            var fields = lines[i].TrimEnd('\r').Split(',');
            if (fields.Length == header.Length)
            {
                rows.Add(Array.ConvertAll(fields, JsMath.ParseNumber));
            }
        }

        return (header, rows);
    }
}
