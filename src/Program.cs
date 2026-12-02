using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

[assembly: AssemblyTitle("文件关联清除器")]
[assembly: AssemblyDescription("清除当前 Windows 用户的文件类型默认关联")]
[assembly: AssemblyProduct("文件关联清除器")]
[assembly: AssemblyVersion("1.1.0.0")]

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
    private readonly Label status;
    private readonly Label selectedFile;
    private readonly LinkLabel backupLink;
    private string lastBackup;

    internal CleanerWindow()
    {
        SuspendLayout();
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        Text = "文件关联清除器";
        Font = new Font("Tahoma", 9f);
        ClientSize = new Size(404, 235);
        BackColor = Color.FromArgb(236, 233, 216);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterScreen;
        MaximizeBox = false;
        MinimizeBox = false;
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);

        var banner = new BlueBanner(Icon) { Bounds = new Rectangle(0, 0, 404, 56) };
        Controls.Add(banner);

        var options = new GroupBox
        {
            Text = "所选文件",
            Bounds = new Rectangle(12, 66, 380, 101)
        };
        Controls.Add(options);

        selectedFile = new Label
        {
            Text = "尚未选择文件",
            Bounds = new Rectangle(12, 25, 354, 24),
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true,
            UseMnemonic = false
        };
        options.Controls.Add(selectedFile);

        status = new Label
        {
            Text = "选择一个文件，清除同扩展名的默认打开方式。",
            Bounds = new Rectangle(12, 57, 354, 34),
            BackColor = Color.FromArgb(251, 250, 244),
            BorderStyle = BorderStyle.Fixed3D,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(5, 0, 5, 0),
            AutoEllipsis = true,
            UseMnemonic = false
        };
        options.Controls.Add(status);

        backupLink = new LinkLabel
        {
            Text = "备份位置",
            Bounds = new Rectangle(16, 181, 76, 28),
            TextAlign = ContentAlignment.MiddleLeft,
            Visible = false
        };
        backupLink.LinkClicked += OpenBackup;
        Controls.Add(backupLink);

        var browseButton = new Button
        {
            Text = "选文件…",
            Bounds = new Rectangle(183, 181, 118, 28)
        };
        browseButton.Click += Browse;
        Controls.Add(browseButton);

        var closeButton = new Button
        {
            Text = "关闭",
            Bounds = new Rectangle(309, 181, 83, 28),
            DialogResult = DialogResult.Cancel
        };
        Controls.Add(closeButton);
        CancelButton = closeButton;
        AcceptButton = browseButton;
        ActiveControl = browseButton;
        ResumeLayout(false);
    }

    private void Browse(object sender, EventArgs e)
    {
        string path;
        using (var dialog = new OpenFileDialog
        {
            Title = "选择一个文件以识别扩展名",
            Filter = "所有文件|*.*",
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

        selectedFile.Text = Path.GetFileName(path);
        var extension = AssociationChange.ExtensionFromFile(path);
        if (string.IsNullOrEmpty(extension))
        {
            status.Text = "所选文件没有扩展名，已跳过。";
            return;
        }
        status.Text = "识别到扩展名 " + extension;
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
                status.Text = app == null ? extension + " 未设置默认应用。" :
                    "没有可清除的个人设置。当前仍使用 " + app + "。";
                return;
            }
            if (MessageBox.Show(this, "清除当前账户中所有 " + extension + " 文件的默认打开方式？\n只修改关联设置。",
                    Text, MessageBoxButtons.OKCancel, MessageBoxIcon.Question,
                    MessageBoxDefaultButton.Button2) != DialogResult.OK)
            {
                status.Text = "已取消清除 " + extension + " 的默认方式。";
                return;
            }

            UseWaitCursor = true;
            change = new AssociationChange(extension);
            var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "FileAssociationCleaner", "Backups");
            change.Apply(root);
            var remaining = ShellAssociation.DefaultApplication(extension);
            status.Text = remaining == null ? extension + " 已清除默认应用。" :
                "已清除个人设置。Windows 仍使用 " + remaining + "。";
        }
        catch (Exception ex)
        {
            status.Text = "未能完成清除。";
            var backup = change != null && change.BackupPath != null ? "\n已保存修改前的备份。" : "";
            MessageBox.Show(this, ex.Message + backup, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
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

internal sealed class BlueBanner : Control
{
    private readonly Icon fileIcon;

    internal BlueBanner(Icon fileIcon)
    {
        this.fileIcon = fileIcon;
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        AccessibleName = "清除默认打开方式";
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var area = ClientRectangle;
        var scale = e.Graphics.DpiX / 96f;
        using (var blue = new LinearGradientBrush(area, Color.FromArgb(28, 95, 188),
            Color.FromArgb(45, 111, 202), LinearGradientMode.Vertical))
        using (var title = new Font("Tahoma", 13f, FontStyle.Bold))
        using (var subtitle = new Font("Tahoma", 8.5f))
        {
            e.Graphics.FillRectangle(blue, area);
            e.Graphics.DrawIcon(fileIcon, new Rectangle((int)(12 * scale), (int)(13 * scale),
                (int)(30 * scale), (int)(30 * scale)));
            TextRenderer.DrawText(e.Graphics, "清除默认打开方式", title,
                new Point((int)(51 * scale), (int)(8 * scale)), Color.White, TextFormatFlags.NoPadding);
            TextRenderer.DrawText(e.Graphics, "仅针对选定扩展名 · 当前 Windows 用户", subtitle,
                new Point((int)(52 * scale), (int)(32 * scale)), Color.FromArgb(226, 240, 255), TextFormatFlags.NoPadding);
        }
    }
}
