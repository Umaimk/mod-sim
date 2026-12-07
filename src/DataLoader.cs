using System.Globalization;

namespace QueueingModel;

/// <summary>One patient, times in minutes.</summary>
public sealed record PatientRecord(double Arrival, double ServiceStart, double ServiceEnd)
{
    public double Wait => ServiceStart - Arrival;
    public double ServiceTime => ServiceEnd - ServiceStart;
}

/// <summary>Reads the CSV file and validates it.</summary>
public static class DataLoader
{
    public static (string[] Headers, List<string[]> Rows) ReadCsv(string path)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException($"File not found: {path}");

        var lines = File.ReadAllLines(path).Where(l => !string.IsNullOrWhiteSpace(l)).ToList();
        if (lines.Count < 2)
            throw new InvalidDataException("The file needs a header row and at least one data row.");

        var headers = SplitLine(lines[0]);
        var rows = lines.Skip(1).Select(SplitLine).ToList();
        return (headers, rows);
    }

    public static List<PatientRecord> BuildRecords(
        List<string[]> rows, int arrivalCol, int startCol, int endCol)
    {
        var records = new List<PatientRecord>();
        for (int i = 0; i < rows.Count; i++)
        {
            int line = i + 2; // +1 header, +1 for 1-based numbering
            double arrival = ParseCell(rows[i], arrivalCol, line);
            double start = ParseCell(rows[i], startCol, line);
            double end = ParseCell(rows[i], endCol, line);

            if (start < arrival)
                throw new InvalidDataException($"Line {line}: service starts before arrival.");
            if (end <= start)
                throw new InvalidDataException($"Line {line}: service end must be after service start.");
            if (records.Count > 0 && arrival < records[^1].Arrival)
                throw new InvalidDataException($"Line {line}: arrivals are not in time order.");

            records.Add(new PatientRecord(arrival, start, end));
        }
        return records;
    }

    private static double ParseCell(string[] row, int col, int line)
    {
        if (col >= row.Length)
            throw new InvalidDataException($"Line {line}: column {col + 1} is missing.");
        if (!double.TryParse(row[col], NumberStyles.Float, CultureInfo.InvariantCulture, out double v))
            throw new InvalidDataException($"Line {line}: '{row[col]}' is not a number.");
        return v;
    }

    // Splits one CSV line, honouring "quoted, fields".
    private static string[] SplitLine(string line)
    {
        var fields = new List<string>();
        var current = new System.Text.StringBuilder();
        bool inQuotes = false;
        foreach (char c in line)
        {
            if (c == '"') inQuotes = !inQuotes;
            else if (c == ',' && !inQuotes) { fields.Add(current.ToString().Trim()); current.Clear(); }
            else current.Append(c);
        }
        fields.Add(current.ToString().Trim());
        return fields.ToArray();
    }
}
