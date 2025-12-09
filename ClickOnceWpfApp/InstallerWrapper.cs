// Program.cs - .NET 8 Console
// Purpose: Wrap ClickOnce activation, collect logs, and post to your server.
// Usage: see examples above.

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Diagnostics.Eventing.Reader;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;
using Newtonsoft.Json;

internal sealed class Options
{
    public string Source;          // .application URL or file
    public string SetupExe;        // path to setup.exe (VS bootstrapper)
    public string Endpoint = "";    // server endpoint to receive logs
    public bool EnableLogging;      // set HKCU ClickOnce log registry
    public string LogFile = "";     // where ClickOnce will write activation log
    public int TimeoutSeconds = 900;// how long to wait before timing out
    public bool Quiet;              // reduce console output
}

internal static class Program
{
    private static async Task<int> Main(string[] args)
    {
        var opt = Parse(args);
        if (!Validate(opt, out var err))
        {
            WriteLine(err, isError: true);
            PrintHelp();
            return 2;
        }

        try
        {
            if (opt.EnableLogging)
                EnsureClickOnceLogging(opt.LogFile, verbose: true); // HKCU registry per MS docs [1](https://learn.microsoft.com/en-us/visualstudio/deployment/how-to-set-a-custom-log-file-location-for-clickonce-deployment-errors?view=vs-2022)[2](https://learn.microsoft.com/en-us/visualstudio/deployment/how-to-specify-verbose-log-files-for-clickonce-deployments?view=vs-2022)

            // Track time window for event harvesting
            var startedUtc = DateTime.UtcNow;

            int exitCode;
            if (!string.IsNullOrWhiteSpace(opt.SetupExe))
            {
                exitCode = await LaunchSetupAsync(opt.SetupExe, opt.TimeoutSeconds, opt.Quiet);
            }
            else
            {
                exitCode = await LaunchApplicationAsync(opt.Source, opt.TimeoutSeconds, opt.Quiet);
            }

            // Let ClickOnce finish writing logs
            await Task.Delay(2000);

            var payload = BuildPayload(
                source: opt.Source ?? opt.SetupExe ?? "(none)",
                exitCode: exitCode,
                startedUtc: startedUtc,
                endedUtc: DateTime.UtcNow,
                activationLogTail: TryReadActivationLogTail(opt.LogFile, 64 * 1024),
                events: TryReadClickOnceOperationalEvents(startedUtc.AddMinutes(-1), DateTime.UtcNow.AddMinutes(1), 200)
            );

            // Post to server
            await PostAsync(opt.Endpoint, payload, opt.Quiet);

            if (!opt.Quiet)
                WriteLine($"Done. ExitCode={exitCode}. Report posted to {opt.Endpoint}");

            return exitCode; // propagate installer/activation result
        }
        catch (Exception ex)
        {
            WriteLine("Bootstrapper wrapper failed: " + ex, isError: true);
            return 1;
        }
    }

    // ---------- Activation/Install launchers ----------

    // Launch a .application (URL or file) via dfshim's ShOpenVerbApplication.
    // This avoids browser quirks and uses the official ClickOnce entrypoint. [3](https://learn.microsoft.com/en-us/visualstudio/deployment/clickonce-unmanaged-api-reference?view=vs-2022)
    private static async Task<int> LaunchApplicationAsync(string source, int timeoutSeconds, bool quiet)
    {
        if (!quiet) WriteLine($"Launching ClickOnce: {source}");

        string args = $"dfshim.dll,ShOpenVerbApplication \"{source}\"";
        var psi = new ProcessStartInfo
        {
            FileName = "rundll32.exe",
            Arguments = args,
            UseShellExecute = false,
            CreateNoWindow = quiet,
            WindowStyle = quiet ? ProcessWindowStyle.Hidden : ProcessWindowStyle.Normal
        };

        using (var proc = Process.Start(psi))
        {
            if (proc == null)
            {
                throw new Win32Exception("Failed to start ClickOnce via dfshim");
            }
            return await WaitForExitAsync(proc, timeoutSeconds);
        }
    }

