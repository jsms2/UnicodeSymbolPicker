using System.IO;
using System.Reflection;
using System.Security;
using Microsoft.Win32;

namespace UnicodeSymbolPicker;

internal sealed class StartupRegistration
{
    public const string LaunchArgument = "--startup";
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "UnicodeSymbolPicker";
    private const int MaxCommandLength = 260;
    private readonly string keyPath;
    private readonly string? command;

    public StartupRegistration() : this(RunKey, CreateLaunchCommand(
        Environment.ProcessPath, Assembly.GetEntryAssembly()?.Location))
    {
    }

    internal StartupRegistration(string keyPath, string? command)
    {
        this.keyPath = keyPath;
        this.command = command;
    }

    public bool TryRead(out bool enabled)
    {
        enabled = false;
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(keyPath);
            enabled = key?.GetValue(ValueName) is string { Length: > 0 };
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException)
        {
            return false;
        }
    }

    public bool TrySet(bool enabled)
    {
        if (enabled && command is null)
            return false;

        try
        {
            if (enabled)
            {
                using RegistryKey key = Registry.CurrentUser.CreateSubKey(keyPath);
                key.SetValue(ValueName, command!, RegistryValueKind.String);
            }
            else
            {
                using RegistryKey? key = Registry.CurrentUser.OpenSubKey(keyPath, writable: true);
                key?.DeleteValue(ValueName, throwOnMissingValue: false);
            }
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException)
        {
            return false;
        }
    }

    public bool TryEnsureLaunchArgument()
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(keyPath, writable: true);
            if (key?.GetValue(ValueName, null, RegistryValueOptions.DoNotExpandEnvironmentNames)
                is not string { Length: > 0 } registered)
                return true;

            registered = registered.TrimEnd();
            if (registered.EndsWith(" " + LaunchArgument, StringComparison.OrdinalIgnoreCase))
                return true;

            if (WithLaunchArgument(registered) is not { } updated)
                return false;
            key.SetValue(ValueName, updated, key.GetValueKind(ValueName));
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException)
        {
            return false;
        }
    }

    internal static string? CreateLaunchCommand(string? executable, string? entryAssembly)
    {
        if (string.IsNullOrEmpty(executable))
            return null;
        string result = $"\"{executable}\"";
        if (Path.GetFileName(executable).Equals("dotnet.exe", StringComparison.OrdinalIgnoreCase))
        {
            if (string.IsNullOrEmpty(entryAssembly))
                return null;
            result += $" \"{entryAssembly}\"";
        }
        return WithLaunchArgument(result);
    }

    private static string? WithLaunchArgument(string command)
    {
        string result = command + " " + LaunchArgument;
        return result.Length <= MaxCommandLength ? result : null;
    }
}
