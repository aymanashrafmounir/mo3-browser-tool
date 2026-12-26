using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace Switcher
{
    public sealed class Manager : Form
    {
        static readonly Color Ink = Color.FromArgb(29, 42, 60);
        static readonly Color Blue = Color.FromArgb(79, 62, 201);
        static readonly Color Muted = Color.FromArgb(88, 104, 125);
        static readonly Color Red = Color.FromArgb(175, 47, 59);
        readonly List<Profile> profiles = Profile.Load();
        readonly FlowLayoutPanel list = new FlowLayoutPanel();
        readonly Label status = new Label();
        readonly Button create;
        readonly Panel header = new Panel();
        readonly Label section;
        readonly Font nameFont = new Font("Segoe UI", 11, FontStyle.Bold);
        readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 1200 };
        bool exiting;
        bool finished;
        bool verified;
        string signature;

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
            ClientSize = new Size(800, 560);
            MinimumSize = new Size(630, 400);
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
            list.FlowDirection = FlowDirection.TopDown;
            list.WrapContents = false;
            list.AutoScroll = true;
            Controls.Add(list);
            status.ForeColor = Muted;
            status.TextAlign = ContentAlignment.MiddleLeft;
            Controls.Add(status);
            Resize += delegate { Arrange(); };
            Arrange();
            timer.Tick += delegate { UpdateProfiles(); };
            Shown += delegate { UpdateProfiles(); timer.Start(); };
            FormClosing += delegate(object sender, FormClosingEventArgs e)
            {
                if (finished) return;
                e.Cancel = true;
                if (!exiting) Run(delegate
                {
                    foreach (var profile in profiles) profile.Close();
                    exiting = true;
                });
            };
            FormClosed += delegate { timer.Dispose(); nameFont.Dispose(); logo.Image.Dispose(); };
        }

        void Run(Action action)
        {
            try
            {
                Profile.Refresh(profiles);
                action();
                UpdateProfiles();
            }
            catch (Exception error) { MessageBox.Show(this, error.Message, Text); }
        }

        void AddProfile()
        {
            using (var dialog = new Form { Text = "Create profile", Font = Font, ClientSize = new Size(360, 145),
                StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog,
                ShowInTaskbar = false, MaximizeBox = false, MinimizeBox = false })
            {
                TextAt(dialog, "Profile name", 18, 10, 320, 28);
                var field = new TextBox { Bounds = new Rectangle(20, 42, 320, 30), MaxLength = 48 };
                dialog.Controls.Add(field);
                var save = new Button { Text = "Create", Bounds = new Rectangle(230, 88, 110, 36),
                    DialogResult = DialogResult.OK, Enabled = false };
                field.TextChanged += delegate { save.Enabled = field.Text.Trim().Length > 0; };
                dialog.Controls.Add(save);
                dialog.AcceptButton = save;
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                string name = field.Text.Trim();
                if (profiles.Any(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)))
                    throw new InvalidOperationException("Choose a different profile name.");
                profiles.Add(Profile.Create(name));
            }
        }

        void Delete(Profile profile)
        {
            if (MessageBox.Show(this, "Delete “" + profile.Name + "” and all its data?", Text,
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            Profile.Refresh(profiles);
            profile.Delete();
            profiles.Remove(profile);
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

        void Arrange()
        {
            int width = Math.Min(1040, ClientSize.Width - 64);
            int left = (ClientSize.Width - width) / 2;
            header.SetBounds(0, 0, ClientSize.Width, 92);
            header.Controls[0].Left = left;
            header.Controls[1].Left = left + 56;
            create.Left = left + width - create.Width;
            section.Location = new Point(left, 111);
            list.SetBounds(left, 163, width, Math.Max(1, ClientSize.Height - 224));
            status.SetBounds(left, ClientSize.Height - 54, width, 44);
            SizeRows();
        }

        void SizeRows()
        {
            int width = list.Width - SystemInformation.VerticalScrollBarWidth;
            list.SuspendLayout();
            foreach (Control row in list.Controls)
            {
                row.Width = width;
                if (row.Controls.Count == 0) continue;
                row.Controls[1].Width = width - 391;
                row.Controls[2].Left = width - 306;
                row.Controls[3].Left = width - 204;
                row.Controls[4].Left = width - 100;
            }
            list.ResumeLayout();
        }

        void RenderRows()
        {
            string state = verified + "|" + exiting + "|" + string.Join("|", profiles.Select(
                p => p.Folder + p.Pid + p.Closing));
            if (signature == state) return;
            signature = state;
            create.Enabled = verified && !exiting;
            int scroll = -list.AutoScrollPosition.Y;
            list.SuspendLayout();
            while (list.Controls.Count > 0) list.Controls[0].Dispose();
            if (profiles.Count == 0)
            {
                var empty = TextAt(list, "Create your first profile to get started.", 0, 0, 500, 140);
                empty.TextAlign = ContentAlignment.MiddleCenter;
                empty.BackColor = Color.White;
                empty.ForeColor = Muted;
            }
            foreach (var p in profiles)
            {
                var row = new Panel { Size = new Size(540, 76), BackColor = Color.White,
                    Margin = new Padding(0, 0, 0, 8), Enabled = verified && !exiting };
                list.Controls.Add(row);
                bool running = p.Pid != 0;
                var initial = TextAt(row, System.Globalization.StringInfo.GetNextTextElement(p.Name).ToUpperInvariant(), 18, 18, 40, 40);
                initial.TextAlign = ContentAlignment.MiddleCenter;
                initial.BackColor = Color.FromArgb(237, 235, 255);
                initial.ForeColor = Blue;
                initial.Font = nameFont;
                TextAt(row, p.Name, 73, 0, 170, 76).Font = nameFont;
                var badge = TextAt(row, p.Closing ? "Closing…" : running ? "Running" : "Closed", 248, 0, 94, 76);
                badge.ForeColor = running ? Color.FromArgb(12, 123, 88) : Muted;
                badge.Text = "●  " + badge.Text;
                ActionButton(row, running ? "Close" : "Open", 350, 20, 92, running ? Ink : Blue, delegate
                {
                    p.Error = null;
                    if (p.Pid != 0) p.Close();
                    else p.Open();
                }).Enabled = !p.Closing;
                var delete = ActionButton(row, "Delete", 452, 20, 74, Color.White, delegate { Delete(p); });
                delete.ForeColor = Red;
                delete.FlatAppearance.MouseOverBackColor = Color.FromArgb(255, 239, 241);
                delete.Enabled = !running;
            }
            SizeRows();
            list.ResumeLayout();
            list.AutoScrollPosition = new Point(0, scroll);
        }
    }
}
