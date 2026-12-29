using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("University of Rasul Campus Explorer Setup")]
[assembly: AssemblyProduct("University of Rasul Campus Explorer")]
[assembly: AssemblyCompany("Muhammad Bilal")]
[assembly: AssemblyVersion("1.4.0.0")]

// One program for both jobs. With the app packed onto its end it installs; without it, it removes.
// Everything goes into the current user's own folders, so no administrator rights are needed.
static class Setup
{
    const string Name = "University of Rasul Campus Explorer", Exe = "RasulCampus.exe", Version = "1.4", Mark = "RASULPK1";
    const string Key = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\RasulCampusExplorer";
    static string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Programs\Rasul Campus Explorer");
    static string StartLink { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), Name + ".lnk"); } }
    static string DeskLink { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Name + ".lnk"); } }
    static string Self { get { return Assembly.GetExecutingAssembly().Location; } }

    [STAThread]
    static int Main(string[] args)
    {
        bool quiet = args.Contains("/quiet"); Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
        long at, size; bool pack = FindPack(out at, out size);
        try
        {
            if (!pack)
            {
                Folder = Path.GetDirectoryName(Self);
                // Windows cannot delete a running program, so a copy in the temporary folder does the work
                if (!args.Contains("/from")) { if (!quiet && MessageBox.Show("Remove " + Name + " from this computer?", Name, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return 1; string t = Path.Combine(Path.GetTempPath(), "RasulCampusRemove.exe"); File.Copy(Self, t, true); Process.Start(new ProcessStartInfo(t, "/from \"" + Folder + "\"" + (quiet ? " /quiet" : "")) { UseShellExecute = false, WorkingDirectory = Path.GetTempPath() }); return 0; }
                Folder = args[Array.IndexOf(args, "/from") + 1]; Thread.Sleep(1200); Remove(); if (!quiet) MessageBox.Show(Name + " was removed.", Name, MessageBoxButtons.OK, MessageBoxIcon.Information); return 0;
            }
            if (quiet) { Install(at, size, true, null); return 0; }
            Application.Run(new Window(at, size)); return 0;
        }
        catch (Exception e) { if (quiet) Console.Error.WriteLine(e.Message); else MessageBox.Show(e.Message, Name, MessageBoxButtons.OK, MessageBoxIcon.Error); return 2; }
    }

    static bool FindPack(out long at, out long size)
    {
        at = size = 0; using (var f = File.OpenRead(Self))
        {
            if (f.Length < 16) return false; f.Seek(-16, SeekOrigin.End); var b = new byte[16]; f.Read(b, 0, 16);
            if (System.Text.Encoding.ASCII.GetString(b, 8, 8) != Mark) return false; size = BitConverter.ToInt64(b, 0); at = f.Length - 16 - size; return size > 0 && at > 0;
        }
    }

    public static bool Running() { string mine = Path.Combine(Folder, Exe); foreach (var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(Exe))) { try { if (string.Equals(p.MainModule.FileName, mine, StringComparison.OrdinalIgnoreCase)) return true; } catch { } } return false; }

    public static void Install(long at, long size, bool desktop, Action<int> step)
    {
        if (Running()) throw new Exception("The campus explorer is open. Please close it and try again.");
        string list = Path.Combine(Folder, "installed files.txt"); if (File.Exists(list)) Sweep(list);      // an earlier version
        Directory.CreateDirectory(Folder); string root = Path.GetFullPath(Folder) + Path.DirectorySeparatorChar; var files = new List<string>(); long total = 0, done = 0;
        using (var part = new Part(File.OpenRead(Self), at, size)) using (var zip = new ZipArchive(part, ZipArchiveMode.Read))
        {
            foreach (var e in zip.Entries) total += e.Length;
            foreach (var e in zip.Entries)
            {
                string to = Path.GetFullPath(Path.Combine(Folder, e.FullName)); if (!to.StartsWith(root, StringComparison.OrdinalIgnoreCase)) throw new Exception("Damaged setup file."); if (e.FullName.EndsWith("/")) continue;
                Directory.CreateDirectory(Path.GetDirectoryName(to)); files.Add(to.Substring(root.Length));
                using (var a = e.Open()) using (var b = File.Create(to)) { var buf = new byte[1 << 20]; int n; while ((n = a.Read(buf, 0, buf.Length)) > 0) { b.Write(buf, 0, n); done += n; if (step != null) step((int)(done * 100 / Math.Max(1, total))); } }
            }
        }
        files.Add("installed files.txt"); File.WriteAllLines(list, files.ToArray());
        string exe = Path.Combine(Folder, Exe); Link(StartLink, exe); if (desktop) Link(DeskLink, exe);
        using (var k = Registry.CurrentUser.CreateSubKey(Key))
        {
            string un = Path.Combine(Folder, "Uninstall.exe"); k.SetValue("DisplayName", Name); k.SetValue("DisplayVersion", Version); k.SetValue("Publisher", "Muhammad Bilal"); k.SetValue("DisplayIcon", exe); k.SetValue("InstallLocation", Folder);
            k.SetValue("UninstallString", "\"" + un + "\""); k.SetValue("QuietUninstallString", "\"" + un + "\" /quiet"); k.SetValue("EstimatedSize", (int)(total / 1024), RegistryValueKind.DWord); k.SetValue("NoModify", 1, RegistryValueKind.DWord); k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
        }
    }

    // only files this setup wrote itself are ever deleted
    static void Sweep(string list)
    {
        string root = Path.GetFullPath(Folder) + Path.DirectorySeparatorChar; var dirs = new HashSet<string>();
        foreach (var l in File.ReadAllLines(list)) { if (l == "") continue; string f = Path.GetFullPath(Path.Combine(Folder, l)); if (!f.StartsWith(root, StringComparison.OrdinalIgnoreCase)) continue; if (File.Exists(f)) File.Delete(f); for (string d = Path.GetDirectoryName(f); d != null && d.Length >= root.Length - 1; d = Path.GetDirectoryName(d)) dirs.Add(d); }
        foreach (var d in dirs.OrderByDescending(x => x.Length)) if (Directory.Exists(d) && !Directory.EnumerateFileSystemEntries(d).Any()) Directory.Delete(d);
    }
    static void Remove()
    {
        if (Running()) throw new Exception("The campus explorer is open. Please close it and try again.");
        string list = Path.Combine(Folder, "installed files.txt"); if (!File.Exists(list)) throw new Exception("The list of installed files is missing, so nothing was removed."); Sweep(list);
        foreach (var l in new[] { StartLink, DeskLink }) if (File.Exists(l)) File.Delete(l); Registry.CurrentUser.DeleteSubKeyTree(Key, false);
    }
    static void Link(string at, string exe)
    {
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")); dynamic l = shell.CreateShortcut(at); l.TargetPath = exe; l.WorkingDirectory = Path.GetDirectoryName(exe); l.IconLocation = exe + ",0"; l.Description = "Explore the University of Rasul in 3D"; l.Save();
    }
    public static void Open() { Process.Start(new ProcessStartInfo(Path.Combine(Folder, Exe)) { WorkingDirectory = Folder }); }

    class Part : Stream
    {
        readonly Stream f; readonly long at, size; long p; public Part(Stream f, long at, long size) { this.f = f; this.at = at; this.size = size; }
        public override int Read(byte[] b, int o, int n) { n = (int)Math.Min(n, size - p); if (n <= 0) return 0; f.Position = at + p; n = f.Read(b, o, n); p += n; return n; }
        public override long Seek(long o, SeekOrigin w) { p = w == SeekOrigin.Begin ? o : w == SeekOrigin.Current ? p + o : size + o; return p; }
        public override long Position { get { return p; } set { p = value; } } public override long Length { get { return size; } }
        public override bool CanRead { get { return true; } } public override bool CanSeek { get { return true; } } public override bool CanWrite { get { return false; } }
        public override void Flush() { } public override void SetLength(long v) { throw new NotSupportedException(); } public override void Write(byte[] b, int o, int n) { throw new NotSupportedException(); }
        protected override void Dispose(bool d) { if (d) f.Dispose(); base.Dispose(d); }
    }

    class Window : Form
    {
        readonly Label note; readonly Button go; readonly CheckBox desk; readonly ProgressBar bar; bool done, busy;
        public Window(long at, long size)
        {
            Text = Name + " Setup"; Font = new Font("Segoe UI", 9.75f); BackColor = Color.White; AutoScaleDimensions = new SizeF(96, 96); AutoScaleMode = AutoScaleMode.Dpi; ClientSize = new Size(560, 250); FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; StartPosition = FormStartPosition.CenterScreen; Icon = Icon.ExtractAssociatedIcon(Self);
            var pic = new PictureBox { Left = 28, Top = 30, Width = 128, Height = 128, SizeMode = PictureBoxSizeMode.Zoom, Image = new Icon(Assembly.GetExecutingAssembly().GetManifestResourceStream("app.ico"), 256, 256).ToBitmap() };
            var head = new Label { Left = 180, Top = 28, Width = 360, Height = 34, Text = "University of Rasul", Font = new Font("Segoe UI Semibold", 16) };
            note = new Label { Left = 182, Top = 66, Width = 356, Height = 46, Text = "Campus Explorer " + Version + "\nInstalls for you only. No administrator rights needed.", ForeColor = Color.FromArgb(96, 96, 96) };
            desk = new CheckBox { Left = 184, Top = 122, Width = 340, Height = 26, Text = "Add a desktop shortcut", Checked = true };
            bar = new ProgressBar { Left = 184, Top = 126, Width = 344, Height = 6, Visible = false };
            go = new Button { Left = 408, Top = 196, Width = 120, Height = 32, Text = "Install", FlatStyle = FlatStyle.System };
            Controls.AddRange(new Control[] { pic, head, note, desk, bar, go }); AcceptButton = go;
            FormClosing += (s, e) => { if (busy) e.Cancel = true; };
            go.Click += (s, e) =>
            {
                if (done) { Open(); Close(); return; }
                busy = true; go.Enabled = false; desk.Visible = false; bar.Visible = true; note.Text = "Installing..."; bool link = desk.Checked;
                new Thread(() =>
                {
                    string wrong = null; int last = -1; try { Install(at, size, link, v => { if (v != last) { last = v; BeginInvoke((Action)(() => bar.Value = Math.Min(100, v))); } }); } catch (Exception x) { wrong = x.Message; }
                    BeginInvoke((Action)(() => { busy = false; go.Enabled = true; bar.Visible = false; if (wrong != null) { note.Text = wrong; go.Text = "Try again"; desk.Visible = true; } else { done = true; note.Text = "Installed. You can also open it from the Start menu."; go.Text = "Open"; } }));
                }) { IsBackground = true }.Start();
            };
        }
    }
}
