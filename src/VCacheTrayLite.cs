// VCacheTrayLite - Tray-Tool fuer die CCD-Bevorzugung bei AMD X3D-CPUs (7950X3D / 7900X3D / 9950X3D ...)
// Ohne WinRing0 / ohne Kernel-Treiber: nutzt nur die Registry-Schnittstelle des AMD-Treibers
//   HKLM\SYSTEM\CurrentControlSet\Services\amd3dvcache\Preferences
// Tweaks (C-States, MSR) des Originals sind bewusst entfernt, weil sie einen Ring0-Treiber brauchen.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;
using System.ServiceProcess;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace VCacheTrayLite
{
    public class Profile
    {
        public string Name;
        public string Process;
        public int Type; // 0 = Frequenz, 1 = Cache
    }

    public static class Amd
    {
        public const string KeyPrefs = @"SYSTEM\CurrentControlSet\Services\amd3dvcache\Preferences";
        public const string KeyApp = KeyPrefs + @"\App";
        public const string ServiceName = "amd3dvcacheSvc";
        public const int Freq = 0;
        public const int Cache = 1;

        public static bool DriverPresent()
        {
            using (RegistryKey k = Registry.LocalMachine.OpenSubKey(KeyPrefs))
                return k != null;
        }

        public static int ReadDefault()
        {
            using (RegistryKey k = Registry.LocalMachine.OpenSubKey(KeyPrefs))
            {
                if (k == null) return -1;
                object v = k.GetValue("DefaultType");
                return v is int ? (int)v : -1;
            }
        }

        public static void WriteDefault(int type)
        {
            using (RegistryKey k = Registry.LocalMachine.OpenSubKey(KeyPrefs, true))
            {
                if (k == null) throw new InvalidOperationException("AMD 3D V-Cache Registry-Schluessel fehlt (Chipsatztreiber installiert?)");
                k.SetValue("DefaultType", type, RegistryValueKind.DWord);
            }
        }

        public static List<Profile> ReadProfiles()
        {
            List<Profile> list = new List<Profile>();
            using (RegistryKey app = Registry.LocalMachine.OpenSubKey(KeyApp))
            {
                if (app == null) return list;
                foreach (string name in app.GetSubKeyNames())
                {
                    using (RegistryKey s = app.OpenSubKey(name))
                    {
                        if (s == null) continue;
                        Profile p = new Profile();
                        p.Name = name;
                        p.Process = Convert.ToString(s.GetValue("EndsWith", ""));
                        object t = s.GetValue("Type");
                        p.Type = t is int ? (int)t : Cache;
                        list.Add(p);
                    }
                }
            }
            list.Sort(delegate(Profile a, Profile b) { return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase); });
            return list;
        }

        // Schreibt die Profile: entfernt geloeschte, legt neue an, aktualisiert geaenderte.
        public static void WriteProfiles(List<Profile> profiles)
        {
            using (RegistryKey app = Registry.LocalMachine.CreateSubKey(KeyApp))
            {
                HashSet<string> keep = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (Profile p in profiles) keep.Add(p.Name);
                foreach (string existing in app.GetSubKeyNames())
                    if (!keep.Contains(existing))
                        app.DeleteSubKeyTree(existing);
                foreach (Profile p in profiles)
                {
                    using (RegistryKey s = app.CreateSubKey(p.Name))
                    {
                        s.SetValue("EndsWith", p.Process, RegistryValueKind.String);
                        s.SetValue("Type", p.Type, RegistryValueKind.DWord);
                    }
                }
            }
        }

        public static string ServiceState()
        {
            try
            {
                using (ServiceController sc = new ServiceController(ServiceName))
                    return sc.Status.ToString();
            }
            catch (Exception) { return "nicht gefunden"; }
        }

        public static void RestartService()
        {
            using (ServiceController sc = new ServiceController(ServiceName))
            {
                if (sc.Status != ServiceControllerStatus.Stopped && sc.Status != ServiceControllerStatus.StopPending)
                {
                    sc.Stop();
                }
                sc.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(20));
                sc.Start();
                sc.WaitForStatus(ServiceControllerStatus.Running, TimeSpan.FromSeconds(20));
            }
        }
    }

    public class Settings
    {
        public bool RestartServiceOnApply = true;
        static string PathIni { get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "VCacheTrayLite.ini"); } }

        public static Settings Load()
        {
            Settings s = new Settings();
            try
            {
                if (File.Exists(PathIni))
                    foreach (string line in File.ReadAllLines(PathIni))
                    {
                        string[] kv = line.Split(new char[] { '=' }, 2);
                        if (kv.Length == 2 && kv[0].Trim() == "restart_service_on_apply")
                            s.RestartServiceOnApply = kv[1].Trim() == "1";
                    }
            }
            catch (Exception) { }
            return s;
        }

        public void Save()
        {
            try { File.WriteAllText(PathIni, "restart_service_on_apply=" + (RestartServiceOnApply ? "1" : "0") + Environment.NewLine); }
            catch (Exception) { }
        }
    }

    public static class Autostart
    {
        const string TaskName = "VCacheTrayLite";

        static int Schtasks(string args)
        {
            ProcessStartInfo psi = new ProcessStartInfo("schtasks.exe", args);
            psi.CreateNoWindow = true;
            psi.UseShellExecute = false;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            using (Process p = Process.Start(psi))
            {
                p.StandardOutput.ReadToEnd();
                p.StandardError.ReadToEnd();
                p.WaitForExit();
                return p.ExitCode;
            }
        }

        public static bool Enabled() { return Schtasks("/Query /TN \"" + TaskName + "\"") == 0; }

        public static void Set(bool on, string exe = null)
        {
            if (on)
            {
                if (exe == null) exe = Application.ExecutablePath;
                // Startet bei Anmeldung mit hoechsten Rechten, ohne UAC-Abfrage
                int rc = Schtasks("/Create /F /TN \"" + TaskName + "\" /SC ONLOGON /RL HIGHEST /DELAY 0000:15 /TR \"\\\"" + exe + "\\\"\"");
                if (rc != 0) throw new Exception("schtasks /Create fehlgeschlagen (Code " + rc + ")");
            }
            else
            {
                Schtasks("/Delete /F /TN \"" + TaskName + "\"");
            }
        }
    }

    public class ProfileForm : Form
    {
        DataGridView grid;

        public ProfileForm(List<Profile> profiles)
        {
            Text = "VCacheTrayLite - Profile";
            Width = 640; Height = 480;
            StartPosition = FormStartPosition.CenterScreen;
            Font = SystemFonts.MessageBoxFont;

            grid = new DataGridView();
            grid.Dock = DockStyle.Fill;
            grid.AllowUserToAddRows = false;
            grid.RowHeadersVisible = false;
            grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            grid.Columns.Add("name", "Name");
            grid.Columns.Add("proc", "Prozess (endet mit)");
            DataGridViewComboBoxColumn c = new DataGridViewComboBoxColumn();
            c.Name = "type"; c.HeaderText = "Bevorzugt";
            c.Items.AddRange("Cache", "Frequenz");
            c.FillWeight = 50;
            grid.Columns.Add(c);
            foreach (Profile p in profiles)
                grid.Rows.Add(p.Name, p.Process, p.Type == Amd.Cache ? "Cache" : "Frequenz");

            FlowLayoutPanel bar = new FlowLayoutPanel();
            bar.Dock = DockStyle.Bottom; bar.Height = 40; bar.Padding = new Padding(4);
            bar.FlowDirection = FlowDirection.RightToLeft;

            Button ok = new Button(); ok.Text = "Speichern"; ok.Width = 100;
            ok.Click += delegate { if (Validate_()) { DialogResult = DialogResult.OK; Close(); } };
            Button cancel = new Button(); cancel.Text = "Abbrechen"; cancel.Width = 100;
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            Button del = new Button(); del.Text = "Entfernen"; del.Width = 100;
            del.Click += delegate { foreach (DataGridViewRow r in grid.SelectedRows) grid.Rows.Remove(r); };
            Button addExe = new Button(); addExe.Text = "EXE waehlen..."; addExe.Width = 110;
            addExe.Click += delegate { AddFromExe(); };
            Button add = new Button(); add.Text = "Neu"; add.Width = 80;
            add.Click += delegate { int i = grid.Rows.Add("", "", "Cache"); grid.CurrentCell = grid.Rows[i].Cells[0]; grid.BeginEdit(true); };

            bar.Controls.AddRange(new Control[] { ok, cancel, del, addExe, add });
            Controls.Add(grid);
            Controls.Add(bar);
            AcceptButton = ok; CancelButton = cancel;
        }

        void AddFromExe()
        {
            using (OpenFileDialog d = new OpenFileDialog())
            {
                d.Filter = "Programme (*.exe)|*.exe";
                if (d.ShowDialog(this) != DialogResult.OK) return;
                string file = Path.GetFileName(d.FileName);
                grid.Rows.Add(Path.GetFileNameWithoutExtension(file), file, "Cache");
            }
        }

        bool Validate_()
        {
            grid.EndEdit();
            HashSet<string> names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (DataGridViewRow r in grid.Rows)
            {
                string n = Convert.ToString(r.Cells[0].Value).Trim();
                string p = Convert.ToString(r.Cells[1].Value).Trim();
                if (n.Length == 0 || p.Length == 0 || n.IndexOf('\\') >= 0)
                {
                    MessageBox.Show(this, "Jede Zeile braucht einen Namen (ohne \\) und einen Prozess.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return false;
                }
                if (!names.Add(n))
                {
                    MessageBox.Show(this, "Der Name \"" + n + "\" kommt doppelt vor.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return false;
                }
            }
            return true;
        }

        public List<Profile> Result()
        {
            List<Profile> list = new List<Profile>();
            foreach (DataGridViewRow r in grid.Rows)
            {
                Profile p = new Profile();
                p.Name = Convert.ToString(r.Cells[0].Value).Trim();
                p.Process = Convert.ToString(r.Cells[1].Value).Trim();
                p.Type = Convert.ToString(r.Cells[2].Value) == "Frequenz" ? Amd.Freq : Amd.Cache;
                list.Add(p);
            }
            return list;
        }
    }

    public class TrayApp : ApplicationContext
    {
        [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);

        NotifyIcon tray;
        Settings settings;
        ToolStripMenuItem miStatus, miCache, miFreq, miRestartOnApply, miAutostart;
        Icon currentIcon;

        public TrayApp()
        {
            settings = Settings.Load();

            ContextMenuStrip menu = new ContextMenuStrip();
            miStatus = new ToolStripMenuItem("..."); miStatus.Enabled = false;
            miCache = new ToolStripMenuItem("Standard: Cache-CCD (X3D)", null, delegate { SetDefault(Amd.Cache); });
            miFreq = new ToolStripMenuItem("Standard: Frequenz-CCD", null, delegate { SetDefault(Amd.Freq); });
            ToolStripMenuItem miProfiles = new ToolStripMenuItem("Profile bearbeiten...", null, delegate { EditProfiles(); });
            ToolStripMenuItem miRestart = new ToolStripMenuItem("AMD-Dienst jetzt neu starten", null, delegate { RestartService(true); });
            miRestartOnApply = new ToolStripMenuItem("Dienst nach Aenderung neu starten", null, delegate
            {
                settings.RestartServiceOnApply = !settings.RestartServiceOnApply; settings.Save(); Refresh();
            });
            miAutostart = new ToolStripMenuItem("Mit Windows starten", null, delegate { ToggleAutostart(); });
            ToolStripMenuItem miExit = new ToolStripMenuItem("Beenden", null, delegate { tray.Visible = false; ExitThread(); });

            menu.Items.AddRange(new ToolStripItem[] {
                miStatus, new ToolStripSeparator(), miCache, miFreq, new ToolStripSeparator(),
                miProfiles, miRestart, new ToolStripSeparator(), miRestartOnApply, miAutostart,
                new ToolStripSeparator(), miExit });
            menu.Opening += delegate { Refresh(); };

            tray = new NotifyIcon();
            tray.ContextMenuStrip = menu;
            tray.DoubleClick += delegate { SetDefault(Amd.ReadDefault() == Amd.Cache ? Amd.Freq : Amd.Cache); };
            tray.Visible = true;
            Refresh();

            if (!Amd.DriverPresent())
                tray.ShowBalloonTip(5000, "VCacheTrayLite", "AMD 3D V-Cache Treiber nicht gefunden. Chipsatztreiber installiert und CPPC Dynamic Preferred Cores im BIOS auf Auto/Driver?", ToolTipIcon.Warning);
        }

        void Refresh()
        {
            int d = Amd.ReadDefault();
            miCache.Checked = d == Amd.Cache;
            miFreq.Checked = d == Amd.Freq;
            miRestartOnApply.Checked = settings.RestartServiceOnApply;
            try { miAutostart.Checked = Autostart.Enabled(); } catch (Exception) { }
            string mode = d == Amd.Cache ? "Cache" : d == Amd.Freq ? "Frequenz" : "unbekannt";
            miStatus.Text = "Modus: " + mode + "   |   Dienst: " + Amd.ServiceState();
            tray.Text = "VCacheTrayLite - " + mode;
            SetIcon(d);
        }

        void SetIcon(int d)
        {
            Color col = d == Amd.Cache ? Color.FromArgb(0, 120, 215) : d == Amd.Freq ? Color.FromArgb(220, 50, 40) : Color.Gray;
            string letter = d == Amd.Cache ? "C" : d == Amd.Freq ? "F" : "?";
            using (Bitmap bmp = new Bitmap(32, 32))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                using (SolidBrush b = new SolidBrush(col))
                using (Font f = new Font("Segoe UI", 18, FontStyle.Bold, GraphicsUnit.Pixel))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                    g.FillEllipse(b, 1, 1, 30, 30);
                    StringFormat sf = new StringFormat(); sf.Alignment = StringAlignment.Center; sf.LineAlignment = StringAlignment.Center;
                    g.DrawString(letter, f, Brushes.White, new RectangleF(0, 1, 32, 32), sf);
                }
                IntPtr h = bmp.GetHicon();
                Icon ico = (Icon)Icon.FromHandle(h).Clone();
                DestroyIcon(h);
                Icon old = currentIcon;
                currentIcon = ico;
                tray.Icon = ico;
                if (old != null) old.Dispose();
            }
        }

        void SetDefault(int type)
        {
            try
            {
                Amd.WriteDefault(type);
                if (settings.RestartServiceOnApply) RestartService(false);
                else tray.ShowBalloonTip(3000, "VCacheTrayLite", "Gespeichert. Der AMD-Dienst uebernimmt die Aenderung beim naechsten Abfragen (kann einige Minuten dauern).", ToolTipIcon.Info);
            }
            catch (Exception ex) { Error(ex); }
            Refresh();
        }

        void EditProfiles()
        {
            using (ProfileForm f = new ProfileForm(Amd.ReadProfiles()))
            {
                if (f.ShowDialog() != DialogResult.OK) return;
                try
                {
                    Amd.WriteProfiles(f.Result());
                    if (settings.RestartServiceOnApply) RestartService(false);
                }
                catch (Exception ex) { Error(ex); }
            }
            Refresh();
        }

        void RestartService(bool notify)
        {
            Cursor.Current = Cursors.WaitCursor;
            try
            {
                Amd.RestartService();
                if (notify) tray.ShowBalloonTip(2000, "VCacheTrayLite", "AMD 3D V-Cache Dienst neu gestartet.", ToolTipIcon.Info);
            }
            catch (Exception ex) { Error(ex); }
            finally { Cursor.Current = Cursors.Default; }
            Refresh();
        }

        void ToggleAutostart()
        {
            try { Autostart.Set(!Autostart.Enabled()); }
            catch (Exception ex) { Error(ex); }
            Refresh();
        }

        void Error(Exception ex)
        {
            string msg = ex.Message;
            if (ex is UnauthorizedAccessException || ex is System.Security.SecurityException || ex is InvalidOperationException && ex.InnerException is System.ComponentModel.Win32Exception)
                msg += "\n\nBitte VCacheTrayLite als Administrator starten.";
            MessageBox.Show(msg, "VCacheTrayLite", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { tray.Dispose(); if (currentIcon != null) currentIcon.Dispose(); }
            base.Dispose(disposing);
        }
    }

    static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            if (args.Length > 0 && args[0] == "--selftest")
            {
                // Nur lesen, nichts schreiben
                Console.WriteLine("Treiber-Schluessel vorhanden: " + Amd.DriverPresent());
                Console.WriteLine("DefaultType: " + Amd.ReadDefault());
                Console.WriteLine("Dienst " + Amd.ServiceName + ": " + Amd.ServiceState());
                List<Profile> ps = Amd.ReadProfiles();
                Console.WriteLine("Profile: " + ps.Count);
                foreach (Profile p in ps) Console.WriteLine("  " + p.Name + " -> " + p.Process + " = " + (p.Type == Amd.Cache ? "Cache" : "Frequenz"));
                return 0;
            }

            if (args.Length > 0 && args[0] == "--uninstall")
            {
                Installer.Uninstall(args.Length > 1 && args[1] == "--quiet");
                return 0;
            }

            bool created;
            using (Mutex m = new Mutex(true, "Global\\VCacheTrayLite", out created))
            {
                if (!created) { MessageBox.Show("VCacheTrayLite laeuft bereits.", "VCacheTrayLite"); return 1; }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new TrayApp());
            }
            return 0;
        }
    }
}
