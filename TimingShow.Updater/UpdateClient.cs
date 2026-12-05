using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json;

namespace TimingShow.Update
{
    internal static class UpdateClient
    {
        private const int RequestTimeoutMs = 20000;
        private const int DownloadTimeoutMs = 60000;
        private const string UserAgent = "TimingShow-Updater";

        private static readonly string[] TrustedHosts = { "github.com", "githubusercontent.com" };

        internal static Action<string> Trace;

        static UpdateClient()
        {
            try
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            }
            catch (NotSupportedException)
            {
            }
        }

        public static string FetchRepository(string url)
        {
            Stopwatch elapsed = Stopwatch.StartNew();
            HttpWebRequest request = CreateRequest(AppendCacheBuster(url), RequestTimeoutMs);
            request.Accept = "application/json";
            try
            {
                using (WebResponse response = request.GetResponse())
                {
                    ValidateResponse(response);
                    using (Stream stream = response.GetResponseStream())
                    using (StreamReader reader = new StreamReader(stream, Encoding.UTF8))
                    {
                        string json = reader.ReadToEnd();
                        TraceLine("Repository response: " + DescribeResponse(response) + ", " + json.Length + " chars, content-length " + response.ContentLength + ", " + elapsed.ElapsedMilliseconds + " ms.");
                        return json;
                    }
                }
            }
            catch (Exception e)
            {
                TraceLine("Repository request failed after " + elapsed.ElapsedMilliseconds + " ms: " + e.Message);
                throw;
            }
        }

        public static UpdateRelease FindRelease(string json, string id, Version currentVersion, GameVersion gameVersion, string skippedVersion, bool allowDowngrade, out string skippedForGame, out string skippedByUser)
        {
            skippedForGame = null;
            skippedByUser = null;
            Version skipped = null;
            bool hasSkipped = !string.IsNullOrEmpty(skippedVersion) && TryParseVersion(skippedVersion, out skipped);
            UpdateManifest manifest = JsonConvert.DeserializeObject<UpdateManifest>(json);
            if (manifest == null || manifest.Releases == null)
                throw new InvalidDataException("Repository.json does not contain a Releases list.");

            TraceLine("Manifest lists " + manifest.Releases.Length + " release entries; looking for " + id + " " + (allowDowngrade ? "different from " : "newer than ") + currentVersion + " for game " + gameVersion + ".");
            foreach (UpdateRelease release in manifest.Releases)
            {
                if (release == null) continue;
                if (!string.Equals(release.Id, id, StringComparison.OrdinalIgnoreCase))
                {
                    TraceLine("Skipped " + release.Id + " " + release.Version + ": different id.");
                    continue;
                }

                Version candidate;
                if (!TryParseVersion(release.Version, out candidate))
                {
                    TraceLine("Skipped " + release.Id + " " + release.Version + ": version not parseable.");
                    continue;
                }
                if (candidate == currentVersion)
                {
                    TraceLine("Skipped " + release.Id + " " + release.Version + ": already installed.");
                    continue;
                }
                if (candidate < currentVersion && !allowDowngrade)
                {
                    TraceLine("Skipped " + release.Id + " " + release.Version + ": older than " + currentVersion + ".");
                    continue;
                }
                if (hasSkipped && candidate == skipped)
                {
                    TraceLine("Skipped " + release.Id + " " + release.Version + ": skipped by the user.");
                    if (skippedByUser == null) skippedByUser = release.Version;
                    continue;
                }

                GameVersionConstraint constraint;
                if (!GameVersionConstraint.TryParse(release.GameVersion, out constraint))
                    throw new InvalidDataException("Release " + release.Version + " has an invalid GameVersion: " + release.GameVersion + ".");
                if (!gameVersion.IsEmpty && !constraint.IsSatisfiedBy(gameVersion))
                {
                    TraceLine("Skipped " + release.Id + " " + release.Version + ": requires game " + constraint + ", current " + gameVersion + ".");
                    if (skippedForGame == null) skippedForGame = release.Version + " requires game " + constraint;
                    continue;
                }

                if (string.IsNullOrEmpty(release.DownloadUrl))
                    throw new InvalidDataException("Release " + release.Version + " has no DownloadUrl.");
                if (string.IsNullOrEmpty(release.Sha256))
                {
                    if (!SkipChecksumEnabled)
                        throw new InvalidDataException("Release " + release.Version + " has no Sha256 checksum.");
                    TraceLine("Release " + release.Version + " has no Sha256 checksum; verification is disabled by debug settings.");
                }
                if (release.Size <= 0)
                    throw new InvalidDataException("Release " + release.Version + " has no Size.");
                TraceLine("Selected " + release.Version + ": size " + release.Size + ", sha256 " + release.Sha256 + ".");
                return release;
            }
            TraceLine(allowDowngrade ? "No different release found." : "No release newer than " + currentVersion + ".");
            return null;
        }

