using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using WifiFix.Core;

namespace WifiFix.App
{
    class MainForm : Form
    {
        readonly Button _go = new Button();
        readonly Label _banner = new Label();
        readonly TextBox _log = new TextBox();

        readonly CheckBox _dry = new CheckBox();

        readonly CheckBox _audio = new CheckBox();
        bool _includeAudio;

        readonly CheckBox _other = new CheckBox();
        bool _includeOther;
        readonly CheckBox _update = new CheckBox();
        readonly Button _updateBtn = new Button();
        readonly Label _packInfo = new Label();
        readonly Button _swBtn = new Button();
        readonly Button _w11Btn = new Button();
        readonly Button _saveBtn = new Button();
        readonly Button _copyBtn = new Button();
        readonly Button _sendBtn = new Button();
        readonly Label _swInfo = new Label();
        ReleaseInfo? _latest;
        bool _autoUpdate;
        bool _busy;
        static readonly Color StopRed = Color.FromArgb(0xE5, 0x48, 0x4D), StopRedHover = Color.FromArgb(0xD0, 0x3E, 0x44);

        public MainForm(bool auto, bool dry = false, bool audio = false, bool autoUpdate = true, bool other = false)
        {
            // Look: Radix Themes (slate neutrals, green accent, 8px radius). Radix itself is a React library and cannot run in
            // WinForms, so its colour scale, radius and spacing are reproduced here.
            Text = "DriverFix v" + AppInfo.Version + " - detect PC and install drivers";
            Width = 700; StartPosition = FormStartPosition.CenterScreen;
            // Never taller than the screen: on a 768-pixel laptop the bottom buttons would otherwise be cut off.
            var wa = Screen.PrimaryScreen.WorkingArea; Height = Math.Min(700, wa.Height); MinimumSize = new Size(560, Math.Min(560, wa.Height));
            BackColor = Radix.Slate1; ForeColor = Radix.Slate12; Font = new Font("Segoe UI", 9.5f); Padding = new Padding(16);

            foreach (var c in new[] { _other, _audio, _dry, _update }) { c.Dock = DockStyle.Top; c.Height = 28; c.ForeColor = Radix.Slate12; c.FlatStyle = FlatStyle.System; }
            _other.Text = "Also fix touchpad / mouse / Bluetooth / other (optional)"; _other.Checked = other;
            _update.Text = "Also update the driver pack automatically after fixing (when online)"; _update.Checked = autoUpdate;
            _audio.Text = "Also fix audio drivers (optional)"; _audio.Checked = audio;
            _dry.Text = "Test only (scan and report, install nothing)"; _dry.Checked = dry;
            // Remember the three choices for next time (test-only is never remembered).
            foreach (var c in new[] { _other, _audio, _update }) c.CheckedChanged += (s, e) => RememberChoices();

            _go.Text = "Detect PC and install drivers"; _go.Font = new Font("Segoe UI", 20, FontStyle.Bold);
            _go.Dock = DockStyle.Top; _go.Height = 84; _go.Click += (s, e) => { if (_busy) RunCancel.Request(); else Start(); };
            Radix.Style(_go, Radix.Green9, Color.White, Radix.Green10);

            _banner.Dock = DockStyle.Top; _banner.Height = 48; _banner.TextAlign = ContentAlignment.MiddleCenter;
            _banner.Font = new Font("Segoe UI", 13, FontStyle.Bold); _banner.Text = "Click the green button";
            _log.Multiline = true; _log.ReadOnly = true; _log.ScrollBars = ScrollBars.Vertical; _log.BorderStyle = BorderStyle.FixedSingle;
            _log.BackColor = Color.White; _log.ForeColor = Radix.Slate12; _log.Dock = DockStyle.Fill; _log.Font = new Font("Consolas", 10);

            _packInfo.Dock = DockStyle.Bottom; _packInfo.Height = 24; _packInfo.ForeColor = Radix.Slate11; _packInfo.Text = PackStatus.Read(PackRoot).Describe();
            _swInfo.Dock = DockStyle.Bottom; _swInfo.Height = 24; _swInfo.ForeColor = Radix.Slate11; _swInfo.Text = "DriverFix v" + AppInfo.Version + " - checking for a newer version...";

            _updateBtn.Text = "Update drivers"; _swBtn.Text = "Update software";
            foreach (var b2 in new[] { _updateBtn, _swBtn }) { b2.Font = new Font("Segoe UI", 11, FontStyle.Bold); b2.Dock = DockStyle.Fill; b2.Margin = new Padding(0, 0, 8, 0); Radix.Style(b2, Radix.Slate4, Radix.Slate12, Radix.Slate5); }
            _swBtn.Margin = new Padding(0);
            _w11Btn.Text = "Force Windows 11"; _w11Btn.Font = new Font("Segoe UI", 11, FontStyle.Bold); _w11Btn.Dock = DockStyle.Fill; _w11Btn.Margin = new Padding(0, 8, 0, 0);
            _saveBtn.Text = "Save drivers (WiFi, touchpad, audio)"; _saveBtn.Font = new Font("Segoe UI", 11, FontStyle.Bold); _saveBtn.Dock = DockStyle.Fill; _saveBtn.Margin = new Padding(0, 8, 8, 0);
            Radix.Style(_saveBtn, Radix.Slate4, Radix.Slate12, Radix.Slate5); _saveBtn.Click += (s, e) => SaveUsbDriver();
            Radix.Style(_w11Btn, Radix.Slate4, Radix.Slate12, Radix.Slate5); _w11Btn.Click += (s, e) => UpgradeToWindows11();
            _updateBtn.Click += (s, e) => UpdateNow(); _swBtn.Click += (s, e) => UpdateSoftware();
            _copyBtn.Text = "Copy log"; _copyBtn.Font = new Font("Segoe UI", 10, FontStyle.Regular); _copyBtn.Dock = DockStyle.Fill; _copyBtn.Margin = new Padding(0, 8, 8, 0);
            Radix.Style(_copyBtn, Radix.Slate4, Radix.Slate12, Radix.Slate5); _copyBtn.Click += (s, e) => CopyLog();
            _sendBtn.Text = "Send log to GitHub"; _sendBtn.Font = new Font("Segoe UI", 10, FontStyle.Regular); _sendBtn.Dock = DockStyle.Fill; _sendBtn.Margin = new Padding(0, 8, 0, 0);
            Radix.Style(_sendBtn, Radix.Slate4, Radix.Slate12, Radix.Slate5); _sendBtn.Click += (s, e) => SendLog();
            var bottom = new TableLayoutPanel { Dock = DockStyle.Bottom, Height = 168, ColumnCount = 2, RowCount = 3, Padding = new Padding(0, 8, 0, 0) };
            bottom.RowStyles.Add(new RowStyle(SizeType.Absolute, 56)); bottom.RowStyles.Add(new RowStyle(SizeType.Absolute, 56)); bottom.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
            bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50)); bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            bottom.Controls.Add(_updateBtn, 0, 0); bottom.Controls.Add(_swBtn, 1, 0);
            bottom.Controls.Add(_saveBtn, 0, 1); bottom.Controls.Add(_w11Btn, 1, 1);
            bottom.Controls.Add(_copyBtn, 0, 2); bottom.Controls.Add(_sendBtn, 1, 2);

