using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace Switcher
{
    public sealed partial class Manager : Form
    {
        static Color Ink = Color.FromArgb(29, 42, 60);
        static Color Blue = Color.FromArgb(79, 62, 201);
        static Color Muted = Color.FromArgb(88, 104, 125);
        static Color Red = Color.FromArgb(175, 47, 59);
        readonly List<Profile> profiles = Profile.Load();

        readonly Label status = new Label();
        readonly Button create;
        readonly Panel header = new Panel();
        readonly Label section;
        readonly Font nameFont = new Font("Segoe UI", 11, FontStyle.Bold);
        readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 1200 };
        bool exiting;
        bool finished;
        bool verified;


        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            using (var instance = new Mutex(false, @"Local\ChromeProfileManager-" +
                AppDomain.CurrentDomain.BaseDirectory.ToUpperInvariant().Replace('\\', '/')))
            {
                if (!instance.WaitOne(0)) return;
                try
                {
                    using (var form = new Manager()) Application.Run(form);
                }
                catch (Exception error) { MessageBox.Show(error.Message, "Mo3 Browser Tool"); }
                finally { instance.ReleaseMutex(); }
            }
        }

        Label TextAt(Control parent, string text, int x, int y, int width, int height)
        {
            var label = new Label { Text = text, Bounds = new Rectangle(x, y, width, height),
                TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true, UseMnemonic = false };
            parent.Controls.Add(label);
            return label;
        }

        Button ActionButton(Control parent, string text, int x, int y, int width, Color color, Action action)
        {
            var button = new Button { Text = text, Bounds = new Rectangle(x, y, width, 36),
                FlatStyle = FlatStyle.Flat, BackColor = color, ForeColor = Color.White,
                Cursor = Cursors.Hand, UseVisualStyleBackColor = false };
            button.FlatAppearance.BorderSize = 0;
            button.FlatAppearance.MouseOverBackColor = ControlPaint.Dark(color, 0.08f);
            button.Click += delegate { Run(action); };
            parent.Controls.Add(button);
            return button;
        }

        public Manager()
        {
            Text = "Mo3 Browser Tool";
            Icon = Icon.ExtractAssociatedIcon(typeof(Manager).Assembly.Location);
            Font = new Font("Segoe UI", 10);
            ForeColor = Ink;
            BackColor = Color.FromArgb(245, 246, 250);
            ClientSize = new Size(1100, 690);
            MinimumSize = new Size(1000, 510);
            StartPosition = FormStartPosition.CenterScreen;
            header.BackColor = Color.White;
            Controls.Add(header);
            var logo = new PictureBox { Bounds = new Rectangle(32, 24, 44, 44),
                Image = Icon.ToBitmap(), SizeMode = PictureBoxSizeMode.Zoom };
            header.Controls.Add(logo);
            var title = TextAt(header, Text, 88, 18, 290, 54);
            title.Font = new Font("Segoe UI", 17, FontStyle.Bold);
            create = ActionButton(header, "+   Create profile", 0, 26, 158, Blue, AddProfile);
            section = TextAt(this, "Profiles", 0, 0, 140, 40);
            section.Font = new Font("Segoe UI", 14, FontStyle.Bold);
            SetupDashboard();
            SetupAppearance();
            status.ForeColor = Muted;
            status.TextAlign = ContentAlignment.MiddleLeft;
            Controls.Add(status);
            Resize += delegate { Arrange(); };
            Arrange();
            timer.Tick += delegate
            {
                timer.Stop();
                if (exiting || !verified || profiles.Any(p => p.Pid != 0 || p.Error != null)) UpdateProfiles();
                if (!finished) timer.Start();
            };
            Shown += delegate { UpdateProfiles(); timer.Start(); };
            FormClosing += delegate(object sender, FormClosingEventArgs e)
            {
                if (finished) return;
                e.Cancel = true;
                if (!exiting) Run(delegate
                {
                    launchQueue.Clear();
                    foreach (var profile in profiles) profile.Close();
                    exiting = true;
                });
            };
            FormClosed += delegate { timer.Dispose(); launchTimer.Dispose(); nameFont.Dispose(); logo.Image.Dispose(); };
        }

        void Run(Action action)
        {
            try
            {
                Profile.Refresh(profiles);
                feedback = null;
                action();
                UpdateProfiles();
            }
            catch (Exception error) { MessageBox.Show(this, error.Message, Text); }
        }

        public void UpdateProfiles()
        {
            try
            {
                Profile.Refresh(profiles);
                verified = true;
                foreach (var p in profiles)
                {
                    if (p.Pid == 0 && System.IO.Directory.Exists(p.Cache))
                    {
                        try { p.Clean(); }
                        catch (Exception error) { p.Error = error.Message; }
                    }
                    if (p.Closing && DateTime.UtcNow - p.Requested > TimeSpan.FromSeconds(12))
                    {
                        p.Closing = false;
                        exiting = false;
                        p.Error = "Finish closing Chrome for " + p.Name + " and retry.";
                    }
                    if (p.Pid == 0 && !System.IO.Directory.Exists(p.Cache)) p.Error = null;
                }
                if (exiting && profiles.All(p => p.Pid == 0))
                {
                    exiting = false;
                    if (profiles.All(p => p.Error == null))
                    {
                        finished = true;
                        BeginInvoke(new Action(Close));
                        return;
                    }
                }
                status.Text = profiles.Select(p => p.Error).FirstOrDefault(s => s != null) ??
                    (exiting ? "Waiting for Chrome to close…" :
                    profiles.Count(p => p.Pid != 0) + " running    /    " + profiles.Count + " profiles");
            }
            catch (Exception error)
            {
                verified = false;
                exiting = false;
                status.Text = error.Message;
            }
            RenderRows();
        }

    }
}
