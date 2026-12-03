// Installation / Deinstallation von VCacheTrayLite (gemeinsam genutzt von App und Setup)
using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using Microsoft.Win32;

namespace VCacheTrayLite
{
    public static class Installer
    {
        public const string AppName = "VCacheTrayLite";
        public const string Version = "1.0.0";

        public static string InstallDir
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), AppName); }
        }
        public static string ExePath { get { return Path.Combine(InstallDir, AppName + ".exe"); } }
        public static string ShortcutPath
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms), AppName + ".lnk"); }
        }
        const string UninstKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\" + AppName;

        static RegistryKey Hklm() { return RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64); }

        public static bool IsInstalled() { return File.Exists(ExePath); }

        public static void KillOtherInstances()
        {
            int me = Process.GetCurrentProcess().Id;
            foreach (Process p in Process.GetProcessesByName(AppName))
            {
                if (p.Id == me) continue;
                try { p.Kill(); p.WaitForExit(5000); } catch (Exception) { }
            }
        }

        public static void Install(byte[] exe, bool autostart, bool desktopIcon)
        {
            KillOtherInstances();
            Directory.CreateDirectory(InstallDir);
            File.WriteAllBytes(ExePath, exe);

            CreateShortcut(ShortcutPath, ExePath, "Bevorzugten CCD fuer AMD X3D-CPUs umschalten");
            string desk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory), AppName + ".lnk");
            if (desktopIcon) CreateShortcut(desk, ExePath, AppName);
            else if (File.Exists(desk)) File.Delete(desk);

            using (RegistryKey k = Hklm().CreateSubKey(UninstKey))
            {
                k.SetValue("DisplayName", AppName);
                k.SetValue("DisplayVersion", Version);
                k.SetValue("Publisher", AppName);
                k.SetValue("DisplayIcon", ExePath + ",0");
                k.SetValue("InstallLocation", InstallDir);
                k.SetValue("UninstallString", "\"" + ExePath + "\" --uninstall");
                k.SetValue("QuietUninstallString", "\"" + ExePath + "\" --uninstall --quiet");
                k.SetValue("NoModify", 1, RegistryValueKind.DWord);
                k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                k.SetValue("EstimatedSize", (int)Math.Max(1, exe.Length / 1024), RegistryValueKind.DWord);
                k.SetValue("InstallDate", DateTime.Now.ToString("yyyyMMdd"));
            }

            Autostart.Set(autostart, ExePath);
        }

        public static void Uninstall(bool quiet)
        {
            if (!quiet && MessageBox.Show(AppName + " wirklich deinstallieren?\n\nDeine AMD-Profile und der Cache/Frequenz-Modus in der Registry bleiben erhalten.",
                    AppName, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            KillOtherInstances();
            try { Autostart.Set(false); } catch (Exception) { }
            TryDelete(ShortcutPath);
            TryDelete(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory), AppName + ".lnk"));
            try { Hklm().DeleteSubKeyTree(UninstKey, false); } catch (Exception) { }

            // Ordner erst loeschen, wenn dieser Prozess beendet ist
            if (Directory.Exists(InstallDir))
            {
                ProcessStartInfo psi = new ProcessStartInfo("cmd.exe",
                    "/c ping -n 3 127.0.0.1 >nul & rmdir /s /q \"" + InstallDir + "\"");
                psi.CreateNoWindow = true; psi.UseShellExecute = false;
                psi.WorkingDirectory = Path.GetTempPath();
                Process.Start(psi);
            }

            if (!quiet) MessageBox.Show(AppName + " wurde deinstalliert.", AppName, MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        static void TryDelete(string f) { try { if (File.Exists(f)) File.Delete(f); } catch (Exception) { } }

        static void CreateShortcut(string lnk, string target, string description)
        {
            Type t = Type.GetTypeFromProgID("WScript.Shell");
            object shell = Activator.CreateInstance(t);
            object sc = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { lnk });
            Type st = sc.GetType();
            st.InvokeMember("TargetPath", BindingFlags.SetProperty, null, sc, new object[] { target });
            st.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, sc, new object[] { Path.GetDirectoryName(target) });
            st.InvokeMember("Description", BindingFlags.SetProperty, null, sc, new object[] { description });
            st.InvokeMember("IconLocation", BindingFlags.SetProperty, null, sc, new object[] { target + ",0" });
            st.InvokeMember("Save", BindingFlags.InvokeMethod, null, sc, null);
        }
    }
}
