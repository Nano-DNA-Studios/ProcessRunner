using System;
using System.IO;
using NUnit.Framework;
using System.Threading.Tasks;
using System.Collections.Generic;

namespace NanoDNA.ProcessRunner.Tests
{
    /// <summary>
    /// Unit tests for the <see cref="ApplicationCache"/> class.
    /// </summary>
    internal class ApplicationCacheTests : BaseUnitTest
    {
        /// <summary>
        /// Clears the application cache before each test to ensure test isolation.
        /// </summary>
        [SetUp]
        public void SetUp()
        {
            ApplicationCache.Clear();
        }

        /// <summary>
        /// Clears the application cache after each test so cached entries do not leak across fixtures.
        /// </summary>
        [TearDown]
        public void TearDown()
        {
            ApplicationCache.Clear();
        }

        /// <summary>
        /// Tests that <see cref="ApplicationCache.IsApplicationAvailable(string)"/> returns <see langword="true"/> for a valid system application.
        /// </summary>
        [Test]
        public void IsApplicationAvailable_ValidApplication()
        {
            bool available = ApplicationCache.IsApplicationAvailable(DEFAULT_VALID_APPLICATION);

            Assert.That(available, Is.True);
        }

        /// <summary>
        /// Tests that <see cref="ApplicationCache.IsApplicationAvailable(string)"/> trims surrounding whitespace and caches the normalized application key.
        /// </summary>
        [Test]
        public void IsApplicationAvailable_ValidApplicationWithWhitespace()
        {
            string paddedApplication = $"  {DEFAULT_VALID_APPLICATION}  ";

            bool available = ApplicationCache.IsApplicationAvailable(paddedApplication);

            Assert.That(available, Is.True);
            Assert.That(ApplicationCache.Invalidate(DEFAULT_VALID_APPLICATION), Is.True);
        }

        /// <summary>
        /// Tests that <see cref="ApplicationCache.IsApplicationAvailable(string)"/> returns <see langword="false"/> and does not cache invalid or missing applications.
        /// </summary>
        /// <param name="applicationName">The invalid or nonexistent application name to check.</param>
        [Test]
        [TestCase(DEFAULT_NON_EXISTENT_APPLICATION)]
        [TestCase(null)]
        [TestCase("")]
        [TestCase(" ")]
        public void IsApplicationAvailable_InvalidApplication(string applicationName)
        {
            bool available = ApplicationCache.IsApplicationAvailable(applicationName);

            Assert.That(available, Is.False);
            Assert.That(ApplicationCache.Invalidate(applicationName), Is.False);
        }

        /// <summary>
        /// Tests that <see cref="ApplicationCache.TryGetApplicationPath(string, out string)"/> resolves a valid application to an existing executable file path without trailing line breaks.
        /// </summary>
        [Test]
        public void TryGetApplicationPath_ValidApplicationResolvesExistingPath()
        {
            bool found = ApplicationCache.TryGetApplicationPath(DEFAULT_VALID_APPLICATION, out string resolvedPath);

            Assert.That(found, Is.True);
            Assert.That(resolvedPath, Is.Not.Null.And.Not.Empty);
            Assert.That(resolvedPath, Does.Not.Contain("\r").And.Not.Contain("\n"));
            Assert.That(File.Exists(resolvedPath), Is.True);
        }

        /// <summary>
        /// Tests that repeated <see cref="ApplicationCache.TryGetApplicationPath(string, out string)"/> calls return the same cached executable path.
        /// </summary>
        [Test]
        public void TryGetApplicationPath_RepeatedLookupReturnsCachedPath()
        {
            bool firstFound = ApplicationCache.TryGetApplicationPath(DEFAULT_VALID_APPLICATION, out string firstPath);
            bool secondFound = ApplicationCache.TryGetApplicationPath(DEFAULT_VALID_APPLICATION, out string secondPath);

            Assert.That(firstFound, Is.True);
            Assert.That(secondFound, Is.True);
            Assert.That(secondPath, Is.EqualTo(firstPath));
            Assert.That(ApplicationCache.Invalidate(DEFAULT_VALID_APPLICATION), Is.True);
        }

