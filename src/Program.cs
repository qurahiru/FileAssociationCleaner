using System;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

[assembly: AssemblyTitle("文件关联清除器 / File Association Cleaner")]
[assembly: AssemblyDescription("Clear the current user's default app for a selected file type")]
[assembly: AssemblyProduct("File Association Cleaner")]
[assembly: AssemblyVersion("1.2.0.0")]

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new CleanerWindow());
    }
}

internal sealed class CleanerWindow : Form
{
    private readonly Label title;
    private readonly Label subtitle;
    private readonly Label fileCaption;
    private readonly Label selectedFile;
    private readonly Label status;
    private readonly Button browseButton;
    private readonly Button closeButton;
    private readonly LinkLabel backupLink;
    private readonly ComboBox language;
    private string lastBackup;
    private string selectedName;
    private string statusChinese = "选择一个文件，清除同扩展名的默认打开方式。";
    private string statusEnglish = "Choose a file to clear the default app for its extension.";
    private object[] statusArguments = new object[0];

    internal CleanerWindow()
    {
        SuspendLayout();
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(496, 268);
        BackColor = Color.White;
        ForeColor = Color.FromArgb(30, 41, 59);
        Font = new Font("Segoe UI", 9f);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterScreen;
        MaximizeBox = false;
        MinimizeBox = false;
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);

