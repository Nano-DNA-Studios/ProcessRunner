using NLog;
using System;
using System.IO;
using System.Diagnostics;
using System.Collections.Concurrent;

namespace NanoDNA.ProcessRunner
{
    /// <summary>
    /// Caches resolved system application paths and provides thread-safe lookups for application availability.
    /// </summary>
    public static class ApplicationCache
    {
        /// <summary>
        /// Instance of the Class Logger for the class.
        /// </summary>
        private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

        /// <summary>
        /// Thread-safe cache mapping normalized application names to their resolved executable paths.
        /// </summary>
        private static readonly ConcurrentDictionary<string, string> _AvailableApplications = new ConcurrentDictionary<string, string>();

        /// <summary>
        /// Removes all cached application entries.
        /// </summary>
        public static void Clear() => _AvailableApplications.Clear();

        /// <summary>
        /// Checks whether the specified application is available on the system, using the cache before resolving via the OS.
        /// </summary>
        /// <param name="applicationName">Name of the application to check.</param>
        /// <returns><see langword="true"/> if the application is cached or can be resolved to an existing path; otherwise, <see langword="false"/>.</returns>
        public static bool IsApplicationAvailable(string applicationName) => TryGetApplicationPath(applicationName, out _);

        /// <summary>
        /// Removes a single application entry from the cache if it is present.
        /// </summary>
        /// <param name="applicationName">Cached key of the application to remove.</param>
        /// <returns><see langword="true"/> if the entry was removed from the cache; otherwise, <see langword="false"/>.</returns>
        public static bool Invalidate(string applicationName)
        {
            if (_AvailableApplications.ContainsKey(applicationName))
                return _AvailableApplications.TryRemove(applicationName, out _);

            return _AvailableApplications.ContainsKey(applicationName);
        }

        /// <summary>
        /// Gets the resolved executable path for the specified application, checking the cache first and caching newly resolved paths.
        /// </summary>
        /// <param name="applicationName">Name of the application to resolve.</param>
        /// <param name="resolvedPath">When this method returns, contains the resolved executable path if found; otherwise, <see langword="null"/>.</param>
        /// <returns><see langword="true"/> if the application path was found in the cache or resolved from the system; otherwise, <see langword="false"/>.</returns>
        public static bool TryGetApplicationPath(string applicationName, out string? resolvedPath)
        {
            Logger.Trace("Verifying if Application is available");

            resolvedPath = null;

            if (string.IsNullOrWhiteSpace(applicationName))
                return false;

            string normalizedName = applicationName.Trim();

            if (_AvailableApplications.TryGetValue(normalizedName, out resolvedPath))
            {
                Logger.Trace($"Resolved Application {normalizedName} from Cache");
                return true;
            }

            if (!TryResolveApplicationPath(normalizedName, out resolvedPath) || string.IsNullOrWhiteSpace(resolvedPath))
            {
                Logger.Debug($"Could not resolve application {normalizedName}");
                resolvedPath = null;
                return false;
            }

            Logger.Debug($"Caching {normalizedName} : {resolvedPath}");
            _AvailableApplications[normalizedName] = resolvedPath;

            return true;
        }

        /// <summary>
        /// Attempts to resolve the executable path for an application using the OS lookup utility (<c>where</c> on Windows, <c>which</c> on Unix).
        /// </summary>
        /// <param name="applicationName">Name of the application to look up.</param>
        /// <param name="resolvedPath">When this method returns, contains the standard output path read from the lookup utility, or <see cref="string.Empty"/> if the lookup process failed to start.</param>
        /// <returns><see langword="true"/> if the lookup exited with code 0 and the resolved file exists; otherwise, <see langword="false"/>.</returns>
        private static bool TryResolveApplicationPath(string applicationName, out string resolvedPath)
        {
            Logger.Trace("Trying to resolve application path");

            ProcessStartInfo startInfo = new ProcessStartInfo
            {
                FileName = OperatingSystem.IsWindows() ? "where" : "which",
                Arguments = applicationName,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false
            };

            using (Process? process = Process.Start(startInfo))
            {
                if (process == null)
                {
                    resolvedPath = string.Empty;
                    return false;
                }

                process.WaitForExit();

                resolvedPath = process.StandardOutput.ReadToEnd();

                Logger.Trace($"Resolved Application Path : {applicationName} : {resolvedPath}");

                return process.ExitCode == 0 && File.Exists(resolvedPath);
            }
        }
    }
}
