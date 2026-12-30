#!/usr/bin/env -S dotnet run

// Update NuGet package references across a solution (or a single project) to
// the newest version that supports the project's target framework.
//
// `dotnet package update` always moves a package to its newest version, even
// when that version no longer supports the project's target framework -- e.g.
// EF Core 11 and Npgsql.EntityFrameworkCore.PostgreSQL 11 are net11.0-only and
// break restore on net10.0 projects (NuGet/Microsoft have not shipped a fix
// for this yet). Instead, this file-based app lists every package reference
// with `dotnet package list`, asks the NuGet API for the newest version of
// each package that still supports the project's target framework, and patches
// the .csproj files accordingly. Run `dotnet restore` afterwards to verify.
//
// Usage:
//   dotnet run update-packages.cs -- [solution-or-project]
//   dotnet update-packages.cs [solution-or-project]
//   ./update-packages.cs [solution-or-project]    (executable via its shebang)
//
// The target defaults to the first *.slnx or *.sln file in the current
// directory. A package's supported target frameworks come from its nuspec
// dependency groups, falling back to the .nupkg lib/ folders for packages that
// declare no groups (e.g. AWSSDK.S3). Prerelease references stay on the
// prerelease track, stable references on the stable track.

#:property Nullable=enable

using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

// ------------------------------------------------------------------- target

var target = args.Length > 0 ? args[0] : null;
if (string.IsNullOrEmpty(target))
{
    target = Directory.EnumerateFiles(".", "*.slnx")
        .Concat(Directory.EnumerateFiles(".", "*.sln"))
        .Order(StringComparer.Ordinal)
        .FirstOrDefault();
}

if (target is null || !File.Exists(target))
{
    Console.Error.WriteLine("usage: dotnet run update-packages.cs -- <solution-or-project>");
    return 1;
}

target = Path.GetFullPath(target);
Console.WriteLine($"Listing packages for: {target}");

// --------------------------------------------------------------- package list

var listOutput = await ListPackagesAsync(target);
if (listOutput is null)
{
    return 1;
}

var projects = new List<ProjectInfo>();
var references = new Dictionary<(string Framework, string Package), string>();

using (var doc = JsonDocument.Parse(listOutput))
{
    foreach (var project in doc.RootElement.GetProperty("projects").EnumerateArray())
    {
        var frameworks = new List<string>();

        foreach (var framework in project.GetProperty("frameworks").EnumerateArray())
        {
            var name = framework.GetProperty("framework").GetString()!;
            frameworks.Add(name);

            // Omitted entirely for projects without package references.
            if (!framework.TryGetProperty("topLevelPackages", out var packages))
            {
                continue;
            }

            foreach (var package in packages.EnumerateArray())
            {
                var id = package.GetProperty("id").GetString()!;
                var version = package.GetProperty("requestedVersion").GetString() ?? string.Empty;
                if (version.Length == 0 || version.Contains('[') || version.Contains('*'))
                {
                    continue; // no explicit version, or a range/floating version
                }

                // Unique by target framework + package name, ignoring version;
                // when projects disagree, the newest requested version decides
                // which track (stable or prerelease) to search.
                var key = (name, id);
                if (!references.TryGetValue(key, out var current)
                    || VersionComparer.Instance.Compare(version, current) > 0)
                {
                    references[key] = version;
                }
            }
        }

        projects.Add(new ProjectInfo(project.GetProperty("path").GetString()!, frameworks));
    }
}

// ------------------------------------------------ latest compatible versions

Console.WriteLine($"Checking the NuGet API for the latest compatible versions of {references.Count} package(s)...");

var latest = new ConcurrentDictionary<(string Framework, string Package), string?>();
await Parallel.ForEachAsync(references, new ParallelOptions { MaxDegreeOfParallelism = 8 },
    async (reference, cancellationToken) =>
    {
        latest[reference.Key] = await NuGetApi.BestSupportedAsync(
            reference.Key.Package, reference.Value, [reference.Key.Framework], cancellationToken);
    });

// ------------------------------------------------------------------ patching

var referenceTag = new Regex(@"<(PackageReference|Update)\b[^>]*?/?>", RegexOptions.Singleline);
var includeAttribute = new Regex(@"\bInclude=""([^""]+)""");
var versionAttribute = new Regex(@"\bVersion=""([^""]+)""");

var totalChanges = 0;

