using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace ClikClok.Gui;

/// <summary>
/// Runs clikclok.exe with --json and hands each JSON line to the caller. The command line tool does all the TikTok
/// work; this window only collects the choices and shows the results.
/// </summary>
static class Cli
{
    /// <summary>clikclok.exe next to this program (the release zip), otherwise the one on PATH (the .NET tool).</summary>
    static string FileName =>
        Path.Combine(AppContext.BaseDirectory, "clikclok.exe") is var local && File.Exists(local) ? local : "clikclok";

    /// <summary>The first clikclok version with --json and creator-info.</summary>
    static readonly Version MinimumVersion = new(0, 2, 0);

    /// <summary>
    /// Null when a usable clikclok.exe is there, otherwise what the user should do about it. Checked once at start so
    /// an old .NET tool on PATH gives advice instead of "unknown option --json".
    /// </summary>
    public static async Task<string?> CheckInstallation()
    {
        const string install = "Download the latest ClikClok release (it has clikclok.exe next to clikclok-gui.exe) " +
                               "or update the command line tool with 'dotnet tool update -g ClikClok'.";
        using var process = new Process { StartInfo = StartInfo(["--version"]) };
        try
        {
            process.Start();
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return "ClikClok could not find clikclok.exe. " + install;
        }
        process.StandardInput.Close();
        var output = await process.StandardOutput.ReadToEndAsync();
        await process.WaitForExitAsync();
        // "0.2.0+commit hash"
        var text = output.Trim().Split('+', '-')[0];
        return Version.TryParse(text, out var version) && version >= MinimumVersion
            ? null
            : $"The installed clikclok ({(text.Length > 0 ? text : "unknown version")}) is older than this window needs " +
              $"({MinimumVersion.ToString(3)}). " + install;
    }

    /// <summary>Runs one command; <paramref name="onEvent"/> is called on the caller's thread for each JSON line.</summary>
    /// <exception cref="CliException">The command failed; the message is the tool's own error text.</exception>
    public static async Task<List<JsonElement>> Run(IEnumerable<string> args, Action<JsonElement>? onEvent = null,
        CancellationToken ct = default)
    {
        var start = StartInfo([.. args, "--json"]);
        using var process = new Process { StartInfo = start };
        try
        {
            process.Start();
        }
        catch (System.ComponentModel.Win32Exception)
        {
            throw new CliException("clikclok.exe was not found. Put it next to clikclok-gui.exe or install the " +
                                   "command line tool with 'dotnet tool install -g ClikClok'.");
        }
        return await Read(process, onEvent, ct);
    }

    static ProcessStartInfo StartInfo(IEnumerable<string> args)
    {
        var start = new ProcessStartInfo(FileName)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
            // Settings are found from the working directory upwards; the user profile gives the usual ones.
            WorkingDirectory = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        };
        foreach (var arg in args)
            start.ArgumentList.Add(arg);
        return start;
    }

    static async Task<List<JsonElement>> Read(Process process, Action<JsonElement>? onEvent, CancellationToken ct)
    {
        // No terminal: the tool asks nothing and fails on a missing setting instead.
        process.StandardInput.Close();

        var errorText = process.StandardError.ReadToEndAsync(CancellationToken.None);
        using var kill = ct.Register(() =>
        {
            try { process.Kill(entireProcessTree: true); } catch (InvalidOperationException) { }
        });

        var events = new List<JsonElement>();
        string? error = null;
        while (await process.StandardOutput.ReadLineAsync(CancellationToken.None) is { } line)
        {
            if (!line.StartsWith('{'))
                continue;
            JsonElement e;
            try
            {
                e = JsonDocument.Parse(line).RootElement;
            }
            catch (JsonException)
            {
                continue;
            }
            events.Add(e);
            if (e.Event() == "error")
                error = e.Str("message");
            else
                onEvent?.Invoke(e);
        }
        await process.WaitForExitAsync(CancellationToken.None);
        var stderr = (await errorText).Trim();
        ct.ThrowIfCancellationRequested();
        if (process.ExitCode != 0)
            throw new CliException(error ?? (stderr.Length > 0 ? stderr : $"clikclok ended with code {process.ExitCode}."));
        return events;
    }

    public static string Event(this JsonElement e) => e.Str("event") ?? "";

    public static string? Str(this JsonElement e, string name) =>
        e.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    public static bool Bool(this JsonElement e, string name) =>
        e.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.True;

    public static int Int(this JsonElement e, string name) =>
        e.TryGetProperty(name, out var value) && value.TryGetInt32(out var n) ? n : 0;
}

sealed class CliException(string message) : Exception(message);
