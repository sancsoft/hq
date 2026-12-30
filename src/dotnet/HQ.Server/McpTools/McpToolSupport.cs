using FluentResults;

using HQ.Abstractions.Enumerations;

using ModelContextProtocol;

namespace HQ.Server.McpTools;

internal static class McpToolSupport
{
    // McpException messages are surfaced to the client as tool errors;
    // other exception types are masked as a generic message.
    public static T Unwrap<T>(Result<T> result)
    {
        if (result.IsFailed)
        {
            throw new McpException(string.Join("; ", result.Errors.Select(e => e.Message)));
        }

        return result.Value;
    }

    public static Period? ParsePeriod(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        if (!Enum.TryParse<Period>(value, ignoreCase: true, out var period) || period == Period.Custom)
        {
            throw new McpException($"Parameter 'period' must be one of: Week, LastWeek, Month, LastMonth, Quarter, Year, Today. Got '{value}'.");
        }

        return period;
    }
}