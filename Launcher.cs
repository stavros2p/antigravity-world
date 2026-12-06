using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace AntigravityWorldLauncher
{
    internal static class Program
    {
        private static readonly string[] EmbeddedFiles = new[]
        {
            "Start-AntigravityWorld.ps1",
            "index.html",
            "relay-server.ps1",
            "world.ico"
        };

        private static bool ExtractEmbeddedRuntime(string targetDir)
        {
            Assembly asm = Assembly.GetExecutingAssembly();
            string stampPath = Path.Combine(targetDir, ".bundle_stamp");
            FileInfo exeInfo = new FileInfo(asm.Location);
            string expectedStamp = exeInfo.Length + ":" + exeInfo.LastWriteTimeUtc.Ticks;

            bool needsExtract = !File.Exists(Path.Combine(targetDir, "Start-AntigravityWorld.ps1"))
                || !File.Exists(Path.Combine(targetDir, "index.html"))
                || !File.Exists(stampPath)
                || File.ReadAllText(stampPath).Trim() != expectedStamp;

            if (!needsExtract) return true;

            Directory.CreateDirectory(targetDir);
            foreach (string resName in EmbeddedFiles)
            {
                using (Stream s = asm.GetManifestResourceStream(resName))
                {
                    if (s == null) continue;
                    string outPath = Path.Combine(targetDir, resName);
                    using (FileStream fs = File.Create(outPath))
                    {
                        s.CopyTo(fs);
                    }
                }
            }
            if (File.Exists(Path.Combine(targetDir, "Start-AntigravityWorld.ps1"))
                && File.Exists(Path.Combine(targetDir, "index.html")))
            {
                File.WriteAllText(stampPath, expectedStamp);
                return true;
            }
            return false;
        }

        [STAThread]
        private static int Main(string[] args)
        {
            try
            {
                string baseDir = AppDomain.CurrentDomain.BaseDirectory;
                string workDir = baseDir;
                string psScript = Path.Combine(baseDir, "Start-AntigravityWorld.ps1");
                string htmlFile = Path.Combine(baseDir, "index.html");

                if (!File.Exists(psScript) || !File.Exists(htmlFile))
                {
                    string appDir = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                        "AntigravityWorld",
                        "app"
                    );
                    if (!ExtractEmbeddedRuntime(appDir))
                    {
                        MessageBox.Show(
                            "Could not locate or unpack Antigravity World runtime files.",
                            "Antigravity World",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Error
                        );
                        return 1;
                    }
                    workDir = appDir;
                    psScript = Path.Combine(appDir, "Start-AntigravityWorld.ps1");
                }

                string extraArgs = (args != null && args.Length > 0) ? (" " + string.Join(" ", args)) : "";
                bool smoke = Array.Exists(args ?? new string[0], a => string.Equals(a, "-SmokeTest", StringComparison.OrdinalIgnoreCase));

                var psi = new ProcessStartInfo
                {
                    FileName = "powershell.exe",
                    Arguments = "-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"" + psScript + "\"" + extraArgs,
                    WorkingDirectory = workDir,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = smoke,
                    RedirectStandardError = smoke
                };

                var proc = Process.Start(psi);
                if (smoke && proc != null)
                {
                    string outTxt = proc.StandardOutput.ReadToEnd();
                    string errTxt = proc.StandardError.ReadToEnd();
                    proc.WaitForExit();
                    if (!string.IsNullOrEmpty(outTxt)) Console.Write(outTxt);
                    if (!string.IsNullOrEmpty(errTxt)) Console.Error.Write(errTxt);
                    return proc.ExitCode;
                }
                return 0;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Failed to launch Antigravity World:\n" + ex.Message, "Antigravity World", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 1;
            }
        }
    }
}
