using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace WinCarePro.Tests.Regression;

public class Phase5AuditAndHardeningTests
{
    private static string GetSolutionRoot()
    {
        var current = AppDomain.CurrentDomain.BaseDirectory;
        while (!string.IsNullOrEmpty(current))
        {
            if (File.Exists(Path.Combine(current, "WinCarePro.sln")) || Directory.Exists(Path.Combine(current, "src")))
                return current;
            current = Directory.GetParent(current)?.FullName ?? "";
        }
        return Directory.GetCurrentDirectory();
    }

    private static IEnumerable<string> EnumerateSourceFiles(string subFolder, string searchPattern)
    {
        var root = Path.Combine(GetSolutionRoot(), subFolder);
        if (!Directory.Exists(root))
            return Array.Empty<string>();

        return Directory.EnumerateFiles(root, searchPattern, SearchOption.AllDirectories)
            .Where(p => !p.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase)
                     && !p.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Engines_DoNotReference_WinUI_Or_Sqlite()
    {
        var violations = new List<string>();
        foreach (var file in EnumerateSourceFiles(Path.Combine("src", "Engines"), "*.cs"))
        {
            var content = File.ReadAllText(file);
            if (content.Contains("using Microsoft.UI.Xaml", StringComparison.Ordinal) ||
                content.Contains("using Microsoft.Data.Sqlite", StringComparison.Ordinal))
            {
                violations.Add(Path.GetRelativePath(GetSolutionRoot(), file));
            }
        }

        Assert.Empty(violations);
    }

    [Fact]
    public void Views_DoNotReference_SqliteDriver_Directly()
    {
        var violations = new List<string>();
        foreach (var file in EnumerateSourceFiles(Path.Combine("src", "Presentation", "Views"), "*.xaml.cs"))
        {
            var content = File.ReadAllText(file);
            if (content.Contains("Microsoft.Data.Sqlite", StringComparison.Ordinal))
            {
                violations.Add(Path.GetRelativePath(GetSolutionRoot(), file));
            }
        }

        Assert.Empty(violations);
    }

    [Fact]
    public void PresentationAndViewModels_HaveNo_SyncOverAsync_WaitOrResult()
    {
        var violations = new List<string>();
        var blockingRegex = new Regex(@"\.Wait\s*\(|GetAwaiter\s*\(\s*\)\s*\.GetResult\s*\(", RegexOptions.Compiled);

        foreach (var folder in new[] { Path.Combine("src", "Presentation"), Path.Combine("src", "ViewModels") })
        {
            foreach (var file in EnumerateSourceFiles(folder, "*.cs"))
            {
                var lines = File.ReadAllLines(file);
                for (int i = 0; i < lines.Length; i++)
                {
                    var line = lines[i].Trim();
                    if (line.StartsWith("//", StringComparison.Ordinal) || line.StartsWith("*", StringComparison.Ordinal))
                        continue;

                    if (blockingRegex.IsMatch(line))
                    {
                        violations.Add($"{Path.GetRelativePath(GetSolutionRoot(), file)}:L{i + 1}");
                    }
                }
            }
        }

        Assert.Empty(violations);
    }

    [Fact]
    public void SourceCode_HasNo_LegacyDllImport_Or_UnclosedPragmaDisable()
    {
        var violations = new List<string>();
        foreach (var file in EnumerateSourceFiles("src", "*.cs"))
        {
            var content = File.ReadAllText(file);
            if (content.Contains("[DllImport", StringComparison.Ordinal))
            {
                violations.Add($"{Path.GetRelativePath(GetSolutionRoot(), file)} (DllImport)");
            }

            int disableCount = Regex.Matches(content, @"#pragma\s+warning\s+disable").Count;
            int restoreCount = Regex.Matches(content, @"#pragma\s+warning\s+restore").Count;
            if (disableCount > restoreCount)
            {
                violations.Add($"{Path.GetRelativePath(GetSolutionRoot(), file)} (unclosed #pragma warning disable)");
            }
        }

        Assert.Empty(violations);
    }

    [Fact]
    public void XamlAndTranslations_ContainNoEmojiSurrogates()
    {
        var emojiRegex = new Regex(@"[\uD83C-\uDBFF][\uDC00-\uDFFF]", RegexOptions.Compiled);
        var violations = new List<string>();

        foreach (var file in EnumerateSourceFiles("src", "*.xaml"))
        {
            if (emojiRegex.IsMatch(File.ReadAllText(file)))
                violations.Add(Path.GetRelativePath(GetSolutionRoot(), file));
        }

        var translationsPath = Path.Combine(GetSolutionRoot(), "src", "Infrastructure", "Localization", "TranslationManager.Translations.cs");
        if (File.Exists(translationsPath) && emojiRegex.IsMatch(File.ReadAllText(translationsPath)))
        {
            violations.Add("TranslationManager.Translations.cs");
        }

        Assert.Empty(violations);
    }

    [Fact]
    public void MainWindow_EnforcesMinimumBounds_And_SingleInstanceMutex()
    {
        var root = GetSolutionRoot();
        var mainWindowCs = File.ReadAllText(Path.Combine(root, "src", "Presentation", "Views", "MainWindow.xaml.cs"));
        var appCs = File.ReadAllText(Path.Combine(root, "src", "App.xaml.cs"));

        Assert.Contains("SubclassWindow()", mainWindowCs, StringComparison.Ordinal);
        Assert.Contains("SingleInstanceMutexName", appCs, StringComparison.Ordinal);
    }

    [Fact]
    public void SourceCode_HasNo_HardcodedSecrets_Or_PrivateKeys()
    {
        var secretRegex = new Regex(@"(-----BEGIN (RSA |EC |OPENSSH )?PRIVATE KEY-----|ghp_[A-Za-z0-9]{20,}|sk_live_[A-Za-z0-9]{16,}|AKIA[0-9A-Z]{16})", RegexOptions.Compiled);
        var violations = new List<string>();

        foreach (var file in EnumerateSourceFiles("src", "*.cs"))
        {
            if (secretRegex.IsMatch(File.ReadAllText(file)))
                violations.Add(Path.GetRelativePath(GetSolutionRoot(), file));
        }

        Assert.Empty(violations);
    }

    [Fact]
    public void DbManager_Contains_AppendOnly_SchemaMigrations()
    {
        var dbManagerPath = Path.Combine(GetSolutionRoot(), "src", "Infrastructure", "Database", "DbManager.cs");
        Assert.True(File.Exists(dbManagerPath), "DbManager.cs must exist");
        var content = File.ReadAllText(dbManagerPath);
        Assert.Contains("PRAGMA user_version", content, StringComparison.Ordinal);
        Assert.Contains("lock (DbLock)", content, StringComparison.Ordinal);
    }
}
