using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using WinCarePro.Core;
using WinCarePro.Core.Models;
using Xunit;

namespace WinCarePro.Tests.Regression;

/// <summary>
/// Phase 5 Automated Architecture Boundary, ErrorCode Parity, Threading & P/Invoke Contract Tests.
/// </summary>
public class ArchitectureContractTests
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

    private static IEnumerable<string> EnumerateSourceFiles(string subFolder, string searchPattern = "*.cs")
    {
        var root = Path.Combine(GetSolutionRoot(), subFolder);
        if (!Directory.Exists(root))
            return Array.Empty<string>();

        return Directory.EnumerateFiles(root, searchPattern, SearchOption.AllDirectories)
            .Where(p => !p.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase)
                     && !p.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase));
    }

    private static bool IsForbiddenWinUIType(Type? type)
    {
        if (type == null) return false;
        if (type.IsByRef || type.IsPointer || type.IsArray)
            return IsForbiddenWinUIType(type.GetElementType());

        var ns = type.Namespace ?? string.Empty;
        if (ns.StartsWith("Microsoft.UI.Xaml", StringComparison.Ordinal) ||
            ns.StartsWith("Windows.UI.Xaml", StringComparison.Ordinal) ||
            ns.Equals("Windows.UI", StringComparison.Ordinal))
        {
            return true;
        }

        if (type.IsGenericType)
        {
            return type.GetGenericArguments().Any(IsForbiddenWinUIType);
        }

        return false;
    }

    [Fact]
    public void CoreAndEngines_HaveZeroWinUIReferences_ViaReflectionAndSource()
    {
        var assembly = typeof(AppConstants).Assembly;
        var violations = new List<string>();

        // 1. Reflection check on all Core, Engines, and Models types
        var targetTypes = assembly.GetTypes()
            .Where(t => !string.IsNullOrEmpty(t.Namespace) &&
                        (t.Namespace.StartsWith("WinCarePro.Core", StringComparison.Ordinal) ||
                         t.Namespace.StartsWith("WinCarePro.Engines", StringComparison.Ordinal) ||
                         t.Namespace.Equals("WinCarePro.Models", StringComparison.Ordinal)))
            .Where(t => !t.Name.StartsWith("<", StringComparison.Ordinal)); // ignore compiler-generated closures

        const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly;

        foreach (var type in targetTypes)
        {
            if (IsForbiddenWinUIType(type.BaseType))
                violations.Add($"{type.FullName} (BaseType: {type.BaseType?.FullName})");

            foreach (var prop in type.GetProperties(flags))
            {
                if (IsForbiddenWinUIType(prop.PropertyType))
                    violations.Add($"{type.FullName}.{prop.Name} (Property: {prop.PropertyType.FullName})");
            }

            foreach (var field in type.GetFields(flags))
            {
                if (IsForbiddenWinUIType(field.FieldType))
                    violations.Add($"{type.FullName}.{field.Name} (Field: {field.FieldType.FullName})");
            }

            foreach (var method in type.GetMethods(flags))
            {
                if (IsForbiddenWinUIType(method.ReturnType))
                    violations.Add($"{type.FullName}.{method.Name}() (Return: {method.ReturnType.FullName})");

                foreach (var param in method.GetParameters())
                {
                    if (IsForbiddenWinUIType(param.ParameterType))
                        violations.Add($"{type.FullName}.{method.Name}({param.Name}: {param.ParameterType.FullName})");
                }
            }
        }

        // 2. Source scan on src/Core and src/Engines
        foreach (var folder in new[] { Path.Combine("src", "Core"), Path.Combine("src", "Engines") })
        {
            foreach (var file in EnumerateSourceFiles(folder))
            {
                var lines = File.ReadAllLines(file);
                for (int i = 0; i < lines.Length; i++)
                {
                    var trimmed = lines[i].Trim();
                    if (trimmed.StartsWith("//", StringComparison.Ordinal) || trimmed.StartsWith("*", StringComparison.Ordinal))
                        continue;

                    if (trimmed.Contains("Microsoft.UI.Xaml", StringComparison.Ordinal) ||
                        trimmed.Contains("Windows.UI.Xaml", StringComparison.Ordinal) ||
                        trimmed.Contains("Windows.UI.Color", StringComparison.Ordinal))
                    {
                        violations.Add($"{Path.GetRelativePath(GetSolutionRoot(), file)}:L{i + 1}");
                    }
                }
            }
        }

        Assert.Empty(violations);
    }

    [Fact]
    public void Views_CodeBehind_DoNotCall_DbManager_Or_ProcessRunner()
    {
        var violations = new List<string>();
        var forbiddenRegex = new Regex(@"\b(DbManager|ProcessRunner)\b", RegexOptions.Compiled);

        foreach (var file in EnumerateSourceFiles(Path.Combine("src", "Presentation", "Views"), "*.cs"))
        {
            var lines = File.ReadAllLines(file);
            for (int i = 0; i < lines.Length; i++)
            {
                var line = lines[i].Trim();
                if (line.StartsWith("//", StringComparison.Ordinal) || line.StartsWith("*", StringComparison.Ordinal))
                    continue;

                if (forbiddenRegex.IsMatch(line))
                {
                    violations.Add($"{Path.GetRelativePath(GetSolutionRoot(), file)}:L{i + 1} -> {line}");
                }
            }
        }

        Assert.Empty(violations);
    }

    [Fact]
    public void ErrorCodes_Have100PercentParity_In_ViVn_And_EnUs_WithNoOrphans()
    {
        // 1. Collect all public const string error codes via Reflection
        var constCodes = typeof(ErrorCodes)
            .GetFields(BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy)
            .Where(f => f.IsLiteral && !f.IsInitOnly && f.FieldType == typeof(string))
            .Select(f => (string)f.GetRawConstantValue()!)
            .ToList();

        Assert.NotEmpty(constCodes);
        Assert.Equal(constCodes.Count, ErrorCodes.All.Count());

        // 2. Parse vi and en dictionaries from Translation files
        var viErr = new Dictionary<string, string>(StringComparer.Ordinal);
        var enErr = new Dictionary<string, string>(StringComparer.Ordinal);
        var viRegex = new Regex(@"vi\[""(Err_[^""]+)""\]\s*=\s*""([^""]*)""", RegexOptions.Compiled);
        var enRegex = new Regex(@"en\[""(Err_[^""]+)""\]\s*=\s*""([^""]*)""", RegexOptions.Compiled);

        foreach (var file in EnumerateSourceFiles(Path.Combine("src", "Infrastructure", "Localization", "Translations")))
        {
            var content = File.ReadAllText(file);
            foreach (Match m in viRegex.Matches(content))
                viErr[m.Groups[1].Value] = m.Groups[2].Value;
            foreach (Match m in enRegex.Matches(content))
                enErr[m.Groups[1].Value] = m.Groups[2].Value;
        }

        // 3. Verify 100% coverage and non-empty values for every ErrorCode
        var expectedKeys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var code in constCodes)
        {
            Assert.True(ErrorCodes.IsKnownCode(code), $"ErrorCode '{code}' is not registered in ErrorCodes.I18nKeyMap.");
            string key = ErrorCodes.ToI18nKey(code);
            expectedKeys.Add(key);

            Assert.True(viErr.TryGetValue(key, out var viVal) && !string.IsNullOrWhiteSpace(viVal),
                $"Missing or empty vi-VN translation for ErrorCode '{code}' (key: '{key}').");
            Assert.True(enErr.TryGetValue(key, out var enVal) && !string.IsNullOrWhiteSpace(enVal),
                $"Missing or empty en-US translation for ErrorCode '{code}' (key: '{key}').");
        }

        // 4. Verify zero orphan Err_* keys
        var orphanVi = viErr.Keys.Where(k => !expectedKeys.Contains(k)).ToList();
        var orphanEn = enErr.Keys.Where(k => !expectedKeys.Contains(k)).ToList();
        Assert.Empty(orphanVi);
        Assert.Empty(orphanEn);
    }

    [Fact]
    public void Win32Interop_UsesLibraryImport_ZeroDllImport()
    {
        var violations = new List<string>();
        foreach (var file in EnumerateSourceFiles("src"))
        {
            var lines = File.ReadAllLines(file);
            for (int i = 0; i < lines.Length; i++)
            {
                var line = lines[i].Trim();
                if (line.StartsWith("//", StringComparison.Ordinal) || line.StartsWith("*", StringComparison.Ordinal))
                    continue;

                if (line.Contains("[DllImport", StringComparison.Ordinal))
                {
                    violations.Add($"{Path.GetRelativePath(GetSolutionRoot(), file)}:L{i + 1}");
                }
            }
        }

        Assert.Empty(violations);
    }

    [Fact]
    public void SourceCode_HasZeroEmptyCatchBlocks_And_ZeroNonEventAsyncVoid()
    {
        var emptyCatchViolations = new List<string>();
        var asyncVoidViolations = new List<string>();

        var emptyCatchRegex = new Regex(@"catch\s*(\([^)]*\))?\s*\{\s*\}", RegexOptions.Compiled);
        var asyncVoidRegex = new Regex(@"\basync\s+void\s+(\w+)\s*\(", RegexOptions.Compiled);
        var allowedHandlerRegex = new Regex(@"^(On[A-Z]|.*_(Click|Loaded|Unloaded|Tapped|Changed|Activated|Closed))", RegexOptions.Compiled);

        foreach (var file in EnumerateSourceFiles("src"))
        {
            var lines = File.ReadAllLines(file);
            for (int i = 0; i < lines.Length; i++)
            {
                var line = lines[i].Trim();
                if (line.StartsWith("//", StringComparison.Ordinal) || line.StartsWith("*", StringComparison.Ordinal))
                    continue;

                if (emptyCatchRegex.IsMatch(line))
                {
                    emptyCatchViolations.Add($"{Path.GetRelativePath(GetSolutionRoot(), file)}:L{i + 1} -> {line}");
                }

                var m = asyncVoidRegex.Match(line);
                if (m.Success)
                {
                    string methodName = m.Groups[1].Value;
                    if (!allowedHandlerRegex.IsMatch(methodName))
                    {
                        asyncVoidViolations.Add($"{Path.GetRelativePath(GetSolutionRoot(), file)}:L{i + 1} -> {methodName}");
                    }
                }
            }
        }

        Assert.Empty(emptyCatchViolations);
        Assert.Empty(asyncVoidViolations);
    }
}
