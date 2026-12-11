using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace AlapMirroring
{
    sealed class ProcResult
    {
        public int ExitCode;
        public string Output = "";
        public bool TimedOut;
        public string StartError;

        public bool Ok { get { return !TimedOut && StartError == null && ExitCode == 0; } }
    }

    static class ProcRunner
    {
        public static Task<ProcResult> RunAsync(string exe, string args, int timeoutMs, IDictionary<string, string> env)
        {
            return Task.Run(() => Run(exe, args, timeoutMs, env));
        }

        static ProcResult Run(string exe, string args, int timeoutMs, IDictionary<string, string> env)
        {
            var result = new ProcResult();
            var sb = new StringBuilder();
            var gate = new object();
            // Not disposed on purpose: late DataReceived callbacks may still Set() them after we return.
            var outDone = new ManualResetEvent(false);
            var errDone = new ManualResetEvent(false);

            var psi = new ProcessStartInfo(exe, args)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };
            if (env != null)
                foreach (var kv in env) psi.EnvironmentVariables[kv.Key] = kv.Value;

            using (var p = new Process { StartInfo = psi })
            {
                p.OutputDataReceived += (s, e) => { if (e.Data == null) outDone.Set(); else lock (gate) sb.AppendLine(e.Data); };
                p.ErrorDataReceived += (s, e) => { if (e.Data == null) errDone.Set(); else lock (gate) sb.AppendLine(e.Data); };

                try
                {
                    p.Start();
                }
                catch (Win32Exception ex)
                {
                    result.StartError = ex.Message;
                    return result;
                }

                p.BeginOutputReadLine();
                p.BeginErrorReadLine();

                if (p.WaitForExit(timeoutMs))
                {
                    result.ExitCode = p.ExitCode;
                }
                else
                {
                    result.TimedOut = true;
                    result.ExitCode = -1;
                    try { p.Kill(); }
                    catch (InvalidOperationException) { /* already exited between checks */ }
                    catch (Win32Exception) { /* access denied / exiting */ }
                }

                // A forked adb server can keep the pipe open; cap the wait for trailing output.
                WaitHandle.WaitAll(new WaitHandle[] { outDone, errDone }, 1500);
                lock (gate) result.Output = sb.ToString().Trim();
            }
            return result;
        }

        public static string Quote(string arg)
        {
            if (arg.Length > 0 && arg.IndexOfAny(new[] { ' ', '\t', '"' }) < 0) return arg;
            return "\"" + arg.Replace("\"", "\\\"") + "\"";
        }

        public static string JoinArgs(IEnumerable<string> args)
        {
            var parts = new List<string>();
            foreach (var a in args) parts.Add(Quote(a));
            return string.Join(" ", parts.ToArray());
        }
    }
}
