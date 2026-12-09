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
        /// Line-break characters used to split standard output returned by the OS lookup utility into candidate executable paths.
        /// </summary>
        private static readonly char[] SPLIT_CHARACTERS = new char[] { '\r', '\n' };

        /// <summary>
        /// Instance of the Class Logger for the class.
        /// </summary>
        private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

        /// <summary>
        /// Thread-safe cache mapping normalized application names to their resolved executable paths.
        /// </summary>
        private static readonly ConcurrentDictionary<string, string> _AvailableApplications =
            new ConcurrentDictionary<string, string>(
                OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);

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
        /// <param name="applicationName">Name of the application to remove from the cache.</param>
        /// <returns><see langword="true"/> if the entry was removed from the cache; otherwise, <see langword="false"/>.</returns>
        public static bool Invalidate(string applicationName)
        {
            if (string.IsNullOrWhiteSpace(applicationName))
                return false;

            return _AvailableApplications.TryRemove(applicationName.Trim(), out _);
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
        /// Attempts to resolve the executable path for an application by checking rooted Windows paths directly or invoking the OS lookup utility (<c>where</c> on Windows, <c>which</c> on Unix).
        /// </summary>
        /// <param name="applicationName">Normalized name or path of the application to look up.</param>
        /// <param name="resolvedPath">When this method returns, contains the first existing executable path resolved for the application, or <see langword="null"/> if resolution failed.</param>
        /// <returns><see langword="true"/> if the application was resolved to an existing file path; otherwise, <see langword="false"/>.</returns>
        private static bool TryResolveApplicationPath(string applicationName, out string? resolvedPath)
        {
            Logger.Trace("Trying to resolve application path");
            resolvedPath = null;

            if (OperatingSystem.IsWindows() && Path.IsPathRooted(applicationName))
            {
                if (!File.Exists(applicationName))
                    return false;

                resolvedPath = Path.GetFullPath(applicationName);
                Logger.Trace($"Resolved Application Path : {applicationName} : {resolvedPath}");
                return true;
            }

            ProcessStartInfo startInfo = new ProcessStartInfo
            {
                FileName = OperatingSystem.IsWindows() ? "where" : "which",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            startInfo.ArgumentList.Add(applicationName);

            if (ApplicationResolved(startInfo, out string _resolvedPath))
            {
                resolvedPath = _resolvedPath;
                Logger.Trace($"Resolved Application Path : {applicationName} : {resolvedPath}");
                return true;
            }

            return false;
        }

        /// <summary>
        /// Executes the configured OS lookup process and extracts the first existing executable file path from its standard output.
        /// </summary>
        /// <param name="startInfo">Configured <see cref="ProcessStartInfo"/> for the OS lookup utility.</param>
        /// <param name="resolvedPath">When this method returns, contains the first existing executable path found in standard output, or <see cref="string.Empty"/> if resolution failed.</param>
        /// <returns><see langword="true"/> if the lookup process exited with code 0 and an existing file path was found; otherwise, <see langword="false"/>.</returns>
        private static bool ApplicationResolved(ProcessStartInfo startInfo, out string resolvedPath)
        {
            resolvedPath = string.Empty;

            using (Process? process = Process.Start(startInfo))
            {
                if (process == null)
                    return false;

                string output = process.StandardOutput.ReadToEnd();
                process.WaitForExit();

                if (process.ExitCode != 0 || string.IsNullOrWhiteSpace(output))
                    return false;

                string[] candidatePaths = output.Split(SPLIT_CHARACTERS, StringSplitOptions.RemoveEmptyEntries);

                foreach (string candidatePath in candidatePaths)
                {
                    string trimmedPath = candidatePath.Trim();

                    if (File.Exists(trimmedPath))
                    {
                        resolvedPath = trimmedPath;
                        return true;
                    }
                }
            }

            return false;
        }
    }
}
