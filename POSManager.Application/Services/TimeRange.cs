namespace POSManager.Application.Services;

internal static class TimeRange
{
    /// <summary>
    /// Sales are stored in UTC. A date that arrives from a query string may be local, UTC or
    /// unspecified, so it is normalised to UTC before it is compared with stored values.
    /// </summary>
    public static DateTime ToUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Local => value.ToUniversalTime(),
        DateTimeKind.Utc => value,
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
    };

    public static DateTime? ToUtc(DateTime? value) => value.HasValue ? ToUtc(value.Value) : null;
}
