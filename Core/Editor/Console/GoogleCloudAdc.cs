using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Google.MiniJSON;
using UnityEngine;

namespace RiseOn.Firebase.Editor {
    internal sealed class GoogleCloudAdc {
        private sealed class AdcException : InvalidOperationException {
            internal AdcException(string message) : base(message) { }
        }

        internal const string Login = "gcloud auth application-default login";
        internal const string MissingCli = "Google Cloud CLI is not installed or not on PATH. Install gcloud, then refresh.";
        internal const string MissingLogin = "ADC is not signed in or could not refresh. Run gcloud auth application-default login, then refresh.";
        internal const string InvalidToken = "Google rejected the ADC token. Run gcloud auth application-default login, then refresh.";
        internal const string Permission = "Google denied ADC access. Check Firebase Cloud Messaging API Admin (cloudmessaging.messages.create) and Service Usage Consumer (serviceusage.services.use) on the target project.";

        private static readonly HttpClient http = new(new HttpClientHandler { AllowAutoRedirect = false }) {
            Timeout = TimeSpan.FromSeconds(30)
        };
        private readonly Func<string, Task<(int exitCode, string output, string error)>> run;
        private readonly Func<HttpRequestMessage, Task<HttpResponseMessage>> send;
        private readonly Func<DateTimeOffset> now;
        private readonly SemaphoreSlim gate = new(1, 1);
        private string token, quotaProject;
        private DateTimeOffset expires;

        internal GoogleCloudAdc(Func<string, Task<(int, string, string)>> run = null,
            Func<HttpRequestMessage, Task<HttpResponseMessage>> send = null, Func<DateTimeOffset> now = null) {
            this.run = run ?? RunAsync;
            this.send = send ?? (request => http.SendAsync(request));
            this.now = now ?? (() => DateTimeOffset.UtcNow);
        }

        internal bool IsChecking { get; private set; }
        internal bool IsInstalled { get; private set; }
        internal bool Checked { get; private set; }
        internal string Account { get; private set; }
        internal string Problem { get; private set; }
        internal bool NeedsRefresh(string project) {
            return token == null || quotaProject != project || expires <= now().AddMinutes(1);
        }

        internal async Task RefreshAsync(string project) {
            // Refresh is explicit after signing in or switching accounts.
            token = null;
            try { await GetTokenAsync(project); }
            catch (InvalidOperationException) { }
        }

        internal async Task<(string Bearer, string Account)> GetTokenAsync(string project) {
            await gate.WaitAsync();
            try {
                if (!NeedsRefresh(project)) return (token, Account);
                IsChecking = true;
                Account = null;
                token = null;
                Problem = null;
                var (versionExit, _, _) = await run("--version");
                IsInstalled = versionExit is 0;
                if (!IsInstalled) throw new AdcException(MissingCli);
                if (!Regex.IsMatch(project ?? "", @"\A[a-z][a-z0-9-]{3,62}\z"))
                    throw new AdcException("Verify the target Firebase project before checking ADC.");
                var (exit, output, _) = await run("auth application-default print-access-token");
                if (exit is not 0) throw new AdcException(MissingLogin);
                var bearer = output.Trim();
                if (!Regex.IsMatch(bearer, @"\A[A-Za-z0-9._~+/-]+=*\z")) throw new AdcException(InvalidToken);
                var started = now();
                using var request = new HttpRequestMessage(HttpMethod.Get,
                    "https://oauth2.googleapis.com/tokeninfo?access_token=" + Uri.EscapeDataString(bearer));
                request.Headers.Add("x-goog-user-project", project);
                using var response = await send(request);
                if ((int)response.StatusCode is 403) throw new AdcException(Permission);
                if (!response.IsSuccessStatusCode) throw new AdcException(InvalidToken);
                var json = Json.Deserialize(await response.Content.ReadAsStringAsync()) as Dictionary<string, object>;
                if (json == null || !json.TryGetValue("expires_in", out var remaining) ||
                    !double.TryParse(Convert.ToString(remaining, CultureInfo.InvariantCulture), NumberStyles.Float,
                        CultureInfo.InvariantCulture, out var seconds) || double.IsInfinity(seconds) || double.IsNaN(seconds) || seconds <= 60)
                    throw new AdcException(InvalidToken);
                // Tokeninfo supplies the remaining lifetime, including for already aged tokens.
                expires = started.AddSeconds(Math.Min(seconds, 3600));
                Account = json.TryGetValue("email", out var email) && email is string text && !string.IsNullOrWhiteSpace(text)
                    ? text + " (Google Cloud CLI)" : "gcloud ADC";
                quotaProject = project;
                token = bearer;
                return (token, Account);
            } catch (AdcException error) {
                Problem = error.Message;
                throw new InvalidOperationException(Problem);
            } catch (Exception) {
                Problem = "Google Cloud CLI or tokeninfo could not be reached. Check installation and network, then refresh ADC.";
                throw new InvalidOperationException(Problem);
            } finally {
                Checked = true;
                IsChecking = false;
                gate.Release();
            }
        }

        internal static ProcessStartInfo Command(RuntimePlatform platform, string arguments) {
            var info = platform switch {
                RuntimePlatform.WindowsEditor => new ProcessStartInfo("cmd.exe", $"/d /s /c \"gcloud.cmd {arguments}\""),
                RuntimePlatform.OSXEditor => new ProcessStartInfo("/bin/zsh", $"-lc \"exec gcloud {arguments}\""),
                RuntimePlatform.LinuxEditor => new ProcessStartInfo("/bin/bash", $"-lc \"exec gcloud {arguments}\""),
                _ => throw new PlatformNotSupportedException()
            };
            info.UseShellExecute = false;
            info.CreateNoWindow = true;
            info.RedirectStandardOutput = true;
            info.RedirectStandardError = true;
            info.StandardOutputEncoding = Encoding.UTF8;
            info.StandardErrorEncoding = Encoding.UTF8;
            return info;
        }

        private static async Task<(int, string, string)> RunAsync(string arguments) {
            var platform = Application.platform;
            using var process = new Process { StartInfo = Command(platform, arguments) };
            process.Start();
            var output = process.StandardOutput.ReadToEndAsync();
            var error = process.StandardError.ReadToEndAsync();
            var exited = await Task.Run(() => process.WaitForExit(60000));
            if (!exited) {
                if (platform is RuntimePlatform.WindowsEditor) {
                    using var stop = Process.Start(new ProcessStartInfo("taskkill.exe", $"/pid {process.Id} /T /F") {
                        UseShellExecute = false, CreateNoWindow = true
                    });
                    if (stop != null) await Task.Run(() => stop.WaitForExit());
                } else process.Kill();
                await Task.Run(() => process.WaitForExit());
                throw new TimeoutException();
            }
            return (process.ExitCode, await output, await error);
        }

        internal static ProcessStartInfo SignInCommand(RuntimePlatform platform) {
            return platform switch {
                RuntimePlatform.WindowsEditor => new ProcessStartInfo("cmd.exe", "/k gcloud.cmd auth application-default login") { UseShellExecute = true },
                RuntimePlatform.OSXEditor => new ProcessStartInfo("osascript",
                    "-e \"tell application \\\"Terminal\\\" to do script \\\"gcloud auth application-default login\\\"\" -e \"tell application \\\"Terminal\\\" to activate\""),
                RuntimePlatform.LinuxEditor => new ProcessStartInfo("x-terminal-emulator", "-e gcloud auth application-default login"),
                _ => throw new PlatformNotSupportedException()
            };
        }

        internal static void OpenSignIn() {
            Process.Start(SignInCommand(Application.platform));
        }
    }
}