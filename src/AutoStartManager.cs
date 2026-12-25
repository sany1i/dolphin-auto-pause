using System;
using System.Diagnostics;

namespace DolphinAutoPause
{
    public static class AutoStartManager
    {
        public const string TaskName = "DolphinAutoPause";

        public static bool IsEnabled()
        {
            string output;
            int exitCode = RunSchtasks(string.Format("/Query /TN \"{0}\"", TaskName), out output);
            return exitCode == 0;
        }

        public static bool SetEnabled(bool enable, string exePath, out string errorMessage)
        {
            errorMessage = string.Empty;
            string output;
            if (enable)
            {
                string tr = string.Format("\\\"{0}\\\" --minimized", exePath);
                string args = string.Format("/Create /TN \"{0}\" /TR \"{1}\" /SC ONLOGON /RL HIGHEST /F", TaskName, tr);
                int code = RunSchtasks(args, out output);
                if (code != 0)
                {
                    errorMessage = string.IsNullOrEmpty(output) ? string.Format("schtasks 退出码 {0}", code) : output.Trim();
                    return false;
                }
                return true;
            }
            else
            {
                int code = RunSchtasks(string.Format("/Delete /TN \"{0}\" /F", TaskName), out output);
                if (code != 0)
                {
                    // If task does not exist, treat disable as succeeded.
                    if (!IsEnabled())
                    {
                        return true;
                    }
                    errorMessage = string.IsNullOrEmpty(output) ? string.Format("schtasks 退出码 {0}", code) : output.Trim();
                    return false;
                }
                return true;
            }
        }

        private static int RunSchtasks(string arguments, out string combinedOutput)
        {
            combinedOutput = string.Empty;
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = "schtasks.exe";
                psi.Arguments = arguments;
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;

                using (Process proc = Process.Start(psi))
                {
                    if (proc == null)
                    {
                        return -1;
                    }
                    string stdout = proc.StandardOutput.ReadToEnd();
                    string stderr = proc.StandardError.ReadToEnd();
                    proc.WaitForExit(10000);
                    combinedOutput = (stdout + "\n" + stderr).Trim();
                    return proc.ExitCode;
                }
            }
            catch (Exception ex)
            {
                combinedOutput = ex.Message;
                return -1;
            }
        }
    }
}