        public static void Download(UpdateRelease release, string destination, Action<float> onProgress, Func<bool> isCancelled)
        {
            Uri uri = ValidateUrl(release.DownloadUrl);
            TraceLine("Downloading " + uri + " to " + destination + " (expected " + release.Size + " bytes).");
            Stopwatch elapsed = Stopwatch.StartNew();
            int milestone = -1;
            Action<float> progress = null;
            if (onProgress != null)
            {
                progress = value =>
                {
                    int next = Math.Min(4, (int)(value * 4f));
                    if (next > milestone)
                    {
                        milestone = next;
                        TraceLine("Download progress: " + Math.Round(value * 100f) + "%.");
                    }
                    onProgress(value);
                };
            }

            HttpWebRequest request = CreateRequest(uri, DownloadTimeoutMs);
            request.Accept = "application/octet-stream";
            try
            {
                using (WebResponse response = request.GetResponse())
                {
                    ValidateResponse(response);
                    TraceLine("Package response: " + DescribeResponse(response) + ", content-length " + response.ContentLength + ".");
                    long expected = release.Size > 0 ? release.Size : response.ContentLength;
                    byte[] package = ReadAll(response, release.Size, expected, progress, isCancelled);
                    using (SHA256 sha = SHA256.Create())
                    {
                        string actual = ToHex(sha.ComputeHash(package));
                        if (SkipChecksumEnabled)
                        {
                            TraceLine("Received " + package.Length + " bytes in " + elapsed.ElapsedMilliseconds + " ms; SHA-256 " + actual + " (verification disabled).");
                            TraceLine("SHA-256 verification is disabled by debug settings.");
                        }
                        else
                        {
                            TraceLine("Received " + package.Length + " bytes in " + elapsed.ElapsedMilliseconds + " ms; SHA-256 " + actual + ".");
                            if (!string.Equals(actual, release.Sha256.Trim(), StringComparison.OrdinalIgnoreCase))
                                throw new InvalidDataException("SHA-256 mismatch: expected " + release.Sha256 + ", got " + actual + ".");
                            TraceLine("SHA-256 matches the repository entry.");
                        }
                    }
                    File.WriteAllBytes(destination, package);
                }
            }
            catch (OperationCanceledException)
            {
                TraceLine("Download cancelled after " + elapsed.ElapsedMilliseconds + " ms.");
                throw;
            }
            catch (Exception e)
            {
                TraceLine("Download failed after " + elapsed.ElapsedMilliseconds + " ms: " + e.Message);
                throw;
            }
        }

        private static byte[] ReadAll(WebResponse response, long expectedSize, long progressTotal, Action<float> onProgress, Func<bool> isCancelled)
        {
            using (Stream input = response.GetResponseStream())
            using (MemoryStream buffer = new MemoryStream())
            {
                byte[] chunk = new byte[81920];
                long received = 0;
                int read;
                while ((read = input.Read(chunk, 0, chunk.Length)) > 0)
                {
                    if (isCancelled != null && isCancelled()) throw new OperationCanceledException();
                    buffer.Write(chunk, 0, read);
                    received += read;
                    if (expectedSize > 0 && received > expectedSize)
                        throw new InvalidDataException("Downloaded package is larger than the repository entry states.");
                    if (onProgress != null && progressTotal > 0)
                        onProgress(Math.Min(1f, (float)((double)received / progressTotal)));
                }

                if (expectedSize > 0 && received != expectedSize)
                    throw new InvalidDataException("Downloaded package size " + received + " does not match the repository entry " + expectedSize + ".");
                return buffer.ToArray();
            }
        }

        public static Uri ValidateUrl(string url)
        {
            Uri uri;
            if (string.IsNullOrEmpty(url) || !Uri.TryCreate(url, UriKind.Absolute, out uri))
                throw new InvalidDataException("Invalid update URL: " + url);
            if (uri.Scheme != Uri.UriSchemeHttps && !(SkipTlsValidationEnabled && uri.Scheme == Uri.UriSchemeHttp))
                throw new InvalidDataException("Update URL must use HTTPS: " + url);
            if (!HasCustomUrl && !IsTrustedHost(uri.Host))
                throw new InvalidDataException("Untrusted update host: " + uri.Host);
            return uri;
        }

