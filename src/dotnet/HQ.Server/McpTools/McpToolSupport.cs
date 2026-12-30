using System.Globalization;
using System.Security.Claims;
using System.Text.Json;

using FluentResults;

using HQ.Abstractions.Enumerations;

using Microsoft.AspNetCore.Http;

namespace HQ.Server.McpTools;

internal static class McpToolSupport
{
    private static readonly string[] StaffRoles = ["staff", "manager", "partner", "executive", "administrator"];

    // Mirrors HQAuthorizationPolicies.Staff, which backs every read endpoint
    // these tools wrap. MapMcp only requires authentication, so the role
    // check has to happen here.
    public static void RequireStaffRole(IHttpContextAccessor httpContextAccessor)
    {
        var user = httpContextAccessor.HttpContext?.User;
        if (user?.Identity?.IsAuthenticated != true
            || !user.Claims.Any(c => c.Type == ClaimTypes.Role && StaffRoles.Contains(c.Value)))
        {
            throw new UnauthorizedAccessException("The current user does not have a role that permits HQ access.");
        }
    }

    public static T Unwrap<T>(Result<T> result)
    {
        if (result.IsFailed)
        {
            throw new InvalidOperationException(string.Join("; ", result.Errors.Select(e => e.Message)));
        }

        return result.Value;
    }

    public static string ToJson<T>(T value) =>
        JsonSerializer.Serialize(value, new JsonSerializerOptions { WriteIndented = true });

    public static DateOnly? ParseDate(string? value, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        if (!DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
        {
            throw new ArgumentException($"Parameter '{parameterName}' must be a date in yyyy-MM-dd format, got '{value}'.");
        }

        return date;
    }

    public static DateOnly RequireDate(string? value, string parameterName) =>
        ParseDate(value, parameterName)
        ?? throw new ArgumentException($"Parameter '{parameterName}' is required and must be a date in yyyy-MM-dd format.");

    public static Period? ParsePeriod(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        if (!Enum.TryParse<Period>(value, ignoreCase: true, out var period) || period == Period.Custom)
        {
            throw new ArgumentException($"Parameter 'period' must be one of: Week, LastWeek, Month, LastMonth, Quarter, Year, Today. Got '{value}'.");
        }

        return period;
    }

    public static Guid RequireGuid(string? value, string parameterName)
    {
        if (!Guid.TryParse(value, out var guid))
        {
            throw new ArgumentException($"Parameter '{parameterName}' must be a GUID, got '{value}'.");
        }

        return guid;
    }

    public static Guid? ParseGuid(string? value, string parameterName) =>
        string.IsNullOrWhiteSpace(value) ? null : RequireGuid(value, parameterName);
}