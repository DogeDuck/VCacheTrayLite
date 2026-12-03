// Setup fuer VCacheTrayLite: enthaelt die App als eingebettete Ressource
using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace VCacheTrayLite
{
    public class SetupForm : Form
    {
        CheckBox cbAutostart, cbDesktop, cbLaunch;

        public SetupForm()
        {
            Text = Installer.AppName + " " + Installer.Version + " - Setup";
            Font = SystemFonts.MessageBoxFont;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(440, 250);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception) { }

            Label info = new Label();
            info.Location = new Point(16, 14); info.Size = new Size(410, 90);
            info.Text = "Installiert " + Installer.AppName + " nach:\n" + Installer.InstallDir +
                        "\n\nTray-Tool zum Umschalten des bevorzugten CCD (Cache/Frequenz) bei AMD X3D-CPUs. " +
                        "Kommt ohne WinRing0-Treiber aus." +
                        (Installer.IsInstalled() ? "\n(Vorhandene Installation wird aktualisiert.)" : "");

            cbAutostart = new CheckBox(); cbAutostart.Text = "Mit Windows starten"; cbAutostart.Checked = true;
            cbAutostart.Location = new Point(18, 112); cbAutostart.AutoSize = true;
            cbDesktop = new CheckBox(); cbDesktop.Text = "Desktop-Verknuepfung anlegen";
            cbDesktop.Location = new Point(18, 138); cbDesktop.AutoSize = true;
            cbLaunch = new CheckBox(); cbLaunch.Text = "Nach der Installation starten"; cbLaunch.Checked = true;
            cbLaunch.Location = new Point(18, 164); cbLaunch.AutoSize = true;

            Button install = new Button(); install.Text = "Installieren"; install.Size = new Size(110, 30);
            install.Location = new Point(196, 206);
            install.Click += delegate { DoInstall(); };
            Button cancel = new Button(); cancel.Text = "Abbrechen"; cancel.Size = new Size(110, 30);
            cancel.Location = new Point(314, 206);
            cancel.Click += delegate { Close(); };

            Controls.AddRange(new Control[] { info, cbAutostart, cbDesktop, cbLaunch, install, cancel });
            AcceptButton = install; CancelButton = cancel;
        }

        void DoInstall()
        {
            try
            {
                byte[] exe;
                using (Stream s = typeof(SetupForm).Assembly.GetManifestResourceStream("VCacheTrayLite.exe"))
                using (MemoryStream ms = new MemoryStream())
                {
                    s.CopyTo(ms); exe = ms.ToArray();
                }
                Installer.Install(exe, cbAutostart.Checked, cbDesktop.Checked);
                if (cbLaunch.Checked) Process.Start(Installer.ExePath);
                MessageBox.Show(this, Installer.AppName + " wurde installiert.\n\nDu findest es im Startmenue. Deinstallieren geht ueber Einstellungen > Apps.",
                    Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Installation fehlgeschlagen:\n" + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }

    static class SetupProgram
    {
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new SetupForm());
        }
    }
}