            // Docking: the control added LAST sits outermost, so the two buttons are added after the info lines.
            Controls.Add(_log); Controls.Add(_packInfo); Controls.Add(_swInfo); Controls.Add(bottom);
            Controls.Add(_banner); Controls.Add(_update); Controls.Add(_other); Controls.Add(_audio); Controls.Add(_dry); Controls.Add(_go);
            AddLine("DriverFix v" + AppInfo.Version);
            SelfUpdate.CleanupOld(AppDomain.CurrentDomain.BaseDirectory);
            Shown += (s, e) => Task.Run(() => CheckSoftware(false));
            if (auto) Shown += (s, e) => Start();
        }

        void AddLine(string m)
        {
            if (InvokeRequired) { BeginInvoke(new Action<string>(AddLine), m); return; }
            _log.AppendText(m + Environment.NewLine);
        }

        void Start()
        {
            SetBusy(true); _banner.Text = "Working..."; _banner.ForeColor = Color.Black; _log.Clear();
            _dryRun = _dry.Checked; _includeAudio = _audio.Checked; _includeOther = _other.Checked; _autoUpdate = _update.Checked;
            Task.Run(() =>
            {
                RunOutcome outcome;
                try { outcome = Execute(); }
                catch (OperationCanceledException) { outcome = RunOutcome.Stopped; }
                catch (Exception e) { AddLine("ERROR: " + e.Message); outcome = RunOutcome.NotFixed; }
                BeginInvoke(new Action(() => Finish(outcome)));   // show the result first; pack update continues below
                if (_autoUpdate && !_dryRun && !_forceInstall && !RunCancel.Requested)
                {
                    try { AutoUpdatePack(false); }
                    catch (OperationCanceledException) { AddLine("Stopped."); }
                    catch (Exception e) { AddLine("Pack update error: " + e.Message); }
                }
                BeginInvoke(new Action(() => SetBusy(false)));
            });
        }

        /// <summary>Asks GitHub for the newest release and says plainly whether this copy is current.</summary>
        void CheckSoftware(bool loud)
        {
            try
            {
                _latest = SelfUpdate.CheckLatest();
                string t; Color c;
                if (_latest == null) { t = "DriverFix v" + AppInfo.Version + " - no published version found on GitHub (" + AppInfo.Repo + ")"; c = Color.FromArgb(0xF7, 0x6B, 0x15); }
                else if (ReleaseParser.IsNewer(AppInfo.Version, _latest.Version)) { t = "DriverFix v" + AppInfo.Version + " - NEW version " + _latest.Version + " available: click UPDATE SOFTWARE"; c = Color.FromArgb(0xF7, 0x6B, 0x15); }
                else { t = "DriverFix v" + AppInfo.Version + " - up to date (latest on GitHub: " + _latest.Version + ")"; c = Radix.Green10; }
                BeginInvoke(new Action(() => { _swInfo.Text = t; _swInfo.ForeColor = c; }));
            }
            catch (Exception e)
            {
                AddLine("Update check failed: " + e.Message);
                BeginInvoke(new Action(() => { _swInfo.Text = "DriverFix v" + AppInfo.Version + " - could not check for updates (no internet?)"; _swInfo.ForeColor = Color.FromArgb(0xE5, 0x48, 0x4D); }));
            }
        }

        /// <summary>Button: download the newest DriverFix.exe from GitHub, swap it in and restart.</summary>
        void UpdateSoftware()
        {
            SetBusy(true); _swBtn.Enabled = false; Set("Checking GitHub for a new version...", Color.Black);
            Task.Run(() =>
            {
                try
                {
                    CheckSoftware(true);
                    if (_latest == null || !ReleaseParser.IsNewer(AppInfo.Version, _latest.Version))
                    {
                        BeginInvoke(new Action(() => Set(_latest == null ? "No published version found on GitHub" : "Already the latest version (v" + AppInfo.Version + ")", _latest == null ? Color.FromArgb(0xF7, 0x6B, 0x15) : Radix.Green10)));
                        return;
                    }
                    var exe = System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName;
                    var tmp = Path.Combine(Path.GetDirectoryName(exe), "DriverFix.new");
                    AddLine("Downloading DriverFix v" + _latest.Version + " ...");
                    BeginInvoke(new Action(() => Set("Downloading v" + _latest.Version + "...", Color.Black)));
                    SelfUpdate.Download(_latest, tmp);
                    SelfUpdate.Swap(exe, tmp);
                    AddLine("Updated to v" + _latest.Version + ". Restarting...");
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe) { UseShellExecute = true });
                    BeginInvoke(new Action(() => Application.Exit()));
                }
                catch (Exception e)
                {
                    AddLine("Software update failed: " + e.Message);
                    BeginInvoke(new Action(() => Set("Software update FAILED: " + e.Message, Color.FromArgb(0xE5, 0x48, 0x4D))));
                }
                finally { BeginInvoke(new Action(() => { SetBusy(false); _swBtn.Enabled = true; })); }
            });
        }

        /// <summary>No ISO on the stick: open Microsoft's official download page, then wait for the ISO to finish downloading and carry on by itself.</summary>
        void WaitForIsoDownload()
        {
            var since = DateTime.UtcNow;
            var downloads = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Win11Upgrade.DownloadPage) { UseShellExecute = true }); } catch { }
            SetBusy(true); _w11Btn.Enabled = false;
            Set("On the Microsoft page: choose 'Download Windows 11 Disk Image (ISO)'. DriverFix continues when it finishes.", Color.FromArgb(0xF7, 0x6B, 0x15));
            AddLine("Waiting for the Windows 11 ISO to appear in " + downloads + " (up to 2 hours)...");
            Task.Run(() =>
            {
                string found = null; long lastSize = -1; var end = DateTime.UtcNow.AddHours(2);
                while (DateTime.UtcNow < end)
                {
                    System.Threading.Thread.Sleep(5000);
                    var f = Win11Upgrade.FindFinishedIso(downloads, since, Win11Upgrade.WindowsIsoMinBytes);
                    if (f == null) { lastSize = -1; continue; }
                    var size = new FileInfo(f).Length;
                    if (size == lastSize) { found = f; break; }   // size unchanged for 5 s = finished
                    lastSize = size;
                }
                BeginInvoke(new Action(() =>
                {
                    SetBusy(false);
                    if (found == null) { Set("No Windows 11 ISO arrived. Click the button again after downloading it.", Color.FromArgb(0xF7, 0x6B, 0x15)); return; }
                    AddLine("ISO downloaded: " + Path.GetFileName(found));
                    RunWin11Setup(found);
                }));
            });
        }

        /// <summary>Button: switch off the unsupported-hardware checks, mount the Windows 11 ISO from the stick and start its setup in server mode (in-place upgrade, files kept).</summary>
        void UpgradeToWindows11()
        {
            int build = 0;
            try { using (var k = Microsoft.Win32.RegistryKey.OpenBaseKey(Microsoft.Win32.RegistryHive.LocalMachine, Microsoft.Win32.RegistryView.Registry64).OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion")) int.TryParse(k?.GetValue("CurrentBuildNumber") as string, out build); } catch { }
            if (Win11Upgrade.IsWindows11(build)) { Set("This PC already runs Windows 11", Radix.Green10); return; }
            var iso = Win11Upgrade.FindIso(AppDomain.CurrentDomain.BaseDirectory);
            if (iso == null) { WaitForIsoDownload(); return; }
            RunWin11Setup(iso);
        }

        void RunWin11Setup(string iso)
        {
            if (MessageBox.Show("Start the Windows 11 upgrade on this PC using:\n" + Path.GetFileName(iso) + "\n\nFiles and apps are kept. The PC restarts several times. Hardware checks (CPU / TPM / Secure Boot) are bypassed, which Microsoft does not support.",
                "Force Windows 11 upgrade", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) != DialogResult.OK) return;
            SetBusy(true); Set("Preparing Windows 11 upgrade...", Color.Black);
            var isoPath = iso;
            Task.Run(() =>
            {
                try
                {
                    foreach (var r in Win11Upgrade.BypassSettings)
                        using (var k = Microsoft.Win32.RegistryKey.OpenBaseKey(Microsoft.Win32.RegistryHive.LocalMachine, Microsoft.Win32.RegistryView.Registry64).CreateSubKey(r.KeyPath))
                            k.SetValue(r.Name, r.Value, Microsoft.Win32.RegistryValueKind.DWord);
                    AddLine("Windows 11 hardware checks bypassed.");
                    AddLine("Mounting " + Path.GetFileName(isoPath) + " ...");
                    BeginInvoke(new Action(() => Set("Mounting the Windows 11 ISO...", Color.Black)));
                    var res = new ProcessRunner().Run("powershell.exe", "-NoProfile -Command \"$i = Mount-DiskImage -ImagePath '" + isoPath.Replace("'", "''") + "' -PassThru; ($i | Get-Volume).DriveLetter\"");
                    var letter = (res.Output ?? "").Trim();
                    if (letter.Length != 1 || !File.Exists(letter + @":\setup.exe")) throw new InvalidDataException("Could not open the ISO (is it a Windows 11 ISO?).");
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(letter + @":\setup.exe", Win11Upgrade.SetupArgs) { UseShellExecute = true, WorkingDirectory = letter + @":\" });
                    AddLine("Windows 11 setup started. Follow the Microsoft window.");
                    BeginInvoke(new Action(() => Set("Windows 11 setup started - follow the Microsoft window", Radix.Green10)));
                }
                catch (Exception e)
                {
                    AddLine("Windows 11 upgrade failed: " + e.Message);
                    BeginInvoke(new Action(() => Set("Windows 11 upgrade FAILED: " + e.Message, Color.FromArgb(0xE5, 0x48, 0x4D))));
                }
                finally { BeginInvoke(new Action(() => SetBusy(false))); }
            });
        }

        static string PackRoot => Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "drivers");

        /// <summary>While something runs, the big green button becomes a red Stop button that cancels it.</summary>
        void SetBusy(bool busy)
        {
            if (busy) RunCancel.Reset();
            _busy = busy;
            _go.Enabled = true;
            _go.Text = busy ? "Stop" : "Detect PC and install drivers";
            _go.BackColor = busy ? StopRed : Radix.Green9;
            _go.FlatAppearance.MouseOverBackColor = busy ? StopRedHover : Radix.Green10;
            _go.FlatAppearance.MouseDownBackColor = busy ? StopRedHover : Radix.Green10;
            _updateBtn.Enabled = !busy; _swBtn.Enabled = !busy; _w11Btn.Enabled = !busy; _saveBtn.Enabled = !busy;
        }

        /// <summary>Button: refresh the offline pack now, with clear feedback in the banner.</summary>
        void UpdateNow()
        {
            SetBusy(true); Set("Updating driver pack... (first time: 10-30+ min)", Color.Black);
            Task.Run(() =>
            {
                try { AutoUpdatePack(); }
                catch (OperationCanceledException) { AddLine("Stopped."); BeginInvoke(new Action(() => Set("Stopped", Color.FromArgb(0xF7, 0x6B, 0x15)))); }
                catch (Exception e) { AddLine("Pack update error: " + e.Message); BeginInvoke(new Action(() => Set("Pack update failed - see log", Color.FromArgb(0xE5, 0x48, 0x4D)))); }
                BeginInvoke(new Action(() => SetBusy(false)));
            });
        }

        /// <summary>If the PC has internet, refresh the offline pack on the stick (only downloads what is new).</summary>
        void AutoUpdatePack(bool banner = true)
        {
            // After a fix the banner keeps showing the fix result; pack feedback then goes on the pack line only.
            void Say(string t, Color c) { if (banner) Set(t, c); else { _packInfo.Text = t; _packInfo.ForeColor = c; } }
            var packRoot = PackRoot;
            var log = new UiLog(AddLine, Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "logs"));
            bool catalogReachable;
            try { System.Net.Dns.GetHostEntry("www.catalog.update.microsoft.com"); catalogReachable = true; } catch { catalogReachable = false; }
            if (!catalogReachable)
            {
                log.Warn(NetworkErrors.UnreachableMessage);
                BeginInvoke(new Action(() => Say("No route to Microsoft - connect to the internet, then click Update drivers", Color.FromArgb(0xE5, 0x48, 0x4D))));
                return;
            }
            if (!new WuaOnlineProvider(log).HasInternet())
            {
                log.Info("No internet: offline pack not updated.");
                BeginInvoke(new Action(() => Say("No internet - pack NOT updated", Color.FromArgb(0xE5, 0x48, 0x4D))));
                return;
            }
            log.Info("Internet found - checking for newer drivers for the offline pack (can take a few minutes)...");
            BeginInvoke(new Action(() => Say("Updating driver pack...", Color.Black)));
            log.Info("First run downloads a lot and can take 10-30+ minutes. Later runs only fetch what is new.");
            var updater = new PackUpdater(new MsCatalogSource(packRoot), log);
            var r1 = updater.Run(packRoot, KnownChips.All.Concat(KnownChips.Extras));     // named chips
            var r2 = updater.Sweep(packRoot, SweepQueries.All);                          // everything else current, by vendor
            var extra = 0;
            try { extra = new ExtraDriverSync().Run(packRoot, new WebFetcher(), log); }   // drivers Microsoft's catalog lacks, kept on GitHub
            catch (Exception e) { log.Warn("Extra drivers from GitHub: " + e.Message); }
            var rep = new UpdateReport(r1.Downloaded + r2.Downloaded + extra, r1.UpToDate + r2.UpToDate, 0, r1.Errors + r2.Errors);
            log.Info("Pack update done: " + rep.Downloaded + " new, " + rep.UpToDate + " already up to date" +
                     (rep.Errors > 0 ? ", " + rep.Errors + " failed" : "") + ".");
            try { PackIndex.Build(packRoot).Save(Path.Combine(packRoot, "index.json")); } catch { }
            BeginInvoke(new Action(() =>
            {
                _packInfo.Text = PackStatus.Read(packRoot).Describe();
                if (rep.Errors > 0 && rep.Downloaded == 0 && rep.UpToDate == 0) Say("Pack update failed (" + rep.Errors + " errors) - see log", Color.FromArgb(0xE5, 0x48, 0x4D));
                else if (rep.Downloaded > 0) Say("Pack UPDATED: " + rep.Downloaded + " new, " + rep.UpToDate + " already current", Radix.Green10);
                else if (rep.UpToDate > 0) Say("Pack already up to date (" + rep.UpToDate + " checked)", Radix.Green10);
                else Say("No drivers could be downloaded - check the internet and try again", Color.FromArgb(0xF7, 0x6B, 0x15));
            }));
        }

        RunOutcome Execute()
        {
            var baseDir = AppDomain.CurrentDomain.BaseDirectory;
            var packRoot = Path.Combine(baseDir, "drivers");
            var log = new UiLog(AddLine, Path.Combine(baseDir, "logs"));
            var indexPath = Path.Combine(packRoot, "index.json");
            // Always rescan the INFs: a driver dropped onto the stick is found without rebuilding index.json.
            PackIndex index;
            if (Directory.Exists(packRoot)) index = PackIndex.Build(packRoot);
            else { log.Warn("No drivers folder next to DriverFix.exe; offline pack is empty."); index = new PackIndex(); }
            try { if (Directory.Exists(packRoot)) index.Save(indexPath); } catch { /* read-only stick */ }
            log.Info("Driver pack entries: " + index.Count);
            var machine = MachineScanner.Read();
            log.Info("PC: " + machine.Describe());
            if (_dryRun) return DryRun(log, index, _includeAudio, _includeOther);
            if (_forceInstall) return ForceInstall(log, machine);
            var online = new FallbackOnlineProvider(new CatalogOnlineProvider(log, machine), new WuaOnlineProvider(log));
            var scanner = new WmiDeviceScanner();
            var runner = new FixRunner(scanner, new WifiVerifier(), index,
                new PnpUtil(new ProcessRunner()), online, packRoot, log, null, _includeAudio, _includeOther, scanner);
            return runner.Run();
        }

        /// <summary>Button: copy the whole log to the clipboard so it can be pasted into the chat. The serial number is never in it.</summary>
        void CopyLog()
        {
            var text = LogRedactor.Redact(_log.Text.Trim());
            if (text.Length == 0) { Set("Nothing to copy yet - run Detect PC first", Color.FromArgb(0xF7, 0x6B, 0x15)); return; }
            try { Clipboard.SetText(text); Set("Log copied - paste it into the chat", Radix.Green10); }
            catch (Exception e) { Set("Could not copy the log: " + e.Message, Color.FromArgb(0xE5, 0x48, 0x4D)); }
        }

        /// <summary>Button: open a new GitHub issue with the redacted log filled in. The user's own browser login posts it; the app holds no token.</summary>
        void SendLog()
        {
            var text = LogRedactor.Redact(_log.Text.Trim());
            if (text.Length == 0) { Set("Nothing to send yet - run Detect PC first", Color.FromArgb(0xF7, 0x6B, 0x15)); return; }
            Set("Sending log...", Color.Black);
            Task.Run(() =>
            {
                try
                {
                    var link = LogRelayClient.Send(text);
                    BeginInvoke(new Action(() => Set("Log sent to GitHub: " + link, Radix.Green10)));
                }
                catch (Exception e)
                {
                    // Relay unreachable: fall back to the browser page.
                    BeginInvoke(new Action(() => { Set("Could not send directly (" + e.Message + ") - opening GitHub instead", Color.FromArgb(0xF7, 0x6B, 0x15)); OpenIssuePage(text); }));
                }
            });
        }

        void OpenIssuePage(string text)
        {
            var title = "Log from DriverFix v" + AppInfo.Version + " - " + DateTime.Now.ToString("yyyy-MM-dd HH:mm");
            const int MaxInUrl = 5000;
            var body = text.Length <= MaxInUrl
                ? "```\r\n" + text + "\r\n```"
                : "The log was too long for the link. It has been copied to the clipboard: paste it here (Ctrl+V) inside a code block.";
            try
            {
                if (text.Length > MaxInUrl) Clipboard.SetText(text);
                var url = "https://github.com/" + AppInfo.Repo + "/issues/new?title=" + Uri.EscapeDataString(title) + "&body=" + Uri.EscapeDataString(body);
                System.Diagnostics.Process.Start(url);
                Set(text.Length <= MaxInUrl ? "GitHub page opened - press Submit new issue" : "GitHub page opened - paste the log (Ctrl+V) and submit", Radix.Green10);
            }
            catch (Exception e) { Set("Could not open GitHub: " + e.Message, Color.FromArgb(0xE5, 0x48, 0x4D)); }
        }

        /// <summary>Button: on a PC where the USB WiFi dongle works, copy its driver into the pack and make a zip to publish on GitHub.</summary>
        internal static string SettingsPath => Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "settings.ini");

        void RememberChoices()
        {
            var st = AppSettings.Load(SettingsPath);
            st.SetBool("audio", _audio.Checked); st.SetBool("other", _other.Checked); st.SetBool("autoupdate", _update.Checked);
            st.Save(SettingsPath);
        }

        void SaveUsbDriver()
        {
            SetBusy(true); Set("Saving drivers that work on this PC...", Color.Black);
            Task.Run(() =>
            {
                try
                {
                    var packRoot = PackRoot;
                    var log = new UiLog(AddLine, Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "logs"));
                    var r = new DriverHarvester(new WmiInstalledDriverSource(), new ProcessRunner(), log).Harvest(packRoot);
                    try { PackIndex.Build(packRoot).Save(Path.Combine(packRoot, "index.json")); } catch { }
                    // Upload every zip not sent yet. It goes to a review branch on GitHub; nothing reaches the sticks until it is checked.
                    int up = 0, upFailed = 0;
                    var pubDir = Path.Combine(packRoot, "to-publish");
                    if (Directory.Exists(pubDir))
                        foreach (var zip in Directory.GetFiles(pubDir, "*.zip"))
                        {
                            if (File.Exists(zip + ".uploaded")) continue;
                            try { AddLine("Uploading " + Path.GetFileName(zip) + "..."); DriverUploadClient.Send(zip); File.WriteAllText(zip + ".uploaded", DateTime.Now.ToString("s")); up++; }
                            catch (OperationCanceledException) { throw; }
                            catch (Exception e) { upFailed++; AddLine("WARNING: could not upload " + Path.GetFileName(zip) + ": " + e.Message); }
                        }
                    BeginInvoke(new Action(() =>
                    {
                        _packInfo.Text = PackStatus.Read(packRoot).Describe();
                        if (up > 0 && upFailed == 0) { Set("Uploaded " + up + " driver(s) to GitHub. They will be checked and added for every stick", Radix.Green10); return; }
                        if (upFailed > 0)
                        {
                            Set("Saved, but upload failed - send the zips in to-publish to Claude", Color.FromArgb(0xF7, 0x6B, 0x15));
                            try { System.Diagnostics.Process.Start("explorer.exe", pubDir); } catch { }
                        }
                        else if (r.Skipped > 0) Set("Already saved on this stick", Radix.Green10);
                        else if (r.Failed > 0) Set("Could not save the driver - see log", Color.FromArgb(0xE5, 0x48, 0x4D));
                        else Set("No third-party WiFi, touchpad, Bluetooth or audio driver found on this PC", Color.FromArgb(0xF7, 0x6B, 0x15));
                    }));
                }
                catch (OperationCanceledException) { AddLine("Stopped."); BeginInvoke(new Action(() => Set("Stopped", Color.FromArgb(0xF7, 0x6B, 0x15)))); }
                catch (Exception e) { AddLine("Save driver error: " + e.Message); BeginInvoke(new Action(() => Set("Save driver failed - see log", Color.FromArgb(0xE5, 0x48, 0x4D)))); }
                BeginInvoke(new Action(() => SetBusy(false)));
            });
        }

        bool _dryRun;
        internal static bool ForceInstallFlag;
        bool _forceInstall => ForceInstallFlag;

        /// <summary>TEST: real catalog download + pnputil install for the CURRENT WiFi adapter, even though it works.</summary>
        static RunOutcome ForceInstall(ILog log, MachineInfo machine)
        {
            log.Info("INSTALL TEST: downloading and installing the driver for the current WiFi adapter.");
            var devs = new WmiDeviceScanner().ScanWifiPresent();
            if (devs.Count == 0) { log.Warn("No WiFi adapter found."); return RunOutcome.NoWifiHardware; }
            var online = new CatalogOnlineProvider(log, machine);
            var pnp = new PnpUtil(new ProcessRunner());
            var ok = false;
            foreach (var d in devs)
            {
                log.Info("Adapter: " + d.Name + " | " + (d.HardwareIds.Count > 0 ? d.HardwareIds[0] : "-"));
                var work = Path.Combine(Path.GetTempPath(), "wififix_test_" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(work);
                var folder = online.Download(d, work);
                if (folder == null) { log.Warn("Download step FAILED: no driver folder."); continue; }
                var infs = Directory.GetFiles(folder, "*.inf", SearchOption.AllDirectories);
                log.Info("Download + extract OK: " + infs.Length + " INF file(s).");
                foreach (var inf in infs)
                {
                    var r = pnp.Install(inf);
                    log.Info("  pnputil " + Path.GetFileName(inf) + " -> " + r);
                    if (r != InstallResult.Failed) ok = true;
                }
            }
            log.Info(ok ? "INSTALL TEST PASSED." : "INSTALL TEST: no INF installed.");
            return ok ? RunOutcome.Fixed : RunOutcome.NotFixed;
        }

        /// <summary>Scan and report only. Installs nothing, downloads nothing.</summary>
        static RunOutcome DryRun(ILog log, PackIndex index, bool includeAudio, bool includeOther)
        {
            log.Info("TEST ONLY - nothing will be installed.");
            var devices = new WmiDeviceScanner().Scan();
            log.Info("Devices with problems: " + devices.Count);
            var missing = 0;
            foreach (var d in devices)
            {
                var isWifi = DeviceFilter.IsMissingWifi(d, index);
                var isAudio = includeAudio && !isWifi && DeviceFilter.IsMissingAudio(d, index);
                var isOther = includeOther && !isWifi && !isAudio && DeviceFilter.IsMissingOther(d, index);
                var wanted = isWifi || isAudio || isOther;
                if (wanted) missing++;
                log.Info("  [" + (isWifi ? "MISSING WIFI" : isAudio ? "MISSING AUDIO" : isOther ? "MISSING OTHER" : "other") + "] code " + d.ProblemCode + ": " + d.Name +
                         " | " + (d.HardwareIds.Count > 0 ? d.HardwareIds[0] : "-") +
                         (wanted ? " | pack match: " + (index.FindInf(d.AllIds) ?? "none") : ""));
                if (wanted)
                    log.Info("      online catalog would use: " + (new CatalogOnlineProvider(log, MachineScanner.Read()).Probe(d) ?? "nothing found"));
            }
            var ver = new WifiVerifier();
            log.Info("WiFi adapter present: " + ver.AnyWifiAdapterPresent());
            log.Info("Internet reachable: " + new WuaOnlineProvider(log).HasInternet());
            return missing > 0 ? RunOutcome.NotFixed : (ver.AnyWifiAdapterPresent() ? RunOutcome.AlreadyWorking : RunOutcome.NoWifiHardware);
        }

        void Finish(RunOutcome o)
        {
            switch (o)
            {
                case RunOutcome.Fixed: Set(_includeAudio || _includeOther ? "Done - drivers installed" : "WiFi working", Radix.Green10); break;
                case RunOutcome.FixedRebootNeeded: Set("Driver installed - restart the PC", Color.FromArgb(0xF7, 0x6B, 0x15)); break;
                case RunOutcome.AlreadyWorking: Set("WiFi already working - nothing to do", Radix.Green10); break;
                case RunOutcome.NoWifiHardware: Set("No WiFi hardware found", Color.FromArgb(0xF7, 0x6B, 0x15)); break;
                case RunOutcome.Stopped: Set("Stopped by you - click Detect PC to start again", Color.FromArgb(0xF7, 0x6B, 0x15)); break;
                default: Set("Not fixed - get internet (LAN cable, tether or USB WiFi) and run again (see log)", Color.FromArgb(0xE5, 0x48, 0x4D)); break;
            }
        }

        void Set(string text, Color c) { _banner.Text = text; _banner.ForeColor = c; }
    }

    /// <summary>Radix Themes colour scale (slate + green, light mode) and a flat rounded button style.</summary>
    static class Radix
    {
        public static readonly Color Slate1 = Color.FromArgb(0xFC, 0xFC, 0xFD), Slate4 = Color.FromArgb(0xE8, 0xE8, 0xEC),
            Slate5 = Color.FromArgb(0xE0, 0xE1, 0xE6), Slate11 = Color.FromArgb(0x60, 0x64, 0x6C), Slate12 = Color.FromArgb(0x1C, 0x20, 0x24),
            Green9 = Color.FromArgb(0x30, 0xA4, 0x6C), Green10 = Color.FromArgb(0x2B, 0x9A, 0x66);

        public static void Style(Button b, Color back, Color fore, Color hover)
        {
            b.FlatStyle = FlatStyle.Flat; b.FlatAppearance.BorderSize = 0; b.UseVisualStyleBackColor = false;
            b.BackColor = back; b.ForeColor = fore; b.Cursor = Cursors.Hand;
            b.FlatAppearance.MouseOverBackColor = hover; b.FlatAppearance.MouseDownBackColor = hover;
            b.SizeChanged += (s, e) => Round(b, 8);
            Round(b, 8);
        }

        static void Round(Control c, int r)
        {
            if (c.Width < 2 * r || c.Height < 2 * r) return;
            var p = new System.Drawing.Drawing2D.GraphicsPath(); var d = r * 2;
            p.AddArc(0, 0, d, d, 180, 90); p.AddArc(c.Width - d, 0, d, d, 270, 90);
            p.AddArc(c.Width - d, c.Height - d, d, d, 0, 90); p.AddArc(0, c.Height - d, d, d, 90, 90); p.CloseAllFigures();
            c.Region = new Region(p);
        }
    }

    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            // Never crash silently: write any unexpected error to logs\crash.log and tell the user.
            Action<Exception> report = ex =>
            {
                try
                {
                    var dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "logs");
                    Directory.CreateDirectory(dir);
                    File.AppendAllText(Path.Combine(dir, "crash.log"), DateTime.Now + " v" + AppInfo.Version + "\r\n" + ex + "\r\n\r\n");
                }
                catch { }
            };
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += (s, e) => { report(e.Exception); MessageBox.Show("DriverFix hit an error: " + e.Exception.Message + "\r\nSaved to logs\\crash.log", "WifiFix"); };
            AppDomain.CurrentDomain.UnhandledException += (s, e) => report(e.ExceptionObject as Exception ?? new Exception("unknown"));
            var dry = Array.IndexOf(args, "/dryrun") >= 0;
            MainForm.ForceInstallFlag = Array.IndexOf(args, "/forceinstall") >= 0;
            // Checkbox choices: a command-line flag wins, else what the technician chose last time, else on.
            var saved = AppSettings.Load(MainForm.SettingsPath);
            var audio = Array.IndexOf(args, "/noaudio") >= 0 ? false : saved.GetBool("audio") ?? true;
            var autoUpdate = Array.IndexOf(args, "/noupdate") >= 0 ? false : saved.GetBool("autoupdate") ?? true;
            var other = Array.IndexOf(args, "/noother") >= 0 ? false : saved.GetBool("other") ?? true;
            Application.Run(new MainForm(dry || MainForm.ForceInstallFlag || Array.IndexOf(args, "/auto") >= 0, dry, audio, autoUpdate, other));
        }
    }
}