foreach (var project in projects)
{
    var raw = File.ReadAllBytes(project.Path);
    var hasBom = raw.Length >= 3 && raw[0] == 0xEF && raw[1] == 0xBB && raw[2] == 0xBF;
    var text = Encoding.UTF8.GetString(raw, hasBom ? 3 : 0, raw.Length - (hasBom ? 3 : 0));
    var changes = new List<(string Package, string From, string To)>();

    var patched = referenceTag.Replace(text, match =>
    {
        var tag = match.Value;
        var id = includeAttribute.Match(tag);
        var version = versionAttribute.Match(tag);
        if (!id.Success || !version.Success)
        {
            return tag; // no version here (e.g. centrally managed) -- leave alone
        }

        var packageId = id.Groups[1].Value;
        var current = version.Groups[1].Value;
        if (current.Contains('[') || current.Contains('*'))
        {
            return tag; // version range or floating version
        }

        string? best;
        if (project.Frameworks.Count == 1)
        {
            latest.TryGetValue((project.Frameworks[0], packageId), out best);
        }
        else
        {
            best = NuGetApi.BestSupportedAsync(packageId, current, project.Frameworks).GetAwaiter().GetResult();
        }

        if (best is null)
        {
            Console.Error.WriteLine($"  warning: no version of {packageId} supports " +
                $"{string.Join(", ", project.Frameworks)}; keeping {current}");
            return tag;
        }
        if (best == current)
        {
            return tag;
        }

        changes.Add((packageId, current, best));
        return tag.Replace(version.Value, $"Version=\"{best}\"");
    });

    if (changes.Count == 0)
    {
        continue;
    }

    var updated = Encoding.UTF8.GetBytes(patched);
    if (hasBom)
    {
        var withBom = new byte[updated.Length + 3];
        withBom[0] = 0xEF;
        withBom[1] = 0xBB;
        withBom[2] = 0xBF;
        updated.CopyTo(withBom, 3);
        updated = withBom;
    }
    File.WriteAllBytes(project.Path, updated);

    foreach (var (packageId, from, to) in changes)
    {
        Console.WriteLine($"  {project.Path}: {packageId} {from} -> {to}" +
            $" (newest supporting {string.Join(", ", project.Frameworks)})");
    }
    totalChanges += changes.Count;
}

if (totalChanges > 0)
{
    Console.WriteLine($"\nPinned {totalChanges} package reference(s) to versions supporting the project target framework(s)");
}
else
{
    Console.WriteLine("All package references support the project target framework(s)");
}

return 0;

// ------------------------------------------------------------ local functions

async Task<string?> ListPackagesAsync(string projectPath)
{
    var startInfo = new ProcessStartInfo("dotnet");
    startInfo.ArgumentList.Add("package");
    startInfo.ArgumentList.Add("list");
    startInfo.ArgumentList.Add("--project");
    startInfo.ArgumentList.Add(projectPath);
    startInfo.ArgumentList.Add("--format");
    startInfo.ArgumentList.Add("json");
    startInfo.RedirectStandardOutput = true;
    startInfo.RedirectStandardError = true;

    using var process = Process.Start(startInfo)!;
    var standardOutput = process.StandardOutput.ReadToEndAsync();
    var standardError = process.StandardError.ReadToEndAsync();
    await process.WaitForExitAsync();

    if (process.ExitCode != 0)
    {
        Console.Error.WriteLine($"dotnet package list failed with exit code {process.ExitCode}:");
        Console.Error.WriteLine(await standardError);
        return null;
    }

    return await standardOutput;
}

// --------------------------------------------------------------------- types

record ProjectInfo(string Path, IReadOnlyList<string> Frameworks);

sealed class VersionComparer : IComparer<string>
{
    public static readonly VersionComparer Instance = new();

    public int Compare(string? x, string? y)
    {
        if (x is null || y is null)
        {
            return x is null ? (y is null ? 0 : -1) : 1;
        }

        var (xRelease, xPrerelease) = SplitVersion(x);
        var (yRelease, yPrerelease) = SplitVersion(y);

        var releaseLength = Math.Max(xRelease.Length, yRelease.Length);
        for (var i = 0; i < releaseLength; i++)
        {
            var xPart = i < xRelease.Length ? xRelease[i] : 0;
            var yPart = i < yRelease.Length ? yRelease[i] : 0;
            if (xPart != yPart)
            {
                return xPart.CompareTo(yPart);
            }
        }

        // A release sorts above any prerelease of the same version.
        if (xPrerelease is null)
        {
            return yPrerelease is null ? 0 : 1;
        }
        if (yPrerelease is null)
        {
            return -1;
        }

        var segmentLength = Math.Max(xPrerelease.Length, yPrerelease.Length);
        for (var i = 0; i < segmentLength; i++)
        {
            if (i >= xPrerelease.Length)
            {
                return -1;
            }
            if (i >= yPrerelease.Length)
            {
                return 1;
            }
            var comparison = CompareSegment(xPrerelease[i], yPrerelease[i]);
            if (comparison != 0)
            {
                return comparison;
            }
        }

        return 0;
    }