        public static bool TryParseVersion(string text, out Version version)
        {
            version = null;
            if (string.IsNullOrEmpty(text)) return false;
            return Version.TryParse(text.Trim().TrimStart('v', 'V'), out version);
        }

        public static string ToHex(byte[] bytes)
        {
            if (bytes == null || bytes.Length == 0) return string.Empty;
            StringBuilder builder = new StringBuilder(bytes.Length * 2);
            for (int i = 0; i < bytes.Length; i++) builder.Append(bytes[i].ToString("X2"));
            return builder.ToString();
        }

        private static bool HasCustomUrl
        {
            get
            {
                Settings settings = ModContext.Settings;
                return settings != null && settings.Update_Channel == Settings.UpdateChannelCustom && !string.IsNullOrWhiteSpace(settings.Update_SourceUrl);
            }
        }

        private static bool SkipChecksumEnabled
        {
            get
            {
                Settings settings = ModContext.Settings;
                return settings != null && settings.Debug_SkipUpdateChecksum;
            }
        }

        private static bool SkipTlsValidationEnabled
        {
            get
            {
                Settings settings = ModContext.Settings;
                return settings != null && settings.Debug_SkipTlsValidation;
            }
        }

        private static bool IsTrustedHost(string host)
        {
            foreach (string trusted in TrustedHosts)
            {
                if (string.Equals(host, trusted, StringComparison.OrdinalIgnoreCase)) return true;
                if (host.EndsWith("." + trusted, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        private static void ValidateResponse(WebResponse response)
        {
            if (response.ResponseUri != null && !HasCustomUrl && !IsTrustedHost(response.ResponseUri.Host))
                throw new InvalidDataException("Request was redirected to an untrusted host: " + response.ResponseUri.Host);
        }

        private static IWebProxy ResolveProxy()
        {
            Settings settings = ModContext.Settings;
            if (settings == null || !settings.Update_UseProxy) return null;
            string url = settings.Update_ProxyUrl;
            if (string.IsNullOrWhiteSpace(url)) return null;
            url = url.Trim();
            Uri uri;
            if (!Uri.TryCreate(url, UriKind.Absolute, out uri) || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) || string.IsNullOrEmpty(uri.Host))
                throw new InvalidDataException("The proxy address is not a valid HTTP proxy: " + url + ".");
            int port = uri.IsDefaultPort ? 80 : uri.Port;
            WebProxy proxy = new WebProxy(uri.Host, port);
            if (!string.IsNullOrEmpty(uri.UserInfo))
            {
                string[] parts = uri.UserInfo.Split(new[] { ':' }, 2);
                proxy.Credentials = new NetworkCredential(Uri.UnescapeDataString(parts[0]), parts.Length > 1 ? Uri.UnescapeDataString(parts[1]) : string.Empty);
            }
            TraceLine("Using HTTP proxy " + uri.Host + ":" + port + ".");
            return proxy;
        }

        private static string AppendCacheBuster(string url)
        {
            string separator = url.IndexOf('?') >= 0 ? "&" : "?";
            return url + separator + "t=" + DateTime.UtcNow.Ticks;
        }

        private static HttpWebRequest CreateRequest(string url, int timeoutMs)
        {
            return CreateRequest(ValidateUrl(url), timeoutMs);
        }

        private static HttpWebRequest CreateRequest(Uri uri, int timeoutMs)
        {
            TraceLine("HTTP GET " + uri + " (timeout " + timeoutMs + " ms, user agent " + UserAgent + ").");
            HttpWebRequest request = (HttpWebRequest)WebRequest.Create(uri);
            request.Method = "GET";
            request.Timeout = timeoutMs;
            request.ReadWriteTimeout = timeoutMs;
            request.UserAgent = UserAgent;
            request.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            IWebProxy proxy = ResolveProxy();
            if (proxy != null) request.Proxy = proxy;
            if (SkipTlsValidationEnabled)
            {
                request.ServerCertificateValidationCallback = (sender, certificate, chain, errors) => true;
                TraceLine("TLS certificate validation is disabled by debug settings.");
            }
            return request;
        }

        private static string DescribeResponse(WebResponse response)
        {
            HttpWebResponse http = response as HttpWebResponse;
            string status = http == null ? "unknown status" : (int)http.StatusCode + " " + http.StatusDescription;
            string finalUrl = response.ResponseUri == null ? "unknown url" : response.ResponseUri.ToString();
            return status + " from " + finalUrl;
        }

        private static void TraceLine(string message)
        {
            Action<string> trace = Trace;
            if (trace != null) trace(message);
        }
    }
}