        title = new Label
        {
            Bounds = new Rectangle(20, 18, 330, 28),
            Font = new Font("Segoe UI", 15f, FontStyle.Bold),
            ForeColor = Color.FromArgb(29, 78, 140)
        };
        Controls.Add(title);
        subtitle = new Label
        {
            Bounds = new Rectangle(22, 53, 450, 21),
            ForeColor = Color.FromArgb(100, 116, 139)
        };
        Controls.Add(subtitle);
        language = new ComboBox
        {
            Bounds = new Rectangle(367, 22, 107, 26),
            DropDownStyle = ComboBoxStyle.DropDownList,
            AccessibleName = "语言 / Language"
        };
        language.Items.AddRange(new object[] { "简体中文", "English" });
        Controls.Add(language);
        Controls.Add(new Label
        {
            Bounds = new Rectangle(20, 86, 454, 1),
            BackColor = Color.FromArgb(226, 232, 240)
        });
        fileCaption = new Label
        {
            Bounds = new Rectangle(22, 103, 450, 20),
            ForeColor = Color.FromArgb(100, 116, 139)
        };
        Controls.Add(fileCaption);
        selectedFile = new Label
        {
            Bounds = new Rectangle(22, 129, 450, 25),
            AutoEllipsis = true,
            UseMnemonic = false,
            Font = new Font("Segoe UI", 10f)
        };
        Controls.Add(selectedFile);
        status = new Label
        {
            Bounds = new Rectangle(22, 166, 450, 34),
            ForeColor = Color.FromArgb(71, 85, 105),
            AutoEllipsis = true,
            UseMnemonic = false
        };
        Controls.Add(status);
        backupLink = new LinkLabel
        {
            Bounds = new Rectangle(22, 221, 150, 28),
            TextAlign = ContentAlignment.MiddleLeft,
            LinkColor = Color.FromArgb(29, 78, 140),
            Visible = false
        };
        backupLink.LinkClicked += OpenBackup;
        Controls.Add(backupLink);
        browseButton = new Button
        {
            Bounds = new Rectangle(250, 216, 132, 32),
            BackColor = Color.FromArgb(29, 78, 140),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat
        };
        browseButton.FlatAppearance.BorderSize = 0;
        browseButton.Click += Browse;
        Controls.Add(browseButton);
        closeButton = new Button
        {
            Bounds = new Rectangle(392, 216, 82, 32),
            BackColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            DialogResult = DialogResult.Cancel
        };
        closeButton.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);
        Controls.Add(closeButton);
        CancelButton = closeButton;
        AcceptButton = browseButton;
        language.SelectedIndexChanged += delegate { Translate(); };
        language.SelectedIndex = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "zh" ? 0 : 1;
        ActiveControl = browseButton;
        ResumeLayout(false);
    }

    private string T(string chinese, string english)
    {
        return language.SelectedIndex == 1 ? english : chinese;
    }

    private void Translate()
    {
        Text = T("文件关联清除器", "File Association Cleaner");
        title.Text = Text;
        subtitle.Text = T("选择文件 · 清除同类型关联 · 自动备份",
            "Choose a file · Clear its file-type default · Automatic backup");
        fileCaption.Text = T("所选文件", "SELECTED FILE");
        selectedFile.Text = selectedName ?? T("尚未选择文件", "No file selected");
        browseButton.Text = T("选文件…", "Choose file…");
        closeButton.Text = T("关闭", "Close");
        backupLink.Text = T("打开备份位置", "Open backup folder");
        status.Text = string.Format(T(statusChinese, statusEnglish), statusArguments);
    }

    private void SetStatus(string chinese, string english, params object[] arguments)
    {
        statusChinese = chinese;
        statusEnglish = english;
        statusArguments = arguments;
        Translate();
    }

    private void Browse(object sender, EventArgs e)
    {
        string path;
        using (var dialog = new OpenFileDialog
        {
            Title = T("选择一个文件以识别扩展名", "Choose a file to identify its extension"),
            Filter = T("所有文件|*.*", "All files|*.*"),
            AddExtension = false,
            CheckFileExists = true,
            DereferenceLinks = false,
            RestoreDirectory = true
        })
        {
            if (dialog.ShowDialog(this) != DialogResult.OK)
                return;
            path = dialog.FileName;
        }

        selectedName = Path.GetFileName(path);
        var extension = AssociationChange.ExtensionFromFile(path);
        if (string.IsNullOrEmpty(extension))
        {
            SetStatus("所选文件没有扩展名，已跳过。", "Skipped. This file has no extension.");
            return;
        }
        SetStatus("识别到扩展名 {0}", "Detected extension {0}", extension);
        ClearAssociation(extension);
    }

    private void ClearAssociation(string extension)
    {
        AssociationChange change = null;
        try
        {
            change = new AssociationChange(extension);
            if (!change.HasChanges)
            {
                var app = ShellAssociation.DefaultApplication(extension);
                if (app == null)
                    SetStatus("{0} 未设置默认应用。", "{0} has no default app.", extension);
                else
                    SetStatus("没有可清除的个人设置。Windows 仍使用 {0}。",
                        "No personal setting to clear. Windows still uses {0}.", app);
                return;
            }
            var question = string.Format(T(
                "清除当前账户中所有 {0} 文件的默认打开方式？\n只修改关联设置。",
                "Clear the default app for all {0} files in this Windows account?\nThis changes file associations."),
                extension);
            if (MessageBox.Show(this, question, Text, MessageBoxButtons.OKCancel,
                MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.OK)
            {
                SetStatus("已取消清除 {0} 的默认方式。", "Cancelled clearing the default for {0}.", extension);
                return;
            }

            UseWaitCursor = true;
            change = new AssociationChange(extension);
            var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "FileAssociationCleaner", "Backups");
            change.Apply(root);
            var remaining = ShellAssociation.DefaultApplication(extension);
            if (remaining == null)
                SetStatus("{0} 已清除默认应用。", "Default app cleared for {0}.", extension);
            else
                SetStatus("已清除个人设置。Windows 仍使用 {0}。",
                    "Personal setting cleared. Windows still uses {0}.", remaining);
        }
        catch (Exception ex)
        {
            SetStatus("未能完成清除。", "Could not finish clearing the association.");
            var backup = change != null && change.BackupPath != null
                ? T("\n已保存修改前的备份。", "\nA backup of the original settings has been saved.") : "";
            MessageBox.Show(this, T("详细信息：\n", "Details\n") + ex.Message + backup,
                Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally
        {
            UseWaitCursor = false;
            if (change != null && change.BackupPath != null)
            {
                lastBackup = change.BackupPath;
                backupLink.Visible = true;
            }
        }
    }

    private void OpenBackup(object sender, LinkLabelLinkClickedEventArgs e)
    {
        if (Directory.Exists(lastBackup))
            Process.Start(new ProcessStartInfo(lastBackup) { UseShellExecute = true });
    }
}