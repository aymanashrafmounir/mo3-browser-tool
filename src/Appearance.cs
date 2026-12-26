using System;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using Microsoft.Win32;
using System.Collections.Generic;

namespace Switcher
{
    public sealed partial class Manager
    {
        Color surface, background, line, highlight, green;
        readonly ComboBox theme = new ComboBox();
        readonly Dictionary<Profile, Probe> probes = new Dictionary<Profile, Probe>();
        readonly System.Windows.Forms.Timer monitor = new System.Windows.Forms.Timer { Interval = 500 };
        static readonly string[] Icons = { "Browser", "Chat", "Book", "Work", "Code", "Mail" };
        static readonly string[] States = { "New", "Ready", "Working", "Paused" };
        static readonly string[] Glyphs = { "", "", "", "", "", "" };
        readonly Font symbols = new Font("Segoe MDL2 Assets", 12);

        void SetupAppearance()
        {
            theme.DropDownStyle = ComboBoxStyle.DropDownList;
            theme.Items.AddRange(new[] { "Dark", "Light", "System" });
            theme.SelectedItem = data.Theme;
            if (theme.SelectedIndex < 0) theme.SelectedIndex = 0;
            header.Controls.Add(theme);
            theme.SelectedIndexChanged += delegate
            {
                data.Theme = theme.Text;
                ApplyTheme();
                if (loadError == null) Run(Save);
            };
            ActionButton(header, "Quick Profile", 0, 26, 128, Blue, Quick).Name = "quick";
            AddButton(this, "☰", delegate
            {
                data.Collapsed = !data.Collapsed;
                Arrange();
                if (loadError == null) Save();
            }).Name = "fold";
            AddButton(this, "Columns", ColumnsMenu).Name = "columns";
            AddButton(this, "Verify", delegate { Launch(focused, true); }).Name = "verify";
            grid.AllowUserToOrderColumns = true;
            grid.ColumnDisplayIndexChanged += delegate
            {
                if (changing || !IsHandleCreated || Disposing || loadError != null) return;
                BeginInvoke(new Action(delegate
                {
                    if (IsDisposed) return;
                    data.Order = grid.Columns.Cast<DataGridViewColumn>().OrderBy(c => c.DisplayIndex)
                        .Select(c => c.Index).ToList();
                    try { data.Save(); }
                    catch (Exception error) { status.Text = error.Message; }
                }));
            };
            changing = true;
            int index = 0;
            foreach (int id in data.Order.Distinct().Where(i => i >= 0 && i < grid.Columns.Count))
                grid.Columns[id].DisplayIndex = index++;
            foreach (int id in data.Hidden.Where(i => i > 0 && i < grid.Columns.Count && i != 2 && i != 6))
                grid.Columns[id].Visible = false;
            changing = false;
            grid.CellMouseDown += delegate(object sender, DataGridViewCellMouseEventArgs e)
            {
                if (e.Button == MouseButtons.Right && e.RowIndex >= 0)
                    RowMenu((Profile)grid.Rows[e.RowIndex].Tag);
            };
            grid.CellEndEdit += delegate(object sender, DataGridViewCellEventArgs e)
            {
                if (e.ColumnIndex != 7 || e.RowIndex < 0 || changing || Disposing) return;
                var row = grid.Rows[e.RowIndex];
                var p = (Profile)row.Tag;
                if (p == null || loadError != null) return;
                data.For(p).Note = Convert.ToString(row.Cells[7].Value);
                BeginInvoke(new Action(delegate { if (!IsDisposed) Run(Save); }));
            };
            grid.EditingControlShowing += delegate(object sender, DataGridViewEditingControlShowingEventArgs e)
            {
                var input = e.Control as TextBox;
                if (input != null) input.MaxLength = 4000;
            };
            monitor.Tick += delegate
            {
                if (data.Theme == "System" && IsDark() != (surface == DarkSurface)) ApplyTheme();
                foreach (var entry in probes.ToArray())
                {
                    if (!entry.Value.Result.IsCompleted) continue;
                    probes.Remove(entry.Key);
                    var result = entry.Value.Result;
                    if (result.Status == System.Threading.Tasks.TaskStatus.RanToCompletion &&
                        result.Result != null && profiles.Contains(entry.Key))
                    {
                        data.For(entry.Key).Last = result.Result;
                        feedback = entry.Key.Name + " · Verification complete";
                        if (loadError == null)
                        {
                            try { data.Save(); }
                            catch (Exception error) { feedback = error.Message; }
                        }
                    }
                    else feedback = entry.Key.Name + " · Check interrupted. Retry with Verify.";
                    RenderRows();
                }
            };
            Shown += delegate { monitor.Start(); };
            FormClosed += delegate
            {
                monitor.Dispose();
                symbols.Dispose();
                foreach (var probe in probes.Values) probe.Dispose();
            };
            ApplyTheme();
        }

        static readonly Color DarkSurface = Color.FromArgb(27, 27, 33);

        bool IsDark()
        {
            return data.Theme == "Dark" || data.Theme == "System" &&
                Convert.ToInt32(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                    "AppsUseLightTheme", 1)) == 0;
        }