        /// <summary>
        /// Tests that <see cref="ApplicationCache.TryGetApplicationPath(string, out string)"/> returns <see langword="false"/> and sets the output path to <see langword="null"/> for invalid or nonexistent applications.
        /// </summary>
        /// <param name="applicationName">The invalid or nonexistent application name to resolve.</param>
        [Test]
        [TestCase(DEFAULT_NON_EXISTENT_APPLICATION)]
        [TestCase(null)]
        [TestCase("")]
        [TestCase(" ")]
        public void TryGetApplicationPath_InvalidApplicationReturnsFalseAndNullPath(string applicationName)
        {
            bool found = ApplicationCache.TryGetApplicationPath(applicationName, out string resolvedPath);

            Assert.That(found, Is.False);
            Assert.That(resolvedPath, Is.Null);
            Assert.That(ApplicationCache.Invalidate(applicationName), Is.False);
        }

        /// <summary>
        /// Tests that <see cref="ApplicationCache.TryGetApplicationPath(string, out string)"/> resolves an existing rooted executable path directly.
        /// </summary>
        [Test]
        public void TryGetApplicationPath_RootedExecutablePathResolvesDirectly()
        {
            bool initialFound = ApplicationCache.TryGetApplicationPath(DEFAULT_VALID_APPLICATION, out string initialPath);

            Assert.That(initialFound, Is.True);
            Assert.That(initialPath, Is.Not.Null.And.Not.Empty);

            ApplicationCache.Clear();

            bool rootedFound = ApplicationCache.TryGetApplicationPath(initialPath, out string resolvedPath);

            Assert.That(rootedFound, Is.True);
            Assert.That(resolvedPath, Is.Not.Null.And.Not.Empty);
            Assert.That(File.Exists(resolvedPath), Is.True);
            Assert.That(Path.GetFullPath(resolvedPath), Is.EqualTo(Path.GetFullPath(initialPath)));
        }

        /// <summary>
        /// Tests that <see cref="ApplicationCache"/> uses case-insensitive cache keys on Windows and case-sensitive cache keys on Unix platforms.
        /// </summary>
        [Test]
        public void TryGetApplicationPath_RespectsOperatingSystemCasing()
        {
            string lowerName = DEFAULT_VALID_APPLICATION.ToLowerInvariant();
            string upperName = DEFAULT_VALID_APPLICATION.ToUpperInvariant();

            if (OperatingSystem.IsWindows())
            {
                bool lowerFound = ApplicationCache.TryGetApplicationPath(lowerName, out string lowerPath);
                bool upperFound = ApplicationCache.TryGetApplicationPath(upperName, out string upperPath);

                Assert.That(lowerFound, Is.True);
                Assert.That(upperFound, Is.True);
                Assert.That(upperPath, Is.EqualTo(lowerPath));
                Assert.That(ApplicationCache.Invalidate(upperName), Is.True);
                Assert.That(ApplicationCache.Invalidate(lowerName), Is.False);
            }
            else
            {
                bool found = ApplicationCache.TryGetApplicationPath(DEFAULT_VALID_APPLICATION, out string resolvedPath);

                Assert.That(found, Is.True);
                Assert.That(resolvedPath, Is.Not.Null.And.Not.Empty);
                Assert.That(ApplicationCache.Invalidate(upperName), Is.False);
                Assert.That(ApplicationCache.Invalidate(DEFAULT_VALID_APPLICATION), Is.True);
            }
        }

