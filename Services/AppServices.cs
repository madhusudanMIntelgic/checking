using System.Diagnostics;
using System.IO;
using System.Text.Json;
using DatasetPreparationTool.Models;

namespace DatasetPreparationTool.Services;

public static class AppPaths
{
    public static string AppRoot =>
        Path.GetDirectoryName(Environment.ProcessPath) ?? AppContext.BaseDirectory;

    public static string IconPath => Path.Combine(AppRoot, "assets", "app_icon.ico");

    public static string ScriptsRoot
    {
        get
        {
            var candidates = new[]
            {
                Path.Combine(AppRoot, "scripts"),
                AppRoot,
                Path.GetFullPath(Path.Combine(AppRoot, "..", "..", "..", "..")),
                Directory.GetCurrentDirectory(),
            };

            foreach (var root in candidates.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (File.Exists(Path.Combine(root, "dataset_runner.py")))
                {
                    return root;
                }
            }

            return Path.Combine(AppRoot, "scripts");
        }
    }

    public static string RunnerScript => Path.Combine(ScriptsRoot, "dataset_runner.py");

    public static string? FindPythonExecutable()
    {
        var candidates = new List<string>
        {
            Path.Combine(AppRoot, "python", "python.exe"),
            Path.Combine(AppRoot, "..", ".venv", "Scripts", "python.exe"),
            Path.GetFullPath(Path.Combine(AppRoot, "..", "..", "..", "..", ".venv", "Scripts", "python.exe")),
        };

        foreach (var candidate in candidates)
        {
            if (File.Exists(candidate))
            {
                return Path.GetFullPath(candidate);
            }
        }

        foreach (var name in new[] { "python", "python3", "py" })
        {
            var path = FindOnPath(name);
            if (path is not null)
            {
                return path;
            }
        }

        return null;
    }

    private static string? FindOnPath(string command)
    {
        var pathEnv = Environment.GetEnvironmentVariable("PATH");
        if (string.IsNullOrWhiteSpace(pathEnv))
        {
            return null;
        }

        var extensions = Environment.GetEnvironmentVariable("PATHEXT")?.Split(';') ?? [".exe", ".cmd", ".bat"];

        foreach (var folder in pathEnv.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            foreach (var ext in extensions)
            {
                var candidate = Path.Combine(folder.Trim(), command + ext);
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }
        }

        return null;
    }
}

public sealed class PythonDatasetService : IDisposable
{
    private Process? _process;
    private string? _cancelFile;
    private bool _completed;

    public event Action<int, int>? ProgressChanged;
    public event Action<string>? LogReceived;
    public event Action<bool>? Completed;
    public event Action<string>? Failed;

    public bool IsRunning => _process is { HasExited: false };

    public void Start(string sourceDir, string outputDir, string configJsonPath, string cancelFilePath)
    {
        if (IsRunning)
        {
            throw new InvalidOperationException("A dataset job is already running.");
        }

        var python = AppPaths.FindPythonExecutable()
            ?? throw new FileNotFoundException(
                "Python was not found. Install Python 3 and the packages in requirements.txt.");

        if (!File.Exists(AppPaths.RunnerScript))
        {
            throw new FileNotFoundException(
                $"Could not find dataset_runner.py at {AppPaths.RunnerScript}");
        }

        _cancelFile = cancelFilePath;
        if (File.Exists(_cancelFile))
        {
            File.Delete(_cancelFile);
        }

        var startInfo = new ProcessStartInfo
        {
            FileName = python,
            Arguments =
                $"\"{AppPaths.RunnerScript}\" " +
                $"--source \"{sourceDir}\" " +
                $"--output \"{outputDir}\" " +
                $"--config \"{configJsonPath}\" " +
                $"--cancel-file \"{cancelFilePath}\"",
            WorkingDirectory = AppPaths.ScriptsRoot,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            StandardOutputEncoding = System.Text.Encoding.UTF8,
            StandardErrorEncoding = System.Text.Encoding.UTF8,
        };

        _process = new Process { StartInfo = startInfo, EnableRaisingEvents = true };
        _process.OutputDataReceived += OnOutputDataReceived;
        _process.ErrorDataReceived += (_, args) =>
        {
            if (!string.IsNullOrWhiteSpace(args.Data))
            {
                LogReceived?.Invoke(args.Data);
            }
        };
        _process.Exited += OnProcessExited;

        if (!_process.Start())
        {
            throw new InvalidOperationException("Failed to start the Python dataset runner.");
        }

        _process.BeginOutputReadLine();
        _process.BeginErrorReadLine();
    }

    public void Cancel()
    {
        if (_cancelFile is not null)
        {
            File.WriteAllText(_cancelFile, "cancel");
        }
    }

    private void OnOutputDataReceived(object sender, DataReceivedEventArgs args)
    {
        if (string.IsNullOrWhiteSpace(args.Data))
        {
            return;
        }

        try
        {
            using var document = JsonDocument.Parse(args.Data);
            var root = document.RootElement;
            if (!root.TryGetProperty("type", out var typeElement))
            {
                LogReceived?.Invoke(args.Data);
                return;
            }

            switch (typeElement.GetString())
            {
                case "progress":
                    ProgressChanged?.Invoke(
                        root.GetProperty("done").GetInt32(),
                        root.GetProperty("total").GetInt32());
                    break;
                case "log":
                    LogReceived?.Invoke(root.GetProperty("message").GetString() ?? string.Empty);
                    break;
                case "error":
                    _completed = true;
                    Failed?.Invoke(root.GetProperty("message").GetString() ?? "Unknown error.");
                    break;
                case "done":
                    _completed = true;
                    Completed?.Invoke(root.GetProperty("success").GetBoolean());
                    break;
                default:
                    LogReceived?.Invoke(args.Data);
                    break;
            }
        }
        catch (JsonException)
        {
            LogReceived?.Invoke(args.Data);
        }
    }

    private void OnProcessExited(object? sender, EventArgs e)
    {
        if (_process is null || _completed)
        {
            return;
        }

        if (_process.ExitCode != 0)
        {
            Failed?.Invoke($"Python process exited with code {_process.ExitCode}.");
        }
    }

    public void Dispose()
    {
        if (_process is { HasExited: false })
        {
            try
            {
                _process.Kill(true);
            }
            catch
            {
                // Ignore shutdown errors.
            }
        }

        _process?.Dispose();
    }
}

public static class ConfigService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = null,
    };

    public static DatasetConfigRoot CreateDefault() => new();

    public static async Task SaveAsync(string path, DatasetConfigRoot config)
    {
        var json = JsonSerializer.Serialize(config, JsonOptions);
        await File.WriteAllTextAsync(path, json);
    }

    public static async Task<DatasetConfigRoot> LoadAsync(string path)
    {
        var json = await File.ReadAllTextAsync(path);
        return JsonSerializer.Deserialize<DatasetConfigRoot>(json, JsonOptions) ?? CreateDefault();
    }

    public static async Task<string> WriteTempConfigAsync(DatasetConfigRoot config)
    {
        var tempPath = Path.Combine(Path.GetTempPath(), $"dataset-config-{Guid.NewGuid():N}.json");
        var options = new JsonSerializerOptions
        {
            WriteIndented = false,
            PropertyNamingPolicy = null,
        };
        var json = JsonSerializer.Serialize(config, options);
        await File.WriteAllTextAsync(tempPath, json);
        return tempPath;
    }
}
