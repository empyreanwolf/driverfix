namespace WifiFix.Core
{
    public enum InstallResult { Ok, OkRebootNeeded, Failed }

    public class PnpUtil
    {
        readonly IProcessRunner _runner;
        public PnpUtil(IProcessRunner runner) { _runner = runner; }

        /// <summary>Ask Windows to rescan for hardware, so a device whose driver was just uninstalled shows up again.</summary>
        public void RescanHardware() { try { _runner.Run("pnputil", "/scan-devices"); } catch { } }

        /// <summary>Runs a vendor installer silently (e.g. the Realtek audio setup.exe). Exit 0 = ok, 3010 = ok but reboot.</summary>
        public InstallResult RunInstaller(string exeFullPath, string args)
        {
            var r = _runner.Run(exeFullPath, args);
            if (r.ExitCode == 0) return InstallResult.Ok;
            if (r.ExitCode == 3010) return InstallResult.OkRebootNeeded;
            return InstallResult.Failed;
        }

        public InstallResult Install(string infFullPath)
        {
            var r = _runner.Run("pnputil", "/add-driver \"" + infFullPath + "\" /install");
            if (r.ExitCode == 0) return InstallResult.Ok;
            if (r.ExitCode == 3010) return InstallResult.OkRebootNeeded;
            return InstallResult.Failed;
        }
    }
}
