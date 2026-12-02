using System;
using System.IO;
using Microsoft.Win32;

internal static class SmokeTest
{
    private static void Check(bool condition, string context)
    {
        if (!condition)
            throw new Exception(context);
    }

    [STAThread]
    private static void Main(string[] args)
    {
        const string explorerRoot = @"Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\";
        const string classesRoot = @"Software\Classes\";
        var suffix = Guid.NewGuid().ToString("N").Substring(0, 10);
        var extension = AssociationChange.ExtensionFromFile("Archive.tar.测试 格式" + suffix);
        var explorerPath = explorerRoot + extension;
        var classesPath = classesRoot + extension;
        var fallback = "CodexAssociationSmoke." + suffix;
        var fallbackPath = classesRoot + fallback;
        var unrelatedDefault = ShellAssociation.EffectiveProgId(".txt");

        Check(AssociationChange.ExtensionFromFile(@"C:\folder.v2\README") == "", "Exclude extensionless files");
        Check(AssociationChange.ExtensionFromFile("file.") == "", "Exclude trailing dot");
        Check(AssociationChange.ExtensionFromFile("archive.tar.RPA") == ".RPA", "Read final extension");
        Check(AssociationChange.ExtensionFromFile("shortcut.lnk") == ".lnk", "Read shortcut extension");
        Check(extension == ".测试 格式" + suffix, "Accept Unicode and embedded spaces");
        try
        {
            new AssociationChange(".foo\\UserChoice");
            throw new Exception("Expected an invalid extension to be rejected");
        }
        catch (ArgumentException)
        {
        }
        Check(!new AssociationChange(extension).HasChanges, "Fresh extension should be a no-op");
        Check(ShellAssociation.DefaultApplication(extension) == null, "Fresh extension should have no app");

        try
        {
            using (var key = Registry.CurrentUser.CreateSubKey(explorerPath + @"\UserChoice"))
                key.SetValue("ProgId", "Applications\\notepad.exe");
            using (var key = Registry.CurrentUser.CreateSubKey(explorerPath + @"\UserChoiceLatest\ProgId"))
                key.SetValue("ProgId", "Applications\\wmplayer.exe");
            using (var key = Registry.CurrentUser.CreateSubKey(explorerPath + @"\OpenWithProgids"))
            {
                key.SetValue(fallback, new byte[0], RegistryValueKind.None);
                key.SetValue("Codex.Unrelated", "");
            }
            using (var key = Registry.CurrentUser.CreateSubKey(explorerPath + @"\OpenWithList"))
                key.SetValue("a", "notepad.exe");
            using (var key = Registry.CurrentUser.CreateSubKey(classesPath))
            {
                key.SetValue("", fallback);
                key.SetValue("PerceivedType", "text");
            }
            using (var key = Registry.CurrentUser.CreateSubKey(fallbackPath + @"\shell\open\command"))
                key.SetValue("", "notepad.exe \"%1\"");

            var first = new AssociationChange(extension);
            Check(first.HasChanges, "Seeded test should have changes");
            try
            {
                first.Apply(Path.Combine(args[0], "blocked-root"));
                throw new Exception("Expected backup to fail");
            }
            catch (IOException)
            {
                Check(new AssociationChange(extension).HasChanges, "Backup failure must not clear registry");
            }

            first.Apply(Path.Combine(args[0], "backups"));
            Check(File.Exists(Path.Combine(first.BackupPath, "FileExts.reg")), "Missing choice backup");
            Check(File.Exists(Path.Combine(first.BackupPath, "Classes.reg")), "Missing fallback backup");
            Check(File.ReadAllText(Path.Combine(first.BackupPath, "FileExts.reg")).Contains("UserChoiceLatest"),
                "Backup must preserve UserChoiceLatest");
            Check(!new AssociationChange(extension).HasChanges, "Expected no changes on second run");
            Check(ShellAssociation.DefaultApplication(extension) == null, "Expected no effective default app");
            using (var key = Registry.CurrentUser.OpenSubKey(explorerPath + @"\OpenWithList"))
                Check((string)key.GetValue("a") == "notepad.exe", "Open With history must survive");
            using (var key = Registry.CurrentUser.OpenSubKey(explorerPath + @"\OpenWithProgids"))
                Check(key.GetValue(fallback) == null && key.GetValue("Codex.Unrelated") != null,
                    "Only the matching fallback candidate should be removed");
            using (var key = Registry.CurrentUser.OpenSubKey(classesPath))
                Check((string)key.GetValue("PerceivedType") == "text", "Other class values must survive");
            using (var key = Registry.CurrentUser.OpenSubKey(explorerPath + @"\OpenWithProgids", true))
            {
                key.DeleteValue("Codex.Unrelated");
                key.SetValue(fallback, new byte[0], RegistryValueKind.None);
            }
            ShellAssociation.Notify();
            Check(ShellAssociation.EffectiveProgId(extension) == fallback,
                "Expected Windows to infer the single registered candidate");
            var remaining = new AssociationChange(extension);
            Check(remaining.HasChanges, "Expected inferred candidate to be detected");
            remaining.Apply(Path.Combine(args[0], "backups"));
            Check(ShellAssociation.DefaultApplication(extension) == null, "Expected inferred default to clear");
            Check(ShellAssociation.EffectiveProgId(".txt") == unrelatedDefault,
                "Unrelated file type default changed");
            Console.WriteLine("PASS: normalize, backup-first, classic/modern choice, fallback, inferred fallback, preservation, repeat");
        }
        finally
        {
            Registry.CurrentUser.DeleteSubKeyTree(explorerPath, false);
            Registry.CurrentUser.DeleteSubKeyTree(classesPath, false);
            Registry.CurrentUser.DeleteSubKeyTree(fallbackPath, false);
            ShellAssociation.Notify();
        }
    }
}