        /// <summary>
        /// Tests that <see cref="ApplicationCache.Invalidate(string)"/> removes an existing cached entry and returns <see langword="false"/> if called again.
        /// </summary>
        [Test]
        public void Invalidate_CachedApplicationRemovesEntry()
        {
            Assert.That(ApplicationCache.IsApplicationAvailable(DEFAULT_VALID_APPLICATION), Is.True);

            bool firstInvalidation = ApplicationCache.Invalidate(DEFAULT_VALID_APPLICATION);
            bool secondInvalidation = ApplicationCache.Invalidate(DEFAULT_VALID_APPLICATION);

            Assert.That(firstInvalidation, Is.True);
            Assert.That(secondInvalidation, Is.False);
        }

        /// <summary>
        /// Tests that <see cref="ApplicationCache.Invalidate(string)"/> trims surrounding whitespace before removing a cached entry.
        /// </summary>
        [Test]
        public void Invalidate_TrimmedKeyRemovesCachedEntry()
        {
            Assert.That(ApplicationCache.IsApplicationAvailable(DEFAULT_VALID_APPLICATION), Is.True);

            bool invalidated = ApplicationCache.Invalidate($"  {DEFAULT_VALID_APPLICATION}  ");

            Assert.That(invalidated, Is.True);
            Assert.That(ApplicationCache.Invalidate(DEFAULT_VALID_APPLICATION), Is.False);
        }

        /// <summary>
        /// Tests that <see cref="ApplicationCache.Invalidate(string)"/> returns <see langword="false"/> without throwing for uncached, empty, whitespace, or <see langword="null"/> inputs.
        /// </summary>
        /// <param name="applicationName">The uncached or invalid application name to invalidate.</param>
        [Test]
        [TestCase(DEFAULT_NON_EXISTENT_APPLICATION)]
        [TestCase(null)]
        [TestCase("")]
        [TestCase(" ")]
        public void Invalidate_InvalidOrUncachedApplicationReturnsFalse(string applicationName)
        {
            bool invalidated = ApplicationCache.Invalidate(applicationName);

            Assert.That(invalidated, Is.False);
        }

        /// <summary>
        /// Tests that <see cref="ApplicationCache.Clear"/> empties all cached entries while allowing subsequent lookups to re-resolve.
        /// </summary>
        [Test]
        public void Clear_RemovesAllCachedApplications()
        {
            string defaultOsApp = GetOSDefaultApplication();

            Assert.That(ApplicationCache.IsApplicationAvailable(DEFAULT_VALID_APPLICATION), Is.True);
            Assert.That(ApplicationCache.IsApplicationAvailable(defaultOsApp), Is.True);

            ApplicationCache.Clear();

            Assert.That(ApplicationCache.Invalidate(DEFAULT_VALID_APPLICATION), Is.False);
            Assert.That(ApplicationCache.Invalidate(defaultOsApp), Is.False);
            Assert.That(ApplicationCache.IsApplicationAvailable(DEFAULT_VALID_APPLICATION), Is.True);
        }

        /// <summary>
        /// Tests that concurrent lookups through <see cref="ApplicationCache.TryGetApplicationPath(string, out string)"/> resolve safely and consistently across threads.
        /// </summary>
        [Test]
        public async Task TryGetApplicationPath_ConcurrentLookupsAreThreadSafe()
        {
            const int concurrentLookupCount = 16;
            List<Task<string>> lookupTasks = new List<Task<string>>();

            for (int i = 0; i < concurrentLookupCount; i++)
            {
                lookupTasks.Add(Task.Run(() =>
                {
                    bool found = ApplicationCache.TryGetApplicationPath(DEFAULT_VALID_APPLICATION, out string resolvedPath);
                    return found ? resolvedPath : null;
                }));
            }

            string[] resolvedPaths = await Task.WhenAll(lookupTasks);
            string expectedPath = resolvedPaths[0];

            Assert.That(expectedPath, Is.Not.Null.And.Not.Empty);
            Assert.That(File.Exists(expectedPath), Is.True);

            foreach (string resolvedPath in resolvedPaths)
            {
                Assert.That(resolvedPath, Is.EqualTo(expectedPath));
            }
        }
    }
}
