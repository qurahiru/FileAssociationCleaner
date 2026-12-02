using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

internal sealed class AssociationChange
{
    private const string FileExts = @"Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts";
    private const string Classes = @"Software\Classes";
    private readonly string explorerPath;
    private readonly string classPath;
    private readonly string[] choiceKeys;
    private readonly string classDefault;
    private readonly string fallbackCandidate;

    internal string Extension { get; private set; }
    internal string BackupPath { get; private set; }
    internal bool HasChanges
    {
        get { return choiceKeys.Length != 0 || classDefault != null || fallbackCandidate != null; }
    }

    internal static string ExtensionFromFile(string path)
    {
        return Path.GetExtension(path);
    }

    internal AssociationChange(string extension)
    {
        if (string.IsNullOrEmpty(extension) || extension.Length < 2 || extension.Length > 255 ||
            extension[0] != '.' || extension.IndexOf('.', 1) >= 0 ||
            extension.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            throw new ArgumentException("所选文件的扩展名无效。");
        Extension = extension;

        explorerPath = FileExts + "\\" + Extension;
        classPath = Classes + "\\" + Extension;

        using (var explorer = Registry.CurrentUser.OpenSubKey(explorerPath))
        using (var registration = Registry.CurrentUser.OpenSubKey(classPath))
        {
            choiceKeys = explorer == null ? new string[0] : explorer.GetSubKeyNames()
                .Where(x => x.Equals("UserChoice", StringComparison.OrdinalIgnoreCase) ||
                            x.Equals("UserChoiceLatest", StringComparison.OrdinalIgnoreCase))
                .ToArray();
            classDefault = registration == null ? null : registration.GetValue("") as string;
            using (var candidates = Registry.CurrentUser.OpenSubKey(explorerPath + @"\OpenWithProgids"))
            {
                if (candidates != null)
                {
                    var names = candidates.GetValueNames();
                    var matchingDefault = classDefault;
                    if (choiceKeys.Length == 0 && classDefault == null && names.Length != 0)
                    {
                        using (var machine = Registry.LocalMachine.OpenSubKey(classPath))
                            if (machine == null || machine.GetValue("") == null)
                                matchingDefault = ShellAssociation.EffectiveProgId(Extension);
                    }
                    fallbackCandidate = names.FirstOrDefault(x => x.Length != 0 &&
                        x.Equals(matchingDefault, StringComparison.OrdinalIgnoreCase));
                }
            }
        }
    }

    internal void Apply(string backupDirectory)
    {
        if (!HasChanges)
            return;

        Directory.CreateDirectory(backupDirectory);
        var folder = Path.Combine(backupDirectory, DateTime.Now.ToString("yyyyMMdd-HHmmss") +
            "-" + Guid.NewGuid().ToString("N").Substring(0, 8));
        Directory.CreateDirectory(folder);
        if (choiceKeys.Length != 0 || fallbackCandidate != null)
            Export(explorerPath, Path.Combine(folder, "FileExts.reg"));
        if (classDefault != null)
            Export(classPath, Path.Combine(folder, "Classes.reg"));
        BackupPath = folder;

        try
        {
            if (choiceKeys.Length != 0)
            {
                using (var explorer = Registry.CurrentUser.OpenSubKey(explorerPath, true))
                {
                    if (explorer != null)
                        foreach (var key in choiceKeys)
                            explorer.DeleteSubKeyTree(key, false);
                }
            }
            if (fallbackCandidate != null)
            {
                using (var candidates = Registry.CurrentUser.OpenSubKey(explorerPath + @"\OpenWithProgids", true))
                    if (candidates != null)
                        candidates.DeleteValue(fallbackCandidate, false);
            }
            if (classDefault != null)
            {
                using (var registration = Registry.CurrentUser.OpenSubKey(classPath, true))
                {
                    if (registration != null &&
                        string.Equals(registration.GetValue("") as string, classDefault, StringComparison.Ordinal))
                        registration.DeleteValue("", false);
                }
            }
        }
        finally
        {
            ShellAssociation.Notify();
        }
    }

    private static void Export(string key, string destination)
    {
        var settings = new ProcessStartInfo(
            Path.Combine(Environment.SystemDirectory, "reg.exe"),
            "export \"HKCU\\" + key + "\" \"" + destination + "\"")
        {
            UseShellExecute = false,
            CreateNoWindow = true
        };
        using (var process = Process.Start(settings))
        {
            process.WaitForExit();
            if (process.ExitCode != 0 || !File.Exists(destination) || new FileInfo(destination).Length < 20)
                throw new IOException("无法备份注册表项。此次未清除关联。");
        }
    }
}

internal static class ShellAssociation
{
    private const int NoAssociation = unchecked((int)0x80070483);

    [ComImport, Guid("4E530B0A-E611-4C77-A3AC-9031D022281B"),
     InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IApplicationAssociationRegistration
    {
        [PreserveSig]
        int QueryCurrentDefault([MarshalAs(UnmanagedType.LPWStr)] string query, int type, int level, out IntPtr result);
    }

    [DllImport("shell32.dll")]
    private static extern void SHChangeNotify(uint eventId, uint flags, IntPtr item1, IntPtr item2);

    [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)]
    private static extern int AssocQueryString(uint flags, uint query, string association,
        string extra, StringBuilder output, ref uint length);

    internal static void Notify()
    {
        SHChangeNotify(0x08000000, 0x1000, IntPtr.Zero, IntPtr.Zero);
    }

    internal static string DefaultApplication(string extension)
    {
        var progId = EffectiveProgId(extension);
        if (progId == null)
            return null;
        var buffer = new StringBuilder(1024);
        var size = (uint)buffer.Capacity;
        return AssocQueryString(0, 4, extension, null, buffer, ref size) == 0 && buffer.Length != 0
            ? buffer.ToString() : progId;
    }

    internal static string EffectiveProgId(string extension)
    {
        var clsid = new Guid("591209C7-767B-42B2-9FBA-44EE4615F2C7");
        var instance = (IApplicationAssociationRegistration)Activator.CreateInstance(Type.GetTypeFromCLSID(clsid));
        IntPtr result = IntPtr.Zero;
        try
        {
            var status = instance.QueryCurrentDefault(extension, 0, 1, out result);
            if (status == NoAssociation)
                return null;
            if (status != 0)
                throw new COMException("无法查询 Windows 当前使用的关联。", status);
            var progId = Marshal.PtrToStringUni(result);
            return string.IsNullOrEmpty(progId) || progId.Equals("Unknown", StringComparison.OrdinalIgnoreCase)
                ? null : progId;
        }
        finally
        {
            Marshal.FreeCoTaskMem(result);
            Marshal.ReleaseComObject(instance);
        }
    }
}