        void ApplyTheme()
        {
            bool dark = IsDark();
            surface = dark ? DarkSurface : Color.White;
            background = dark ? Color.FromArgb(17, 17, 23) : Color.FromArgb(245, 246, 250);
            line = dark ? Color.FromArgb(54, 54, 64) : Color.FromArgb(222, 224, 235);
            highlight = dark ? Color.FromArgb(49, 43, 76) : Color.FromArgb(238, 235, 255);
            Ink = dark ? Color.FromArgb(243, 243, 249) : Color.FromArgb(29, 42, 60);
            Muted = dark ? Color.FromArgb(184, 184, 200) : Color.FromArgb(88, 104, 125);
            Blue = dark ? Color.FromArgb(184, 167, 255) : Color.FromArgb(79, 62, 201);
            Red = dark ? Color.LightPink : Color.FromArgb(175, 47, 59);
            green = dark ? Color.Aquamarine : Color.SeaGreen;
            StyleControls(this);
            grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            status.ForeColor = Muted;
            grid.BackgroundColor = grid.DefaultCellStyle.BackColor = surface;
            grid.GridColor = line;
            grid.ColumnHeadersDefaultCellStyle.BackColor = background;
            grid.ColumnHeadersDefaultCellStyle.ForeColor = Muted;
            grid.DefaultCellStyle.ForeColor = grid.DefaultCellStyle.SelectionForeColor = Ink;
            grid.DefaultCellStyle.SelectionBackColor = highlight;
            grid.Invalidate();
            views.Invalidate();
            RenderRows();
        }

        void StyleControls(Control parent)
        {
            parent.BackColor = parent is Form || parent == header || parent is Label || parent is PictureBox ? background : surface;
            var combo = parent as ComboBox;
            if (combo != null && combo.DrawMode == DrawMode.Normal)
            {
                combo.FlatStyle = FlatStyle.Flat;
                combo.DrawMode = DrawMode.OwnerDrawFixed;
                combo.DrawItem += delegate(object sender, DrawItemEventArgs e)
                {
                    if (e.Index < 0) return;
                    using (var brush = new SolidBrush((e.State & DrawItemState.Selected) != 0 ? highlight : surface))
                        e.Graphics.FillRectangle(brush, e.Bounds);
                    TextRenderer.DrawText(e.Graphics, combo.Items[e.Index].ToString(), combo.Font, e.Bounds, Ink,
                        TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
                };
            }
            parent.ForeColor = Ink;
            foreach (Control child in parent.Controls)
            {
                if (child == grid) continue;
                StyleControls(child);
                var button = child as Button;
                if (button == null) continue;
                button.FlatStyle = FlatStyle.Flat;
                button.FlatAppearance.BorderSize = 0;
                button.FlatAppearance.MouseOverBackColor = highlight;
                button.ForeColor = button.Text == "Delete" ? Red : Blue;
                if (button == create || button.Name == "quick" || button.Name == "primary")
                {
                    button.BackColor = Color.FromArgb(96, 72, 217);
                    button.ForeColor = Color.White;
                    button.FlatAppearance.MouseOverBackColor = Color.FromArgb(76, 56, 175);
                }
            }
        }

        ContextMenuStrip BuildMenu()
        {
            var menu = new ContextMenuStrip { BackColor = surface, ForeColor = Ink, ShowImageMargin = false };
            menu.Closed += delegate { BeginInvoke(new Action(menu.Dispose)); };
            return menu;
        }

        void ColumnsMenu()
        {
            var menu = BuildMenu();
            foreach (DataGridViewColumn column in grid.Columns)
            {
                if (column.Index == 0 || column.Index == 2 || column.Index == 6) continue;
                var item = new ToolStripMenuItem(column.HeaderText) { Checked = column.Visible };
                item.Click += delegate
                {
                    column.Visible = !column.Visible;
                    data.Hidden = grid.Columns.Cast<DataGridViewColumn>().Where(c => !c.Visible).Select(c => c.Index).ToList();
                    if (loadError == null) Run(Save);
                };
                menu.Items.Add(item);
            }
            menu.Show(Controls["columns"], new Point(0, 35));
        }

        Settings CopyOptions(Profile p)
        {
            var options = data.For(p).Options.Copy();
            options.Folders = data.For(p).Folders.ToList();
            return options;
        }

        void RowMenu(Profile p)
        {
            var menu = BuildMenu();
            menu.Items.Add("Edit", null, delegate { Run(() => EditProfile(p)); });
            menu.Items.Add("Copy profile", null, delegate { Run(() => Editor(null, CopyOptions(p), p.Name + " copy")); });
            menu.Items.Add("Verify", null, delegate { Run(() => Launch(p, true)); }).Enabled = verified;
            menu.Items.Add("Clean cache", null, delegate { Run(p.Clean); }).Enabled = verified && CanStart(p);
            if (Folder != null) menu.Items.Add("Remove from folder", null, delegate
            {
                Run(delegate { data.For(p).Folders.Remove(Folder); Save(); });
            });
            if (View == 0) menu.Items.Add("Delete", null, delegate
            {
                selected.Clear();
                selected.Add(p);
                Run(DeleteSelected);
            }).Enabled = verified && CanStart(p);
            if (loadError != null) foreach (ToolStripItem item in menu.Items) item.Enabled = false;
            menu.Show(Cursor.Position);
        }

        void Launch(Profile p, bool manual)
        {
            if (p == null || p.Closing || probes.ContainsKey(p)) return;
            var d = data.For(p);
            bool check = manual || d.Last == null || d.Last.Key != d.Options.Key;
            Probe probe = check ? new Probe(d.Options.Key) : null;
            try
            {
                p.Open(d.Options, probe == null ? null : probe.Url);
                if (probe != null) probes.Add(p, probe);
            }
            catch
            {
                if (probe != null) probe.Dispose();
                throw;
            }
        }
    }
}