    // Launch Visual Studio bootstrapper (setup.exe), wait and capture exit code.
    private static async Task<int> LaunchSetupAsync(string setupPath, int timeoutSeconds, bool quiet)
    {
        if (!File.Exists(setupPath))
            throw new FileNotFoundException("setup.exe not found", setupPath);

        if (!quiet) WriteLine($"Launching setup.exe: {setupPath}");

        var psi = new ProcessStartInfo
        {
            FileName = setupPath,
            UseShellExecute = false,
            RedirectStandardError = true,
            RedirectStandardOutput = true,
            CreateNoWindow = quiet,
            WindowStyle = quiet ? ProcessWindowStyle.Hidden : ProcessWindowStyle.Normal
        };

        using (var proc = Process.Start(psi))
        {
            if (proc == null)
            {
                throw new Win32Exception("Failed to start setup.exe");
            }
            
            if (!quiet)
            {
                _ = Task.Run(async () => { Console.Write(await proc.StandardOutput.ReadToEndAsync()); });
                _ = Task.Run(async () => { Console.Error.Write(await proc.StandardError.ReadToEndAsync()); });
            }

            return await WaitForExitAsync(proc, timeoutSeconds);
        }
    }

    private static async Task<int> WaitForExitAsync(Process proc, int timeoutSeconds)
    {
        using (var cts = new CancellationTokenSource(TimeSpan.FromSeconds(timeoutSeconds)))
        {
            try
            {
                while (!proc.HasExited)
                {
                    await Task.Delay(250, cts.Token);
                }
                return proc.ExitCode;
            }
            catch (TaskCanceledException)
            {
                try { proc.Kill(); } catch { }
                return -1; // timeout
            }
        }
    }

    // ---------- Logging & telemetry ----------

    // Per MS Learn: set HKCU ClickOnce logging location + verbosity. [1](https://learn.microsoft.com/en-us/visualstudio/deployment/how-to-set-a-custom-log-file-location-for-clickonce-deployment-errors?view=vs-2022)[2](https://learn.microsoft.com/en-us/visualstudio/deployment/how-to-specify-verbose-log-files-for-clickonce-deployments?view=vs-2022)
    private static void EnsureClickOnceLogging(string logFilePath, bool verbose)
    {
        var keyPath = @"Software\Classes\Software\Microsoft\Windows\CurrentVersion\Deployment";
        using (var key = Registry.CurrentUser.CreateSubKey(keyPath, writable: true))
        { 
            key.SetValue("LogFilePath", logFilePath, RegistryValueKind.String);
            if (verbose) key.SetValue("LogVerbosityLevel", "1", RegistryValueKind.String);
        }
    }

