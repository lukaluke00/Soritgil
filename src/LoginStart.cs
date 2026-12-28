using Microsoft.Win32;
using System.Security;

namespace Soritgil;

internal enum LoginStatus { Off, On, Moved, Conflict, Unavailable }
internal readonly record struct LoginState(LoginStatus Status, string? Command = null)
{
    public bool Enabled => Status is LoginStatus.On or LoginStatus.Moved;
    public bool Editable => Status is LoginStatus.Off or LoginStatus.On or LoginStatus.Moved;
    public string HintKey => Status switch
    {
        LoginStatus.Unavailable => "LoginRead",
        LoginStatus.Conflict => "LoginBusy",
        LoginStatus.Moved => "LoginMoved",
        _ => "LoginHint"
    };
}

// Keep sign-in local to this PC and user. The registry, not a copied JSON file,
// is the source of truth. Tests pass a temporary non-startup registry subkey.
internal sealed class LoginStart(string executable, string subkey)
{
    internal const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    internal const string Entry = "Soritgil";
    internal static LoginStart ForCurrentUser() => new(Environment.ProcessPath ?? "", RunKey);
    internal string Command => $"\"{executable}\" --startup";

    internal LoginState Read()
    {
        if (!Path.IsPathFullyQualified(executable) || Path.GetFileName(executable).Equals("dotnet.exe", StringComparison.OrdinalIgnoreCase))
            return new(LoginStatus.Unavailable);
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(subkey);
            var raw = key?.GetValue(Entry, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
            if (raw == null) return new(LoginStatus.Off);
            if (raw is not string value || key!.GetValueKind(Entry) != RegistryValueKind.String)
                return new(LoginStatus.Conflict);
            if (value.Equals(Command, StringComparison.OrdinalIgnoreCase))
                return new(LoginStatus.On, value);
            const string suffix = "Soritgil.exe\" --startup";
            if (value.StartsWith('"') && value.EndsWith("\\" + suffix, StringComparison.OrdinalIgnoreCase) &&
                value.Count(c => c == '"') == 2 && Path.IsPathFullyQualified(value[1..]))
                return new(LoginStatus.Moved, value);
            return new(LoginStatus.Conflict);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or SecurityException or IOException)
        {
            return new(LoginStatus.Unavailable);
        }
    }

    internal LoginState DisableCurrent(LoginState opened)
    {
        if (opened.Status != LoginStatus.On || Read() != opened)
            throw new InvalidOperationException(T("LoginChanged"));
        Write(null);
        var current = Read();
        if (current.Status != LoginStatus.Off) throw new InvalidOperationException(T("LoginChanged"));
        return current;
    }

    internal void Save(LoginState opened, bool enabled, Action saveSettings)
    {
        if (!opened.Editable || (enabled == opened.Enabled && opened.Status != LoginStatus.Moved))
        {
            saveSettings();
            return;
        }
        if (enabled && Command.Length > 260) throw new InvalidOperationException(T("LoginLong"));
        if (Read() != opened) throw new InvalidOperationException(T("LoginChanged"));
        string? updated = enabled ? Command : null;
        Write(updated);
        try { saveSettings(); }
        catch
        {
            try
            {
                var expected = new LoginState(enabled ? LoginStatus.On : LoginStatus.Off, updated);
                if (Read() != expected) throw new InvalidOperationException(T("LoginChanged"));
                Write(opened.Command);
            }
            catch (Exception ex) { throw new InvalidOperationException(T("Rollback"), ex); }
            throw;
        }
    }
    private void Write(string? command)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(subkey, true);
            if (command == null) key.DeleteValue(Entry, false);
            else key.SetValue(Entry, command, RegistryValueKind.String);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or SecurityException or IOException)
        {
            throw new InvalidOperationException(T("LoginWrite"), ex);
        }
    }
}