    static (long[] Release, (long Number, string Text)[]? Prerelease) SplitVersion(string version)
    {
        var dash = version.IndexOf('-');
        var release = (dash < 0 ? version : version[..dash])
            .Split('.')
            .Select(part => long.TryParse(part, out var number) ? number : 0)
            .ToArray();

        (long Number, string Text)[]? prerelease = null;
        if (dash >= 0)
        {
            prerelease = version[(dash + 1)..]
                .Split('.')
                .Select(part => long.TryParse(part, out var number)
                    ? (number, string.Empty) // numeric segments sort above alphanumeric ones
                    : (0L, part))
                .ToArray();
        }

        return (release, prerelease);
    }

    static int CompareSegment((long Number, string Text) x, (long Number, string Text) y)
    {
        if (x.Text.Length == 0 && y.Text.Length == 0)
        {
            return x.Number.CompareTo(y.Number);
        }
        if (x.Text.Length == 0)
        {
            return 1;
        }
        if (y.Text.Length == 0)
        {
            return -1;
        }
        return string.Compare(x.Text, y.Text, StringComparison.Ordinal);
    }
}

static class NuGetApi
{
    const string FlatContainer = "https://api.nuget.org/v3-flatcontainer";
    const string PackageV2 = "https://www.nuget.org/api/v2/package";

    static readonly HttpClient Http = new() { Timeout = TimeSpan.FromMinutes(2) };

    static readonly ConcurrentDictionary<string, List<string>> Versions = new(StringComparer.Ordinal);
    static readonly ConcurrentDictionary<(string Id, string Version), List<string>> TargetFrameworks = new();

    static readonly Regex GroupTfm = new("group targetFramework=\"([^\"]+)\"");
    static readonly Regex Tfm = new(@"^(net|netcoreapp|netstandard|netframework)(\d+)(?:\.(\d+))?(?:[-+](.*))?$");