    private static string TryReadActivationLogTail(string path, int maxBytes)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(path)) return null;
            var fi = new FileInfo(path);
            if (!fi.Exists) return null;

            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                if (fs.Length <= maxBytes)
                {
                    using (var sr = new StreamReader(fs, Encoding.UTF8, true))
                        return sr.ReadToEnd();
                }
                else
                {
                    fs.Seek(-maxBytes, SeekOrigin.End);
                    using (var sr = new StreamReader(fs, Encoding.UTF8, true))
                        return $"[tail {maxBytes} bytes]\n" + sr.ReadToEnd();
                }
            }
        }
        catch
        {
            return null;
        }
    }

    // Harvest recent ClickOnce Operational events for richer diagnostics.
    // Channel: Microsoft-Windows-ClickOnce/Operational
    private static List<Dictionary<string, object>> TryReadClickOnceOperationalEvents(DateTime startUtc, DateTime endUtc, int max)
    {
        var list = new List<Dictionary<string, object>>();
        try
        {
            var q = new EventLogQuery("Microsoft-Windows-ClickOnce/Operational", PathType.LogName,
                $"*[System[TimeCreated[@SystemTime>='{startUtc:o}' and @SystemTime<='{endUtc:o}']]]");

            using (var reader = new EventLogReader(q))
            {
                for (EventRecord rec = reader.ReadEvent(); rec != null && list.Count < max; rec = reader.ReadEvent())
                {
                    using (rec)
                    {
                        list.Add(new Dictionary<string, object>
                        {
                            ["Id"] = rec.Id,
                            ["Level"] = rec.Level,
                            ["TimeCreated"] = rec.TimeCreated?.ToUniversalTime().ToString("o"),
                            ["Provider"] = rec.ProviderName ?? "",
                            ["Task"] = rec.Task,
                            ["Opcode"] = rec.Opcode,
                            ["Keywords"] = rec.KeywordsDisplayNames,
                            ["FormatDescription"] = rec.FormatDescription() ?? ""
                        });
                    }
                }
            }
        }
        catch
        {
            // Channel may not exist on some systems; ignore.
        }
        return list;
    }

    private static object BuildPayload(
        string source, int exitCode, DateTime startedUtc, DateTime endedUtc,
        string activationLogTail, List<Dictionary<string, object>> events)
    {
        return new
        {
            Meta = new
            {
                Source = source,
                ExitCode = exitCode,
                StartedUtc = startedUtc,
                EndedUtc = endedUtc,
                Machine = Environment.MachineName,
                User = Environment.UserName,
                IsElevated = new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator),
                OS = Environment.OSVersion.ToString()
            },
            ClickOnce = new
            {
                ActivationLogTail = activationLogTail,
                OperationalEvents = events
            }
        };
    }

    private static async Task PostAsync(string endpoint, object payload, bool quiet)
    {
        using (var http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) })
        {
            http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            var json = SerializeDto(payload);
            using (var content = new StringContent(json, Encoding.UTF8, "application/json"))
            {
                var resp = await http.PostAsync(endpoint, content);
                resp.EnsureSuccessStatusCode();
            }
            if (!quiet)
                WriteLine($"Posted {json.Length:n0} bytes to {endpoint}");
        }
    }

    static string SerializeDto(object dto)
    {
        if (dto == null)
            return string.Empty;
        StringBuilder stringBuilder = new StringBuilder();
        using (var stringWriter = new StringWriter(stringBuilder))
        {
            new JsonSerializer().Serialize(stringWriter, dto);
        }
        return stringBuilder.ToString();
    }

    // ---------- CLI parsing & help ----------

    private static Options Parse(string[] args)
    {
        var o = new Options();
        for (int i = 0; i < args.Length; i++)
        {
            string a = args[i];
            string Next() => ++i < args.Length ? args[i] : throw new ArgumentException($"Missing value for {a}");

            switch (a.ToLowerInvariant())
            {
                case "--source": o.Source = Next(); break;       // .application URL or file
                case "--setup": o.SetupExe = Next(); break;      // path to setup.exe
                case "--endpoint": o.Endpoint = Next(); break;   // server endpoint (required)
                case "--enable-logging": o.EnableLogging = true; break;
                case "--logfile": o.LogFile = Next(); break;
                case "--timeout": o.TimeoutSeconds = int.Parse(Next()); break;
                case "--quiet": o.Quiet = true; break;
                case "-h":
                case "--help":
                    PrintHelp();
                    Environment.Exit(0);
                    break;
                default:
                    throw new ArgumentException($"Unknown argument: {a}");
            }
        }
        return o;
    }

    private static bool Validate(Options o, out string error)
    {
        if (string.IsNullOrWhiteSpace(o.Endpoint))
        {
            error = "--endpoint is required";
            return false;
        }
        if (string.IsNullOrWhiteSpace(o.Source) && string.IsNullOrWhiteSpace(o.SetupExe))
        {
            error = "Specify either --source <.application URL or file> OR --setup <setup.exe>";
            return false;
        }
        if (o.EnableLogging && string.IsNullOrWhiteSpace(o.LogFile))
        {
            error = "When --enable-logging is used, you must provide --logfile <path>";
            return false;
        }
        error = "";
        return true;
    }

    private static void PrintHelp()
    {
        Console.WriteLine(@"
ClickOnceBootstrapper - wrap ClickOnce activation and report failures.

Required:
  --endpoint <url>                  Server endpoint to receive JSON logs.

Choose one:
  --source <url-or-path.application>  Launch deployment manifest via dfshim.
  --setup  <path\to\setup.exe>        Launch Visual Studio prerequisite bootstrapper.

Options:
  --enable-logging                    Set HKCU ClickOnce LogFilePath + Verbose (1).
  --logfile <path>                    Activation log file path (with --enable-logging).
  --timeout <seconds>                 Wait time before kill/timeout (default 900).
  --quiet                             Minimal console output.
  --help                              Show help.

Examples:
  ClickOnceBootstrapper.exe --source ""https://example/app.application"" --endpoint ""https://server/log"" --enable-logging --logfile ""%USERPROFILE%\Documents\Logs\ClickOnce\activation.log"" --timeout 900
  ClickOnceBootstrapper.exe --setup ""C:\publish\setup.exe"" --endpoint ""https://server/log""
");
    }

    private static void WriteLine(string msg, bool isError = false)
    {
        var w = isError ? Console.Error : Console.Out;
        w.WriteLine($"[{DateTime.Now:HH:mm:ss}] {msg}");
    }
}
