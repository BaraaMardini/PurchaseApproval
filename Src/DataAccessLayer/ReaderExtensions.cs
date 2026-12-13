using Microsoft.Data.SqlClient;

// Small helpers replacing the repeated "reader.IsDBNull(reader.GetOrdinal(..)) ? .. : .." pattern.
public static class ReaderExtensions
{
    public static string? GetStringOrNull(this SqlDataReader r, string col)
    {
        int i = r.GetOrdinal(col);
        return r.IsDBNull(i) ? null : r.GetString(i);
    }

    public static int GetInt32OrDefault(this SqlDataReader r, string col)
    {
        int i = r.GetOrdinal(col);
        return r.IsDBNull(i) ? 0 : r.GetInt32(i);
    }

    public static int? GetInt32OrNull(this SqlDataReader r, string col)
    {
        int i = r.GetOrdinal(col);
        return r.IsDBNull(i) ? null : r.GetInt32(i);
    }

    public static long GetInt64OrDefault(this SqlDataReader r, string col)
    {
        int i = r.GetOrdinal(col);
        return r.IsDBNull(i) ? 0 : r.GetInt64(i);
    }

    public static decimal GetDecimalOrDefault(this SqlDataReader r, string col)
    {
        int i = r.GetOrdinal(col);
        return r.IsDBNull(i) ? 0m : r.GetDecimal(i);
    }

    public static bool GetBooleanOrDefault(this SqlDataReader r, string col)
    {
        int i = r.GetOrdinal(col);
        return !r.IsDBNull(i) && r.GetBoolean(i);
    }

    public static DateTime GetDateTimeOrDefault(this SqlDataReader r, string col)
    {
        int i = r.GetOrdinal(col);
        return r.IsDBNull(i) ? default : r.GetDateTime(i);
    }

    public static DateTime? GetDateTimeOrNull(this SqlDataReader r, string col)
    {
        int i = r.GetOrdinal(col);
        return r.IsDBNull(i) ? null : r.GetDateTime(i);
    }
}