    /// <summary>
    /// Finds the newest version of a package that supports every given target
    /// framework, keeping prerelease references on the prerelease track and
    /// stable references on the stable track.
    /// </summary>
    public static async Task<string?> BestSupportedAsync(
        string packageId, string current, IReadOnlyList<string> targetFrameworks,
        CancellationToken cancellationToken = default)
    {
        var versions = await GetVersionsAsync(packageId, cancellationToken);

        var onPrerelease = current.Contains('-');
        foreach (var prerelease in new[] { onPrerelease, !onPrerelease })
        {
            var candidates = versions
                .Where(version => version.Contains('-') == prerelease)
                .OrderByDescending(version => version, VersionComparer.Instance);

            foreach (var version in candidates)
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    var packageTfms = await GetTargetFrameworksAsync(packageId, version, cancellationToken);
                    if (targetFrameworks.All(tfm => SupportsTfm(packageTfms, tfm)))
                    {
                        return version;
                    }
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    Console.Error.WriteLine($"  warning: could not check {packageId} {version}: {ex.Message}");
                }
            }
        }

        return null;
    }

    static async Task<List<string>> GetVersionsAsync(string packageId, CancellationToken cancellationToken)
    {
        var key = packageId.ToLowerInvariant();
        if (Versions.TryGetValue(key, out var cached))
        {
            return cached;
        }

        var json = await FetchAsync($"{FlatContainer}/{key}/index.json", cancellationToken);
        using var doc = JsonDocument.Parse(json);
        var versions = doc.RootElement.GetProperty("versions")
            .EnumerateArray()
            .Select(element => element.GetString()!)
            .ToList();
        Versions[key] = versions;
        return versions;
    }

    static async Task<List<string>> GetTargetFrameworksAsync(
        string packageId, string version, CancellationToken cancellationToken)
    {
        var key = (packageId.ToLowerInvariant(), version);
        if (TargetFrameworks.TryGetValue(key, out var cached))
        {
            return cached;
        }

        var lower = key.Item1;
        var nuspec = Encoding.UTF8.GetString(await FetchAsync(
            $"{FlatContainer}/{lower}/{version.ToLowerInvariant()}/{lower}.nuspec", cancellationToken));
        var tfms = GroupTfm.Matches(nuspec).Select(match => match.Groups[1].Value).ToList();

        if (tfms.Count == 0)
        {
            // No dependency groups to inspect; fall back to the lib/ folders
            // inside the package itself.
            using var package = new ZipArchive(
                new MemoryStream(await FetchAsync($"{PackageV2}/{packageId}/{version}", cancellationToken)));
            tfms = package.Entries
                .Select(entry => entry.FullName)
                .Where(name => name.StartsWith("lib/"))
                .Select(name => name.Split('/')[1])
                .Where(name => name.Length > 0)
                .Distinct()
                .ToList();
        }

        TargetFrameworks[key] = tfms;
        return tfms;
    }

    static async Task<byte[]> FetchAsync(string url, CancellationToken cancellationToken)
    {
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                using var response = await Http.GetAsync(url, cancellationToken);
                response.EnsureSuccessStatusCode();
                using var buffer = new MemoryStream();
                await response.Content.CopyToAsync(buffer, cancellationToken);
                return buffer.ToArray();
            }
            catch when (attempt < 2)
            {
                // Retry transient failures before giving up.
            }
        }
    }

    /// <summary>Normalizes a target framework moniker to its short, lowercase form.</summary>
    static string CanonTfm(string tfm)
    {
        var normalized = tfm.Trim().ToLowerInvariant();
        var comma = normalized.IndexOf(',');
        if (comma < 0)
        {
            return normalized.TrimStart('.');
        }

        // Long form, e.g. ".netcoreapp,version=v10.0"
        var family = normalized[..comma].TrimStart('.');
        var version = normalized[(comma + 1)..].Trim();
        if (version.StartsWith("version="))
        {
            version = version["version=".Length..];
        }
        version = version.TrimStart('v');

        return family switch
        {
            "netcoreapp" => "net" + version, // .NETCoreApp is the unified netX.Y platform
            "netframework" => "net" + string.Concat(
                version.Split('.').Where(part => part.Length > 0 && part.All(char.IsDigit))),
            _ => family + version,
        };
    }

    /// <summary>True if a package with any of the given TFMs can be restored for the project TFM.</summary>
    static bool SupportsTfm(List<string> packageTfms, string projectTfm)
    {
        var project = Tfm.Match(CanonTfm(projectTfm));
        if (!project.Success)
        {
            return false;
        }

        var projectKind = project.Groups[1].Value;
        var projectMajor = int.Parse(project.Groups[2].Value);
        var projectMinor = project.Groups[3].Success ? int.Parse(project.Groups[3].Value) : 0;
        var projectPlatform = project.Groups[4].Success ? project.Groups[4].Value : null;

        foreach (var raw in packageTfms)
        {
            var match = Tfm.Match(CanonTfm(raw));
            if (!match.Success)
            {
                continue;
            }

            var kind = match.Groups[1].Value;
            var major = int.Parse(match.Groups[2].Value);
            var minor = match.Groups[3].Success ? int.Parse(match.Groups[3].Value) : 0;
            var platform = match.Groups[4].Success ? match.Groups[4].Value : null;

            if (kind == "netstandard")
            {
                return true; // any netstandard asset works on modern .NET
            }
            if (kind == "netcoreapp")
            {
                if (projectKind is "net" or "netcoreapp")
                {
                    return true; // net5+ consumes netcoreapp assets
                }
            }
            else if (kind == "netframework")
            {
                if (projectKind == "netframework" && IsAtOrBefore(major, minor, projectMajor, projectMinor))
                {
                    return true;
                }
            }
            else // netX.Y (also covers the net4xx shorthand)
            {
                if ((platform ?? string.Empty) == (projectPlatform ?? string.Empty)
                    && IsAtOrBefore(major, minor, projectMajor, projectMinor))
                {
                    return true; // this TFM or any lower one falls back to it
                }
            }
        }

        return false;
    }

    // True when (major, minor) is at or before (otherMajor, otherMinor).
    static bool IsAtOrBefore(int major, int minor, int otherMajor, int otherMinor)
        => major < otherMajor || (major == otherMajor && minor <= otherMinor);
}