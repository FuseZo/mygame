using System;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace GitHubAutoSync
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            // 1. GIT_ASKPASS callback mode (invoked by git.exe in background)
            if (Environment.GetEnvironmentVariable("GH_SYNC_ASKPASS_MODE") == "1")
            {
                return SyncEngine.HandleAskPass(args.Length > 0 ? args[0] : "");
            }

            // 2. Headless CLI mode (--sync) for Windows Task Scheduler
            if (args.Length >= 1 && (args[0] == "--sync" || args[0] == "--headless"))
            {
                try { Console.OutputEncoding = Encoding.UTF8; } catch { }
                string configPath = SyncEngine.DefaultConfigPath;
                if (args.Length >= 3 && args[1] == "--config")
                {
                    configPath = Path.GetFullPath(args[2]);
                }

                bool createdNew;
                AppConfig cfg = SyncEngine.LoadOrCreateConfig(configPath, out createdNew);
                if (createdNew)
                {
                    Console.WriteLine("Created default config file at: " + configPath);
                    Console.WriteLine("Please configure github_token via the GUI or config.json.");
                    return 1;
                }

                SyncSummary summary = SyncEngine.RunSync(
                    cfg,
                    line => Console.WriteLine(line),
                    null,
                    null);

                return summary.Success ? 0 : 1;
            }

            // 3. GUI Dashboard + System Tray Indicator mode
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
            return 0;
        }
    }
}
