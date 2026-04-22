using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace CodexHistorySync
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            if (args.Length > 0 && string.Equals(args[0], "--self-test", StringComparison.OrdinalIgnoreCase))
            {
                return SelfTest.Run();
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
            return 0;
        }
    }

    internal sealed class MainForm : Form
    {
        private readonly TextBox codexHomeBox;
        private readonly TextBox backupDirBox;
        private readonly TextBox logBox;
        private readonly CheckBox includeSkillsBox;
        private readonly CheckBox includePluginsBox;
        private readonly CheckBox includeCachesBox;
        private readonly CheckBox includeConfigBox;

        public MainForm()
        {
            Text = "Codex 历史同步工具";
            StartPosition = FormStartPosition.CenterScreen;
            MinimumSize = new Size(760, 520);
            Size = new Size(860, 620);
            Font = new Font("Microsoft YaHei UI", 9F);

            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.Padding = new Padding(14);
            root.RowCount = 7;
            root.ColumnCount = 3;
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110));
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 96));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
            Controls.Add(root);

            root.Controls.Add(MakeLabel("Codex 目录"), 0, 0);
            codexHomeBox = MakePathBox(Paths.GetCodexHome());
            root.Controls.Add(codexHomeBox, 1, 0);
            Button browseCodex = MakeButton("选择");
            browseCodex.Click += delegate { BrowseFolder(codexHomeBox); };
            root.Controls.Add(browseCodex, 2, 0);

            root.Controls.Add(MakeLabel("备份目录"), 0, 1);
            backupDirBox = MakePathBox(Paths.GetDefaultBackupDir());
            root.Controls.Add(backupDirBox, 1, 1);
            Button browseBackup = MakeButton("选择");
            browseBackup.Click += delegate { BrowseFolder(backupDirBox); };
            root.Controls.Add(browseBackup, 2, 1);

            FlowLayoutPanel options = new FlowLayoutPanel();
            options.Dock = DockStyle.Fill;
            options.FlowDirection = FlowDirection.LeftToRight;
            options.WrapContents = false;
            includeSkillsBox = new CheckBox { Text = "包含 skills", AutoSize = true, Margin = new Padding(0, 10, 18, 0) };
            includePluginsBox = new CheckBox { Text = "包含 plugins", AutoSize = true, Margin = new Padding(0, 10, 18, 0) };
            includeCachesBox = new CheckBox { Text = "包含 cache", AutoSize = true, Margin = new Padding(0, 10, 18, 0) };
            includeConfigBox = new CheckBox { Text = "包含 config.toml", AutoSize = true, Margin = new Padding(0, 10, 18, 0) };
            options.Controls.Add(includeSkillsBox);
            options.Controls.Add(includePluginsBox);
            options.Controls.Add(includeCachesBox);
            options.Controls.Add(includeConfigBox);
            root.Controls.Add(options, 1, 2);
            root.SetColumnSpan(options, 2);

            FlowLayoutPanel actions = new FlowLayoutPanel();
            actions.Dock = DockStyle.Fill;
            actions.FlowDirection = FlowDirection.LeftToRight;
            actions.WrapContents = false;
            Button statusButton = MakeWideButton("查看状态");
            Button backupButton = MakeWideButton("备份历史");
            Button restoreButton = MakeWideButton("恢复到当前账号");
            Button openFolderButton = MakeWideButton("打开备份目录");
            statusButton.Click += delegate { RunSafely(ShowStatus); };
            backupButton.Click += delegate { RunSafely(BackupHistory); };
            restoreButton.Click += delegate { RunSafely(RestoreHistory); };
            openFolderButton.Click += delegate { RunSafely(OpenBackupFolder); };
            actions.Controls.Add(statusButton);
            actions.Controls.Add(backupButton);
            actions.Controls.Add(restoreButton);
            actions.Controls.Add(openFolderButton);
            root.Controls.Add(actions, 0, 3);
            root.SetColumnSpan(actions, 3);

            Label note = new Label();
            note.Dock = DockStyle.Fill;
            note.TextAlign = ContentAlignment.MiddleLeft;
            note.ForeColor = Color.FromArgb(96, 96, 96);
            note.Text = "默认只迁移历史、会话、归档、记忆、自动化和本地状态；不会复制登录凭据、令牌、安装 ID 或沙盒密钥。";
            root.Controls.Add(note, 0, 4);
            root.SetColumnSpan(note, 3);

            logBox = new TextBox();
            logBox.Dock = DockStyle.Fill;
            logBox.Multiline = true;
            logBox.ReadOnly = true;
            logBox.ScrollBars = ScrollBars.Vertical;
            logBox.BackColor = Color.White;
            logBox.Font = new Font("Consolas", 9F);
            root.Controls.Add(logBox, 0, 5);
            root.SetColumnSpan(logBox, 3);

            Label footer = new Label();
            footer.Dock = DockStyle.Fill;
            footer.TextAlign = ContentAlignment.MiddleLeft;
            footer.ForeColor = Color.FromArgb(96, 96, 96);
            footer.Text = "迁移流程：旧号备份 → 登录新号 → 关闭 Codex → 恢复 → 重新打开 Codex。";
            root.Controls.Add(footer, 0, 6);
            root.SetColumnSpan(footer, 3);

            Shown += delegate { RunSafely(ShowStatus); };
        }

        private static Label MakeLabel(string text)
        {
            return new Label { Text = text, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
        }

        private static TextBox MakePathBox(string text)
        {
            return new TextBox { Text = text, Dock = DockStyle.Fill, ReadOnly = false };
        }

        private static Button MakeButton(string text)
        {
            return new Button { Text = text, Dock = DockStyle.Fill };
        }

        private static Button MakeWideButton(string text)
        {
            return new Button { Text = text, Width = 142, Height = 32, Margin = new Padding(0, 4, 10, 4) };
        }

        private void BrowseFolder(TextBox target)
        {
            using (FolderBrowserDialog dialog = new FolderBrowserDialog())
            {
                dialog.SelectedPath = target.Text;
                if (dialog.ShowDialog(this) == DialogResult.OK)
                {
                    target.Text = dialog.SelectedPath;
                }
            }
        }

        private void RunSafely(Action action)
        {
            try
            {
                Cursor = Cursors.WaitCursor;
                action();
            }
            catch (Exception ex)
            {
                Append("错误: " + ex.Message);
                MessageBox.Show(this, ex.Message, "Codex 历史同步工具", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                Cursor = Cursors.Default;
            }
        }

        private SyncOptions GetOptions()
        {
            return new SyncOptions
            {
                CodexHome = Path.GetFullPath(Environment.ExpandEnvironmentVariables(codexHomeBox.Text.Trim())),
                BackupDir = Path.GetFullPath(Environment.ExpandEnvironmentVariables(backupDirBox.Text.Trim())),
                IncludeSkills = includeSkillsBox.Checked,
                IncludePlugins = includePluginsBox.Checked,
                IncludeCaches = includeCachesBox.Checked,
                IncludeConfig = includeConfigBox.Checked
            };
        }

        private void ShowStatus()
        {
            SyncOptions options = GetOptions();
            Append("");
            Append("Codex 目录: " + options.CodexHome);
            Append("备份目录  : " + options.BackupDir);

            if (!Directory.Exists(options.CodexHome))
            {
                Append("状态      : Codex 目录还不存在。");
                return;
            }

            int sessionCount = CountFiles(Path.Combine(options.CodexHome, "sessions"), "*.jsonl");
            int archivedCount = CountFiles(Path.Combine(options.CodexHome, "archived_sessions"), "*.jsonl");
            FileInfo latestSession = LatestFile(Path.Combine(options.CodexHome, "sessions"), "*.jsonl");
            FileInfo latestBackup = SyncEngine.FindLatestBackup(options.BackupDir);

            Append("会话数量  : " + sessionCount);
            Append("归档数量  : " + archivedCount);
            if (latestSession != null)
            {
                Append("最近会话  : " + latestSession.LastWriteTime + "  " + latestSession.Name);
            }

            long sqliteBytes = 0;
            int sqliteCount = 0;
            foreach (FileInfo file in SafeTopFiles(options.CodexHome, "*.sqlite*"))
            {
                sqliteCount++;
                sqliteBytes += file.Length;
            }
            Append("状态库    : " + sqliteCount + " 个文件, " + FormatUtil.Bytes(sqliteBytes));

            if (latestBackup != null)
            {
                Append("最新备份  : " + latestBackup.FullName);
                Append("备份大小  : " + FormatUtil.Bytes(latestBackup.Length));
            }
            else
            {
                Append("最新备份  : 暂无");
            }
        }

        private void BackupHistory()
        {
            SyncOptions options = GetOptions();
            if (!Directory.Exists(options.CodexHome))
            {
                throw new DirectoryNotFoundException("找不到 Codex 目录: " + options.CodexHome);
            }

            IList<Process> running = ProcessUtil.GetCodexProcesses();
            if (running.Count > 0)
            {
                DialogResult choice = MessageBox.Show(
                    this,
                    "检测到 Codex 可能正在运行。可以继续备份，但完全关闭 Codex 后得到的数据库快照最干净。\n\n现在继续备份吗？",
                    "继续备份？",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning);
                if (choice != DialogResult.Yes)
                {
                    Append("已取消备份。");
                    return;
                }
            }

            BackupResult result = SyncEngine.CreateBackup(options, "backup", Append);
            Append("备份完成: " + result.Path);
            MessageBox.Show(this, "备份完成:\n" + result.Path, "Codex 历史同步工具", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void RestoreHistory()
        {
            SyncOptions options = GetOptions();
            IList<Process> running = ProcessUtil.GetCodexProcesses();
            if (running.Count > 0)
            {
                MessageBox.Show(
                    this,
                    "恢复前请先完全关闭 Codex，然后再点“恢复到当前账号”。\n\n这样可以避免正在使用的数据库文件被覆盖失败。",
                    "请先关闭 Codex",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                Append("恢复已停止：检测到 Codex 正在运行。");
                return;
            }

            FileInfo latest = SyncEngine.FindLatestBackup(options.BackupDir);
            string backupPath = latest == null ? null : latest.FullName;

            if (backupPath == null)
            {
                using (OpenFileDialog dialog = new OpenFileDialog())
                {
                    dialog.Title = "选择 Codex 历史备份";
                    dialog.Filter = "Codex 历史备份 (*.zip)|*.zip|所有文件 (*.*)|*.*";
                    if (Directory.Exists(options.BackupDir))
                    {
                        dialog.InitialDirectory = options.BackupDir;
                    }
                    if (dialog.ShowDialog(this) != DialogResult.OK)
                    {
                        Append("已取消恢复。");
                        return;
                    }
                    backupPath = dialog.FileName;
                }
            }

            DialogResult choice = MessageBox.Show(
                this,
                "将把这个备份恢复到当前 Codex 本地目录：\n\n" + backupPath + "\n\n恢复前会自动为当前目录创建一个安全备份。继续吗？",
                "确认恢复",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);
            if (choice != DialogResult.Yes)
            {
                Append("已取消恢复。");
                return;
            }

            SyncEngine.RestoreBackup(options, backupPath, Append);
            Append("恢复完成。重新打开 Codex 并登录新账号即可继续使用本地历史。");
            MessageBox.Show(this, "恢复完成。现在重新打开 Codex 即可。", "Codex 历史同步工具", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void OpenBackupFolder()
        {
            SyncOptions options = GetOptions();
            Directory.CreateDirectory(options.BackupDir);
            Process.Start("explorer.exe", "\"" + options.BackupDir + "\"");
        }

        private void Append(string line)
        {
            if (logBox.InvokeRequired)
            {
                logBox.Invoke(new Action<string>(Append), line);
                return;
            }

            logBox.AppendText("[" + DateTime.Now.ToString("HH:mm:ss") + "] " + line + Environment.NewLine);
        }

        private static int CountFiles(string dir, string pattern)
        {
            if (!Directory.Exists(dir)) return 0;
            try { return Directory.GetFiles(dir, pattern, SearchOption.AllDirectories).Length; }
            catch { return 0; }
        }

        private static FileInfo LatestFile(string dir, string pattern)
        {
            if (!Directory.Exists(dir)) return null;
            try
            {
                return Directory.GetFiles(dir, pattern, SearchOption.AllDirectories)
                    .Select(p => new FileInfo(p))
                    .OrderByDescending(f => f.LastWriteTimeUtc)
                    .FirstOrDefault();
            }
            catch
            {
                return null;
            }
        }

        private static IEnumerable<FileInfo> SafeTopFiles(string dir, string pattern)
        {
            if (!Directory.Exists(dir)) yield break;
            string[] files;
            try { files = Directory.GetFiles(dir, pattern, SearchOption.TopDirectoryOnly); }
            catch { yield break; }

            foreach (string path in files)
            {
                FileInfo info = null;
                try { info = new FileInfo(path); }
                catch { info = null; }
                if (info != null) yield return info;
            }
        }
    }

    internal sealed class SyncOptions
    {
        public string CodexHome;
        public string BackupDir;
        public bool IncludeSkills;
        public bool IncludePlugins;
        public bool IncludeCaches;
        public bool IncludeConfig;
    }

    internal sealed class BackupResult
    {
        public string Path;
        public int IncludedCount;
        public int SkippedCount;
        public long Size;
    }

    internal static class Paths
    {
        public static string GetCodexHome()
        {
            string env = Environment.GetEnvironmentVariable("CODEX_HOME");
            if (!string.IsNullOrWhiteSpace(env))
            {
                return Path.GetFullPath(env);
            }

            string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            return Path.Combine(userProfile, ".codex");
        }

        public static string GetDefaultBackupDir()
        {
            string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            if (string.IsNullOrWhiteSpace(desktop))
            {
                desktop = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Desktop");
            }
            return Path.Combine(desktop, "CodexHistoryBackups");
        }
    }

    internal static class SyncEngine
    {
        private static readonly string[] AlwaysExcludedNames = new[]
        {
            "auth.json",
            "cap_sid",
            "installation_id",
            ".sandbox",
            ".sandbox-bin",
            ".sandbox-secrets",
            ".tmp",
            "tmp"
        };

        public static BackupResult CreateBackup(SyncOptions options, string kind, Action<string> log)
        {
            Directory.CreateDirectory(options.BackupDir);

            string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
            string backupPath = Path.Combine(options.BackupDir, "codex-history-" + kind + "-" + stamp + ".zip");
            string stageRoot = Path.Combine(Path.GetTempPath(), "codex-history-sync-" + Guid.NewGuid().ToString("N"));
            string dataRoot = Path.Combine(stageRoot, "codex-data");
            List<string> included = new List<string>();
            List<string> skipped = new List<string>();

            try
            {
                Directory.CreateDirectory(dataRoot);

                foreach (string dir in GetIncludedDirectories(options))
                {
                    string source = Path.Combine(options.CodexHome, dir);
                    if (Directory.Exists(source))
                    {
                        AddBackupItem(options.CodexHome, source, dataRoot, included, skipped);
                    }
                }

                foreach (string pattern in GetIncludedFilePatterns(options))
                {
                    foreach (string source in SafeGetTopFiles(options.CodexHome, pattern))
                    {
                        AddBackupItem(options.CodexHome, source, dataRoot, included, skipped);
                    }
                }

                string manifest = Manifest.Create(options, included, skipped);
                File.WriteAllText(Path.Combine(stageRoot, "manifest.json"), manifest, new UTF8Encoding(false));

                if (File.Exists(backupPath)) File.Delete(backupPath);
                ZipFile.CreateFromDirectory(stageRoot, backupPath, CompressionLevel.Optimal, false, Encoding.UTF8);

                FileInfo info = new FileInfo(backupPath);
                if (log != null)
                {
                    log("已创建备份: " + backupPath);
                    log("包含 " + included.Count + " 项，跳过 " + skipped.Count + " 项，大小 " + FormatUtil.Bytes(info.Length));
                }

                return new BackupResult
                {
                    Path = backupPath,
                    IncludedCount = included.Count,
                    SkippedCount = skipped.Count,
                    Size = info.Length
                };
            }
            finally
            {
                DeleteTempTree(stageRoot);
            }
        }

        public static void RestoreBackup(SyncOptions options, string backupPath, Action<string> log)
        {
            if (!File.Exists(backupPath))
            {
                throw new FileNotFoundException("找不到备份文件。", backupPath);
            }

            Directory.CreateDirectory(options.CodexHome);

            if (log != null) log("恢复前创建安全备份...");
            CreateBackup(options, "safety-before-restore", log);

            string extractRoot = Path.Combine(Path.GetTempPath(), "codex-history-restore-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(extractRoot);
                ZipFile.ExtractToDirectory(backupPath, extractRoot, Encoding.UTF8);

                string manifestPath = Path.Combine(extractRoot, "manifest.json");
                string dataRoot = Path.Combine(extractRoot, "codex-data");
                if (!File.Exists(manifestPath)) throw new InvalidDataException("备份无效：缺少 manifest.json。");
                if (!Directory.Exists(dataRoot)) throw new InvalidDataException("备份无效：缺少 codex-data 目录。");

                string manifest = File.ReadAllText(manifestPath, Encoding.UTF8);
                if (manifest.IndexOf("\"tool\":\"codex-history-sync\"", StringComparison.OrdinalIgnoreCase) < 0 &&
                    manifest.IndexOf("\"tool\": \"codex-history-sync\"", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    throw new InvalidDataException("备份无效：不是 Codex 历史同步工具创建的备份。");
                }

                foreach (string child in Directory.GetFileSystemEntries(dataRoot))
                {
                    string name = Path.GetFileName(child);
                    if (IsAlwaysExcluded(name))
                    {
                        if (log != null) log("跳过敏感项: " + name);
                        continue;
                    }

                    string target = Path.Combine(options.CodexHome, name);
                    if (Directory.Exists(child))
                    {
                        CopyDirectory(child, target, dataRoot, null);
                    }
                    else
                    {
                        CopyFile(child, target);
                    }
                }

                if (log != null) log("已恢复到: " + options.CodexHome);
            }
            finally
            {
                DeleteTempTree(extractRoot);
            }
        }

        public static FileInfo FindLatestBackup(string backupDir)
        {
            if (!Directory.Exists(backupDir)) return null;
            try
            {
                return Directory.GetFiles(backupDir, "codex-history-backup-*.zip", SearchOption.TopDirectoryOnly)
                    .Select(p => new FileInfo(p))
                    .OrderByDescending(f => f.LastWriteTimeUtc)
                    .FirstOrDefault();
            }
            catch
            {
                return null;
            }
        }

        private static IEnumerable<string> GetIncludedDirectories(SyncOptions options)
        {
            List<string> dirs = new List<string> { "sessions", "archived_sessions", "memories", "automations", "sqlite" };
            if (options.IncludeSkills) dirs.Add("skills");
            if (options.IncludePlugins) dirs.Add("plugins");
            if (options.IncludeCaches)
            {
                dirs.Add("cache");
                dirs.Add("vendor_imports");
            }
            return dirs;
        }

        private static IEnumerable<string> GetIncludedFilePatterns(SyncOptions options)
        {
            List<string> files = new List<string>
            {
                "session_index.jsonl",
                ".codex-global-state.json",
                "state_*.sqlite*",
                "logs_*.sqlite*"
            };

            if (options.IncludeCaches) files.Add("models_cache.json");
            if (options.IncludeConfig) files.Add("config.toml");
            return files;
        }

        private static void AddBackupItem(string sourceRoot, string sourcePath, string dataRoot, List<string> included, List<string> skipped)
        {
            string relative = RelativePath(sourceRoot, sourcePath);
            if (IsAlwaysExcluded(relative))
            {
                skipped.Add(relative);
                return;
            }

            string target = Path.Combine(dataRoot, relative);
            included.Add(relative);
            if (Directory.Exists(sourcePath))
            {
                CopyDirectory(sourcePath, target, sourceRoot, skipped);
            }
            else
            {
                CopyFile(sourcePath, target);
            }
        }

        private static void CopyDirectory(string sourceDir, string targetDir, string rootForRelative, List<string> skipped)
        {
            Directory.CreateDirectory(targetDir);

            foreach (string dir in Directory.GetDirectories(sourceDir))
            {
                string relative = rootForRelative == null ? Path.GetFileName(dir) : RelativePath(rootForRelative, dir);
                if (IsAlwaysExcluded(relative))
                {
                    if (skipped != null) skipped.Add(relative);
                    continue;
                }
                CopyDirectory(dir, Path.Combine(targetDir, Path.GetFileName(dir)), rootForRelative, skipped);
            }

            foreach (string file in Directory.GetFiles(sourceDir))
            {
                string relative = rootForRelative == null ? Path.GetFileName(file) : RelativePath(rootForRelative, file);
                if (IsAlwaysExcluded(relative))
                {
                    if (skipped != null) skipped.Add(relative);
                    continue;
                }
                CopyFile(file, Path.Combine(targetDir, Path.GetFileName(file)));
            }
        }

        private static void CopyFile(string source, string target)
        {
            string parent = Path.GetDirectoryName(target);
            if (!string.IsNullOrEmpty(parent)) Directory.CreateDirectory(parent);

            using (FileStream input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (FileStream output = new FileStream(target, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                byte[] buffer = new byte[1024 * 1024];
                int read;
                while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
                {
                    output.Write(buffer, 0, read);
                }
            }
        }

        private static IEnumerable<string> SafeGetTopFiles(string dir, string pattern)
        {
            if (!Directory.Exists(dir)) yield break;
            string[] files;
            try { files = Directory.GetFiles(dir, pattern, SearchOption.TopDirectoryOnly); }
            catch { yield break; }
            foreach (string file in files) yield return file;
        }

        private static bool IsAlwaysExcluded(string relativePath)
        {
            if (string.IsNullOrEmpty(relativePath)) return false;
            string[] parts = relativePath.Split(new[] { '\\', '/' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string part in parts)
            {
                foreach (string excluded in AlwaysExcludedNames)
                {
                    if (string.Equals(part, excluded, StringComparison.OrdinalIgnoreCase)) return true;
                }
            }
            return false;
        }

        private static string RelativePath(string root, string path)
        {
            string fullRoot = Path.GetFullPath(root).TrimEnd('\\', '/');
            string fullPath = Path.GetFullPath(path);
            if (string.Equals(fullRoot, fullPath.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase)) return "";
            string prefix = fullRoot + Path.DirectorySeparatorChar;
            if (!fullPath.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("路径不在根目录内: " + fullPath);
            }
            return fullPath.Substring(prefix.Length);
        }

        private static void DeleteTempTree(string path)
        {
            if (string.IsNullOrEmpty(path) || !Directory.Exists(path)) return;
            string temp = Path.GetFullPath(Path.GetTempPath()).TrimEnd('\\', '/');
            string full = Path.GetFullPath(path).TrimEnd('\\', '/');
            if (!full.StartsWith(temp + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) return;
            try { Directory.Delete(full, true); }
            catch { }
        }
    }

    internal static class Manifest
    {
        public static string Create(SyncOptions options, IList<string> included, IList<string> skipped)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("{");
            AddPair(sb, "tool", "codex-history-sync", true);
            AddPair(sb, "version", "1.0.0", true);
            AddPair(sb, "createdAt", DateTime.UtcNow.ToString("o"), true);
            AddPair(sb, "sourceCodexHome", options.CodexHome, true);
            AddPair(sb, "computerName", Environment.MachineName, true);
            AddPair(sb, "windowsUser", Environment.UserName, true);
            AddPair(sb, "includeSkills", options.IncludeSkills ? "true" : "false", false);
            AddPair(sb, "includePlugins", options.IncludePlugins ? "true" : "false", false);
            AddPair(sb, "includeCaches", options.IncludeCaches ? "true" : "false", false);
            AddPair(sb, "includeConfig", options.IncludeConfig ? "true" : "false", false);
            AddArray(sb, "included", included);
            AddArray(sb, "skipped", skipped);
            AddPair(sb, "note", "This backup intentionally excludes login credentials and local secret/sandbox files.", true, false);
            sb.Append("}");
            return sb.ToString();
        }

        private static void AddPair(StringBuilder sb, string name, string value, bool quoteValue)
        {
            AddPair(sb, name, value, quoteValue, true);
        }

        private static void AddPair(StringBuilder sb, string name, string value, bool quoteValue, bool trailingComma)
        {
            sb.Append("\"").Append(Escape(name)).Append("\":");
            if (quoteValue) sb.Append("\"").Append(Escape(value)).Append("\"");
            else sb.Append(value);
            if (trailingComma) sb.Append(",");
        }

        private static void AddArray(StringBuilder sb, string name, IList<string> values)
        {
            sb.Append("\"").Append(Escape(name)).Append("\":[");
            for (int i = 0; i < values.Count; i++)
            {
                if (i > 0) sb.Append(",");
                sb.Append("\"").Append(Escape(values[i])).Append("\"");
            }
            sb.Append("],");
        }

        private static string Escape(string value)
        {
            if (value == null) return "";
            return value.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", "\\r").Replace("\n", "\\n");
        }
    }

    internal static class ProcessUtil
    {
        public static IList<Process> GetCodexProcesses()
        {
            List<Process> result = new List<Process>();
            int currentId = Process.GetCurrentProcess().Id;

            foreach (Process process in Process.GetProcesses())
            {
                try
                {
                    if (process.Id == currentId) continue;

                    string name = process.ProcessName ?? "";
                    string path = "";
                    try { path = process.MainModule == null ? "" : process.MainModule.FileName; }
                    catch { path = ""; }

                    if (name.IndexOf("codex", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        path.IndexOf("codex", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        result.Add(process);
                    }
                }
                catch
                {
                }
            }

            return result;
        }
    }

    internal static class FormatUtil
    {
        public static string Bytes(long bytes)
        {
            if (bytes >= 1024L * 1024L * 1024L) return ((double)bytes / (1024L * 1024L * 1024L)).ToString("N2") + " GB";
            if (bytes >= 1024L * 1024L) return ((double)bytes / (1024L * 1024L)).ToString("N2") + " MB";
            if (bytes >= 1024L) return ((double)bytes / 1024L).ToString("N2") + " KB";
            return bytes + " B";
        }
    }

    internal static class SelfTest
    {
        public static int Run()
        {
            string root = Path.Combine(Path.GetTempPath(), "codex-history-sync-selftest-" + Guid.NewGuid().ToString("N"));
            string source = Path.Combine(root, "source");
            string target = Path.Combine(root, "target");
            string backups = Path.Combine(root, "backups");

            try
            {
                Directory.CreateDirectory(Path.Combine(source, "sessions", "2026", "04", "21"));
                Directory.CreateDirectory(target);
                File.WriteAllText(Path.Combine(source, "sessions", "2026", "04", "21", "rollout-test.jsonl"), "{\"test\":true}", Encoding.UTF8);
                File.WriteAllText(Path.Combine(source, "session_index.jsonl"), "{\"id\":\"test\"}", Encoding.UTF8);
                File.WriteAllText(Path.Combine(source, "auth.json"), "{\"secret\":\"do-not-copy\"}", Encoding.UTF8);
                File.WriteAllText(Path.Combine(source, "config.toml"), "token = \"do-not-copy-by-default\"", Encoding.UTF8);

                SyncOptions options = new SyncOptions { CodexHome = source, BackupDir = backups };
                BackupResult backup = SyncEngine.CreateBackup(options, "backup", null);
                SyncOptions restoreOptions = new SyncOptions { CodexHome = target, BackupDir = backups };
                SyncEngine.RestoreBackup(restoreOptions, backup.Path, null);

                if (!File.Exists(Path.Combine(target, "sessions", "2026", "04", "21", "rollout-test.jsonl"))) return 11;
                if (!File.Exists(Path.Combine(target, "session_index.jsonl"))) return 12;
                if (File.Exists(Path.Combine(target, "auth.json"))) return 13;
                if (File.Exists(Path.Combine(target, "config.toml"))) return 14;

                return 0;
            }
            catch
            {
                return 1;
            }
            finally
            {
                try { if (Directory.Exists(root)) Directory.Delete(root, true); }
                catch { }
            }
        }
    }
}
