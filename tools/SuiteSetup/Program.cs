using System.Diagnostics;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Win32;

namespace MayBi.SuiteSetup;

internal static class Program
{
    internal const string FilesVersion = "4.3.5.11";
    private const string RegistryPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\MayBi";
    private const string PackageName = "MayFiles-4.3.5.11-x64.msix";
    private const string DependencyName = "Microsoft.WindowsAppRuntime.2-x64.msix";
    private const string CertificateName = "MayFiles-local-signing.cer";
    private const string ApplicationName = "MayBi-win-x64-Setup.exe";

    [STAThread]
    private static int Main(string[] args)
    {
        if (args is ["--verify-only", string report])
        {
            try
            {
                using var bundle = new VerifiedBundle();
                using var output = new FileStream(report, FileMode.CreateNew);
                JsonSerializer.Serialize(output, bundle.Manifest, new JsonSerializerOptions { WriteIndented = true });
                return 0;
            }
            catch (Exception error)
            {
                Console.Error.WriteLine(error.Message);
                return 1;
            }
        }

        if (args.Length != 0) return 2;
        ApplicationConfiguration.Initialize();
        if (RuntimeInformation.OSArchitecture != Architecture.X64 || !OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000))
        {
            MessageBox.Show("Этот установщик рассчитан на Windows 11 x64.", "MayBi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 1;
        }

        string suggested = InstalledPath() ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "MayBi");
        using var form = new Form
        {
            Text = "Установка MayBi",
            StartPosition = FormStartPosition.CenterScreen,
            AutoScaleMode = AutoScaleMode.Dpi,
            ClientSize = new Size(570, 365),
            MinimumSize = new Size(540, 395),
            Font = new Font("Segoe UI", 10)
        };
        using var icon = Icon.ExtractAssociatedIcon(Environment.ProcessPath!);
        if (icon != null) form.Icon = icon;
        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, Padding = new Padding(24, 18, 24, 18),
            ColumnCount = 2, RowCount = 9
        };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        for (int i = 0; i < panel.RowCount; i++)
            panel.RowStyles.Add(new RowStyle(i == 6 ? SizeType.Percent : SizeType.AutoSize, i == 6 ? 100 : 0));
        form.Controls.Add(panel);

        var title = new Label
        {
            Text = "MayBi", AutoSize = true,
            Font = new Font(form.Font.FontFamily, 23, FontStyle.Bold)
        };
        AddWide(title, 0);
        var subtitle = new Label
        {
            Text = "MayBi, MayFiles и движок живых сцен · Windows 11 x64",
            AutoSize = true, Margin = new Padding(3, 0, 3, 13)
        };
        AddWide(subtitle, 1);
        AddWide(new Label { Text = "Папка MayBi", AutoSize = true }, 2);

        var path = new TextBox { Text = suggested, Dock = DockStyle.Fill, AccessibleName = "Папка MayBi" };
        panel.Controls.Add(path, 0, 3);
        var browse = new Button { Text = "Обзор…", AutoSize = true };
        browse.Click += (_, _) =>
        {
            using var picker = new FolderBrowserDialog { Description = "Выберите папку для установки MayBi" };
            if (picker.ShowDialog(form) != DialogResult.OK) return;
            path.Text = Path.GetFileName(Path.TrimEndingDirectorySeparator(picker.SelectedPath))
                .Equals("MayBi", StringComparison.OrdinalIgnoreCase) ? picker.SelectedPath : Path.Combine(picker.SelectedPath, "MayBi");
        };
        panel.Controls.Add(browse, 1, 3);

        AddWide(new Label
        {
            Text = $"MayFiles {FilesVersion} входит в комплект.\nВыбрать Проводник можно в настройках MayBi.",
            AutoSize = true,
            Margin = new Padding(3, 12, 3, 3)
        }, 4);
        var launch = new CheckBox { Text = "Запустить MayBi после установки", Checked = true, AutoSize = true };
        AddWide(launch, 5);
        var status = new Label
        {
            Text = "Закройте запущенный MayBi перед обновлением.",
            Dock = DockStyle.Fill, Padding = new Padding(0, 8, 0, 0)
        };
        AddWide(status, 6);
        var certificate = new LinkLabel
        {
            Text = "Сертификат пакета MayFiles", AutoSize = true,
            Margin = new Padding(3, 8, 3, 5)
        };
        AddWide(certificate, 7);
        var install = new Button { Text = "Установить", AutoSize = true };
        panel.Controls.Add(install, 1, 8);
        form.AcceptButton = install;
        bool installing = false;
        form.FormClosing += (_, eventArgs) => eventArgs.Cancel = installing;
        using var certificateFolder = new TemporaryFolder();
        certificate.LinkClicked += (_, _) =>
        {
            try
            {
                string cert = Path.Combine(certificateFolder.Path, CertificateName);
                if (!File.Exists(cert))
                {
                    using var archive = VerifiedBundle.OpenArchive();
                    (archive.GetEntry(CertificateName) ?? throw new IOException("Сертификат отсутствует в установщике."))
                        .ExtractToFile(cert);
                }
                Process.Start(new ProcessStartInfo(cert) { UseShellExecute = true })?.Dispose();
            }
            catch (Exception error) { status.Text = error.Message; }
        };
        install.Click += async (_, _) =>
        {
            installing = true;
            install.Enabled = browse.Enabled = path.Enabled = launch.Enabled = false;
            try
            {
                string destination = ValidateTarget(path.Text);
                bool launchMayBi = launch.Checked;
                CheckRunningMayBi(destination);
                status.Text = "Проверка файлов установщика…";
                using var bundle = await Task.Run(() => new VerifiedBundle());
                status.Text = "Установка MayFiles…";
                await InstallFilesAsync(bundle.Path, Path.GetPathRoot(destination)!);
                status.Text = "Установка MayBi и движка сцен…";
                string setup = Path.Combine(bundle.Path, ApplicationName);
                var args = new[] { "--install", "--silent", "--install-dir", destination,
                    "--scene-host-dir", Path.Combine(bundle.Path, "SceneHost") };
                var result = await RunAsync(setup, args);
                if (result.Code != 0)
                {
                    string errorFile = Path.Combine(bundle.Path, "install-error.txt");
                    string detail = File.Exists(errorFile) ? File.ReadLines(errorFile).FirstOrDefault() ?? "" : result.Error;
                    throw new IOException("Не удалось установить MayBi. " + detail);
                }
                string app = Path.Combine(destination, "MayBi.exe");
                if (!File.Exists(app) || !string.Equals(destination, InstalledPath(), StringComparison.OrdinalIgnoreCase))
                    throw new IOException("Windows не подтвердила установку MayBi в выбранную папку.");
                if (launchMayBi) Process.Start(new ProcessStartInfo(app) { WorkingDirectory = destination, UseShellExecute = true })?.Dispose();
                installing = false;
                form.Close();
            }
            catch (Exception error)
            {
                status.Text = error.Message;
                installing = false;
                install.Enabled = browse.Enabled = path.Enabled = launch.Enabled = true;
            }
        };
        Application.Run(form);
        return 0;

        void AddWide(Control control, int row)
        {
            panel.Controls.Add(control, 0, row);
            panel.SetColumnSpan(control, 2);
        }
    }

    private static string? InstalledPath()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RegistryPath);
        return key?.GetValue("InstallLocation") as string;
    }

    private static string ValidateTarget(string target)
    {
        target = target.Trim();
        if (!Path.IsPathFullyQualified(target) || target.StartsWith(@"\\", StringComparison.Ordinal))
            throw new IOException("Выберите папку MayBi на локальном диске.");
        var full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(target));
        if (!Path.GetFileName(full).Equals("MayBi", StringComparison.OrdinalIgnoreCase))
            throw new IOException("Выберите отдельную папку с именем MayBi.");
        for (var part = new DirectoryInfo(full); part != null; part = part.Parent)
            if (part.Exists && part.Attributes.HasFlag(FileAttributes.ReparsePoint))
                throw new IOException("Папка установки должна быть вне системных ссылок и точек подключения.");
        if (full.Equals(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MayBi"), StringComparison.OrdinalIgnoreCase))
            throw new IOException("Выберите папку установки отдельно от папки пользовательских данных MayBi.");
        return full;
    }

    private static void CheckRunningMayBi(string target)
    {
        foreach (var process in Process.GetProcessesByName("MayBi"))
        {
            using (process)
            {
                string? path;
                try { path = process.MainModule?.FileName; }
                catch (System.ComponentModel.Win32Exception) { continue; }
                if (path != null && (path.Equals(Path.Combine(target, "MayBi.exe"), StringComparison.OrdinalIgnoreCase) ||
                    path.Equals(Path.Combine(InstalledPath() ?? target, "MayBi.exe"), StringComparison.OrdinalIgnoreCase)))
                    throw new IOException("Закройте MayBi из системного трея и снова нажмите «Установить».");
            }
        }
    }

    private static async Task InstallFilesAsync(string payload, string drive)
    {
        const string script = """
            $ErrorActionPreference = 'Stop'
            $present = Get-AppxPackage -Name MayFiles |
                Where-Object { $_.PackageFamilyName -eq 'MayFiles_z493hc8057kee' -and $_.Version -ge [version]'4.3.5.11' } |
                Select-Object -First 1
            if ($present) { exit 0 }
            $options = @{Path=$env:MAYBI_SUITE_MSIX}
            $runtime = Get-AppxPackage -Name Microsoft.WindowsAppRuntime.2 |
                Where-Object { $_.Architecture -eq 'X64' -and $_.Version -ge [version]'2.7.0.0' } | Select-Object -First 1
            if (!$runtime) { $options.DependencyPath=@($env:MAYBI_SUITE_RUNTIME) }
            $volume = Get-AppxVolume | Where-Object {
                $_.PackageStorePath -and !$_.IsOffline -and [IO.Path]::GetPathRoot($_.PackageStorePath) -ieq $env:MAYBI_SUITE_DRIVE
            } | Select-Object -First 1
            if ($volume) { $options.Volume = $volume }
            Add-AppxPackage @options
            if (!(Get-AppxPackage -Name MayFiles | Where-Object {
                $_.PackageFamilyName -eq 'MayFiles_z493hc8057kee' -and $_.Version -ge [version]'4.3.5.11'
            })) { throw 'Windows не зарегистрировала пакет MayFiles.' }
            """;
        var environment = new Dictionary<string, string>
        {
            ["MAYBI_SUITE_MSIX"] = Path.Combine(payload, PackageName),
            ["MAYBI_SUITE_RUNTIME"] = Path.Combine(payload, DependencyName),
            ["MAYBI_SUITE_DRIVE"] = drive
        };
        string encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(script));
        string powershell = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe");
        var result = await RunAsync(powershell, ["-NoProfile", "-NonInteractive", "-EncodedCommand", encoded], environment);
        if (result.Code != 0)
            throw new IOException("Не удалось установить MayFiles. " +
                (result.Error.Contains("0x800B0109", StringComparison.OrdinalIgnoreCase)
                    ? "Windows не доверяет подписи пакета. Сертификат доступен по ссылке ниже."
                    : result.Error.Trim()));
    }

    private static async Task<(int Code, string Error)> RunAsync(string executable, string[] arguments,
        Dictionary<string, string>? environment = null)
    {
        var start = new ProcessStartInfo(executable)
        {
            UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardError = true, RedirectStandardOutput = true
        };
        foreach (string argument in arguments) start.ArgumentList.Add(argument);
        if (environment != null)
            foreach (var entry in environment) start.Environment[entry.Key] = entry.Value;
        using var process = Process.Start(start) ?? throw new IOException("Не удалось запустить компонент установки.");
        var error = process.StandardError.ReadToEndAsync();
        var output = process.StandardOutput.ReadToEndAsync();
        await process.WaitForExitAsync();
        await output;
        return (process.ExitCode, await error);
    }

    internal sealed class VerifiedBundle : IDisposable
    {
        private readonly TemporaryFolder folder = new();
        internal string Path => folder.Path;
        internal Dictionary<string, string> Manifest { get; }

        internal VerifiedBundle()
        {
            try
            {
                using var archive = OpenArchive();
                using var manifest = (archive.GetEntry("payload-manifest.json") ?? throw new IOException("Нет описания пакета.")).Open();
                Manifest = JsonSerializer.Deserialize<Dictionary<string, string>>(manifest) ??
                    throw new IOException("Повреждено описание пакета.");
                archive.ExtractToDirectory(Path);
                foreach (var (relative, expected) in Manifest)
                {
                    string file = System.IO.Path.GetFullPath(System.IO.Path.Combine(Path, relative));
                    if (!file.StartsWith(Path + System.IO.Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                        throw new IOException("Недопустимый путь в пакете.");
                    using var stream = File.OpenRead(file);
                    if (!Convert.ToHexString(SHA256.HashData(stream)).Equals(expected, StringComparison.OrdinalIgnoreCase))
                        throw new IOException("Контрольная сумма не совпадает: " + relative);
                }
                foreach (var required in new[] { ApplicationName, PackageName, DependencyName, CertificateName, "SceneHost/MayBi.SceneHost.exe" })
                    if (!Manifest.ContainsKey(required)) throw new IOException("В пакете нет компонента " + required);
            }
            catch { folder.Dispose(); throw; }
        }

        internal static ZipArchive OpenArchive() => new(
            Assembly.GetExecutingAssembly().GetManifestResourceStream("MayBi.SuitePayload.zip") ??
                throw new IOException("В установщике отсутствуют компоненты MayBi."), ZipArchiveMode.Read);

        public void Dispose() => folder.Dispose();
    }

    private sealed class TemporaryFolder : IDisposable
    {
        private readonly DirectoryInfo directory = Directory.CreateTempSubdirectory("MayBi-Suite-");
        internal string Path => directory.FullName;
        public void Dispose()
        {
            try
            {
                string temp = System.IO.Path.TrimEndingDirectorySeparator(System.IO.Path.GetTempPath());
                if (string.Equals(directory.Parent?.FullName, temp, StringComparison.OrdinalIgnoreCase) &&
                    directory.Name.StartsWith("MayBi-Suite-", StringComparison.Ordinal) &&
                    !directory.Attributes.HasFlag(FileAttributes.ReparsePoint))
                    directory.Delete(recursive: true);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
