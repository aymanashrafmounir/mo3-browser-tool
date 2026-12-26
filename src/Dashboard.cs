using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace Switcher
{
    public sealed partial class Manager
    {
        readonly DataGridView grid = new DataGridView();
        readonly ListBox views = new ListBox();
        readonly TextBox search = new TextBox();
        readonly ComboBox tags = new ComboBox();
        readonly Label details = new Label();
        readonly Label count = new Label();
        readonly FlowLayoutPanel actions = new FlowLayoutPanel();
        readonly HashSet<Profile> selected = new HashSet<Profile>();
        readonly Queue<Profile> launchQueue = new Queue<Profile>();
        readonly System.Windows.Forms.Timer launchTimer = new System.Windows.Forms.Timer { Interval = 750 };
        Organization data;
        Profile focused;
        bool changing;
        string loadError;
        string feedback;
        int View { get { return views.SelectedIndex; } }
        string Folder { get { return View >= 3 ? data.Folders[View - 3] : null; } }

        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        static extern IntPtr SendMessage(IntPtr handle, int message, IntPtr flag, string text);

        void SetupDashboard()
        {
            try { data = Organization.Load(); }
            catch (Exception error)
            {
                data = new Organization();
                loadError = "Organization unavailable. Restore organization.json and restart. " + error.Message;
            }
            views.BorderStyle = BorderStyle.None;
            views.DrawMode = DrawMode.OwnerDrawFixed;
            views.ItemHeight = 40;
            views.DrawItem += delegate(object sender, DrawItemEventArgs e)
            {
                if (e.Index < 0) return;
                bool active = e.Index == View;
                using (var fill = new SolidBrush(active ? highlight : surface))
                    e.Graphics.FillRectangle(fill, e.Bounds);
                var box = Rectangle.Inflate(e.Bounds, -12, 0);
                string icon = new[] { "", "", "", "" }[Math.Min(3, e.Index)];
                if (e.Index < 3)
                    TextRenderer.DrawText(e.Graphics, icon, symbols, box, active ? Blue : Muted, TextFormatFlags.VerticalCenter);
                else
                {
                    using (var pen = new Pen(active ? Blue : Muted, 1.5f))
                        e.Graphics.DrawPolygon(pen, new[] { new Point(box.X, 13 + box.Y), new Point(box.X + 6, 13 + box.Y),
                            new Point(box.X + 9, 16 + box.Y), new Point(box.X + 17, 16 + box.Y),
                            new Point(box.X + 17, 27 + box.Y), new Point(box.X, 27 + box.Y) });
                }
                box.X += 27;
                box.Width -= 27;
                TextRenderer.DrawText(e.Graphics, views.Items[e.Index].ToString(), Font, box,
                    active ? Blue : Ink, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            };
            views.SelectedIndexChanged += delegate { if (!changing) RenderRows(); };
            search.AccessibleName = "Search profiles or notes";
            search.HandleCreated += delegate { SendMessage(search.Handle, 0x1501, IntPtr.Zero, search.AccessibleName); };
            search.Font = new Font("Segoe UI", 11);
            search.TextChanged += delegate { RenderRows(); };
            tags.DropDownStyle = ComboBoxStyle.DropDownList;
            tags.SelectedIndexChanged += delegate { if (!changing) RenderRows(); };
            foreach (Control c in new Control[] { views, search, tags, grid, actions, details, count })
                Controls.Add(c);
            AddButton(this, "+ Folder", delegate { ChangeFolder(false); }).Name = "newFolder";
            AddButton(this, "Rename", delegate { ChangeFolder(true); }).Name = "renameFolder";
            AddButton(this, "Remove folder", RemoveFolder).Name = "removeFolder";
            AddButton(this, "Edit", delegate { EditProfile(focused); }).Name = "edit";
            details.AutoEllipsis = true;
            details.TextAlign = ContentAlignment.MiddleLeft;
            count.TextAlign = ContentAlignment.MiddleLeft;
            count.Width = 102;
            count.Height = 36;
            actions.Controls.Add(count);
            actions.WrapContents = false;
            actions.AutoScroll = true;
            AddButton(actions, "Start", StartSelected);
            AddButton(actions, "Stop", StopSelected);
            AddButton(actions, "Folders", FolderActions);
            AddButton(actions, "Tags", TagActions);
            AddButton(actions, "Favorites", FavoriteActions);
            AddButton(actions, "Clean cache", CleanSelected);
            AddButton(actions, "Delete", DeleteSelected).ForeColor = Red;
            AddButton(actions, "Remove from folder", Detach);
            launchTimer.Tick += delegate { LaunchNext(); };

            grid.BackgroundColor = Color.White;
            grid.BorderStyle = BorderStyle.None;
            grid.RowHeadersVisible = false;
            grid.AllowUserToAddRows = grid.AllowUserToDeleteRows = grid.AllowUserToResizeRows = false;
            grid.EditMode = DataGridViewEditMode.EditProgrammatically;
            grid.MultiSelect = false;
            grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            grid.GridColor = Color.FromArgb(230, 233, 241);
            grid.EnableHeadersVisualStyles = false;
            grid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(237, 239, 246);
            grid.ColumnHeadersDefaultCellStyle.ForeColor = Muted;
            grid.ColumnHeadersHeight = 38;
            grid.RowTemplate.Height = 48;
            grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(239, 237, 255);
            grid.DefaultCellStyle.SelectionForeColor = Ink;
            grid.DefaultCellStyle.Padding = new Padding(5, 0, 5, 0);
            grid.Columns.Add(new DataGridViewCheckBoxColumn { HeaderText = "All", Width = 48 });
            Column("★", 42);
            Column("Profile", 160);
            Column("Folders", 120);
            Column("Tags", 105);
            Column("Status", 108);
            Column("Action", 84);
            Column("Notes", 150);
            Column("Status", 94);
            grid.Columns[5].HeaderText = "Browser";
            foreach (DataGridViewColumn c in grid.Columns) c.ReadOnly = c.Index != 7;
            foreach (int i in new[] { 2, 3, 4, 7 })
            {
                grid.Columns[i].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
                grid.Columns[i].MinimumWidth = 85;
            }
            grid.Columns[2].FillWeight = 125;
            grid.Columns[1].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            grid.Columns[2].DefaultCellStyle.Font = nameFont;
            grid.CellContentClick += delegate(object sender, DataGridViewCellEventArgs e)
            {
                if (e.ColumnIndex == 0) Activate(e.RowIndex, 0);
            };
            grid.CellClick += delegate(object sender, DataGridViewCellEventArgs e)
            {
                if (e.ColumnIndex != 0 && e.RowIndex >= 0) Activate(e.RowIndex, e.ColumnIndex);
            };
            grid.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (grid.CurrentCell == null || (e.KeyCode != Keys.Space && e.KeyCode != Keys.Enter)) return;
                e.Handled = true;
                Activate(grid.CurrentCell.RowIndex, e.KeyCode == Keys.Space ? 0 : grid.CurrentCell.ColumnIndex);
            };
            grid.CellPainting += PaintCell;
            ReloadFilters();
            grid.Columns[7].DefaultCellStyle.ForeColor = Muted;
        }

        void Column(string title, int width)
        {
            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = title, Width = width,
                SortMode = DataGridViewColumnSortMode.NotSortable });
        }

        Button AddButton(Control parent, string text, Action action)
        {
            var button = ActionButton(parent, text, 0, 0, 85, Color.White, action);
            button.ForeColor = Blue;
            button.FlatAppearance.MouseOverBackColor = Color.FromArgb(238, 235, 255);
            button.AutoSize = true;
            button.Margin = new Padding(2);
            return button;
        }

        void Arrange()
        {
            int width = ClientSize.Width;
            int height = ClientSize.Height;
            header.SetBounds(0, 0, width, 80);
            create.Left = width - 188;
            header.Controls["quick"].SetBounds(width - 324, 26, 128, 36);
            theme.SetBounds(width - 437, 29, 104, 30);
            Controls["fold"].SetBounds(12, 87, 40, 36);
            views.SetBounds(12, 127, data.Collapsed ? 48 : 172, height - 295);
            Controls["newFolder"].SetBounds(12, height - 158, 166, 35);
            Controls["renameFolder"].SetBounds(12, height - 119, 166, 35);
            Controls["removeFolder"].SetBounds(12, height - 80, 166, 35);
            int left = data.Collapsed ? 82 : 206;
            foreach (string key in new[] { "newFolder", "renameFolder", "removeFolder" })
                Controls[key].Visible = !data.Collapsed && (key == "newFolder" || Folder != null);
            Controls["columns"].SetBounds(width - 127, 94, 102, 35);
            Controls["verify"].SetBounds(width - 205, height - 88, 86, 36);
            int space = width - left - 24;
            section.SetBounds(left, 94, space - 120, 36);
            search.SetBounds(left, 141, space - 175, 30);
            tags.SetBounds(width - 184, 141, 160, 30);
            grid.SetBounds(left, 184, space, Math.Max(60, height - 331));
            actions.SetBounds(left, height - 141, space, 45);
            details.SetBounds(left, height - 91, space - 195, 44);
            Controls["edit"].SetBounds(width - 110, height - 88, 86, 36);
            status.SetBounds(left, height - 43, space, 38);
        }

        void ReloadFilters()
        {
            changing = true;
            int view = Math.Max(0, View);
            string tag = tags.SelectedItem as string;
            views.Items.Clear();
            views.Items.AddRange(new object[] { "All Profiles", "Running", "Favorites" });
            foreach (var folder in data.Folders) views.Items.Add(folder);
            views.SelectedIndex = view < views.Items.Count ? view : 0;
            tags.Items.Clear();
            tags.Items.Add("All tags");
            foreach (var item in profiles.SelectMany(p => data.For(p).Tags).Distinct().OrderBy(t => t))
                tags.Items.Add(item);
            tags.SelectedIndex = Math.Max(0, tags.Items.IndexOf(tag ?? ""));
            changing = false;
        }

        bool Matches(Profile p)
        {
            var d = data.For(p);
            if (View == 1 && p.Pid == 0 || View == 2 && !d.Favorite || Folder != null && !d.Folders.Contains(Folder))
                return false;
            if (tags.SelectedIndex > 0 && !d.Tags.Contains((string)tags.SelectedItem)) return false;
            string query = search.Text.Trim();
            return p.Name.IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0 ||
                d.Note.IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0;
        }

        void RenderRows()
        {
            if (changing || Disposing || IsDisposed || grid.IsDisposed) return;
            if (grid.IsCurrentCellInEditMode) return;
            var shown = profiles.Where(Matches).OrderBy(p => p.Name).ToList();
            selected.IntersectWith(shown);
            if (!shown.Contains(focused)) focused = null;
            if (!grid.Rows.Cast<DataGridViewRow>().Select(r => r.Tag).SequenceEqual(shown.Cast<object>()))
            {
                grid.Rows.Clear();
                var rows = new List<DataGridViewRow>();
                foreach (var p in shown)
                {
                    var row = new DataGridViewRow { Tag = p, Height = grid.RowTemplate.Height };
                    row.CreateCells(grid);
                    rows.Add(row);
                }
                if (rows.Count > 0) grid.Rows.AddRange(rows.ToArray());
                grid.ClearSelection();
            }
            foreach (DataGridViewRow row in grid.Rows)
            {
                var p = (Profile)row.Tag;
                var d = data.For(p);
                bool queued = launchQueue.Contains(p);
                object[] values = { selected.Contains(p), d.Favorite ? "★" : "☆", p.Name,
                    string.Join(", ", d.Folders), string.Join(", ", d.Tags),
                    p.Closing ? "Closing" : queued ? "Queued" : p.Pid != 0 ? "● Running" : "○ Closed",
                    p.Closing || queued ? "Wait" : p.Pid != 0 ? "Stop" : "Start", d.Note, d.Status };
                for (int i = 0; i < values.Length; i++)
                    if (!Equals(row.Cells[i].Value, values[i])) row.Cells[i].Value = values[i];
                Color star = d.Favorite ? Color.DarkGoldenrod : Muted;
                Color state = p.Pid != 0 ? green : Muted;
                if (row.Cells[1].Style.ForeColor != star) row.Cells[1].Style.ForeColor = star;
                if (row.Cells[5].Style.ForeColor != state) row.Cells[5].Style.ForeColor = state;
            }
            section.Text = views.SelectedItem + "   ·   " + shown.Count;
            count.Text = selected.Count + " selected";
            actions.Visible = selected.Count > 0;
            actions.Enabled = verified && !exiting;
            create.Enabled = loadError == null && !exiting;
            header.Controls["quick"].Enabled = create.Enabled;
            Controls["verify"].Visible = focused != null;
            Controls["verify"].Enabled = verified && !exiting && focused != null && !probes.ContainsKey(focused);
            Controls["newFolder"].Enabled = create.Enabled;
            Controls["renameFolder"].Visible = Controls["removeFolder"].Visible = !data.Collapsed && Folder != null;
            Controls["renameFolder"].Enabled = Controls["removeFolder"].Enabled = create.Enabled;
            Controls["edit"].Visible = focused != null;
            Controls["edit"].Enabled = create.Enabled;
            details.Text = focused == null ? (shown.Count == 0 ? "No matching profiles" : "") :
                focused.Name + (data.For(focused).Note.Length == 0 ? "" : "   ·   " + data.For(focused).Note);
            if (focused != null)
            {
                var d = data.For(focused);
                string check = probes.ContainsKey(focused) ? "Checking…" : d.Last == null ? "Pending" :
                    d.Last.Key != d.Options.Key ? "Recheck required" : "Checked " + d.Last.Time.ToString("g");
                details.Text = focused.Name + "   ·   " + check + "   ·   " + d.Note;
            }
            details.AccessibleDescription = details.Text;
            foreach (Button button in actions.Controls.OfType<Button>())
            {
                string label = button.Text;
                button.Visible = label != "Delete" && label != "Remove from folder" ||
                    label == "Delete" && View == 0 || label == "Remove from folder" && Folder != null;
                button.Enabled = label == "Start" ? selected.Any(CanStart) :
                    label == "Stop" ? selected.Any(p => p.Pid != 0 || launchQueue.Contains(p)) :
                    label == "Clean cache" ? selected.Any(CanStart) :
                    loadError == null && (label != "Delete" || selected.Any(CanStart));
            }
            if (loadError != null) status.Text = loadError;
            else if (feedback != null && verified && !exiting && profiles.All(p => p.Error == null))
                status.Text = feedback;
        }

        bool CanStart(Profile p)
        {
            return p.Pid == 0 && !launchQueue.Contains(p);
        }

        void PaintCell(object sender, DataGridViewCellPaintingEventArgs e)
        {
            if (e.RowIndex < 0 || (e.ColumnIndex != 4 && e.ColumnIndex != 6 && e.ColumnIndex != 2 && e.ColumnIndex != 8)) return;
            if (e.Value == null || grid.Rows[e.RowIndex].Tag == null) return;
            e.PaintBackground(e.ClipBounds, true);
            var box = Rectangle.Inflate(e.CellBounds, -7, -9);
            var p = (Profile)grid.Rows[e.RowIndex].Tag;
            if (e.ColumnIndex == 2)
            {
                int index = Math.Max(0, Array.IndexOf(Icons, data.For(p).Options.Icon));
                TextRenderer.DrawText(e.Graphics, Glyphs[index], symbols, box, Blue, TextFormatFlags.VerticalCenter);
                box.X += 24;
                box.Width -= 24;
                TextRenderer.DrawText(e.Graphics, p.Name, nameFont, box, Ink, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            }
            else if (e.ColumnIndex == 8)
            {
                string state = data.For(p).Status;
                Color tone = state == "Ready" ? green : state == "Working" ? Color.Orange : state == "Paused" ? Red : Blue;
                using (var brush = new SolidBrush(Color.FromArgb(30, tone))) e.Graphics.FillRectangle(brush, box);
                TextRenderer.DrawText(e.Graphics, state, Font, box, tone, TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter);
            }
            else if (e.ColumnIndex == 6)
            {
                bool start = (string)e.Value == "Start";
                using (var brush = new SolidBrush(Color.FromArgb(35, start ? green : Red)))
                    e.Graphics.FillRectangle(brush, box);
                TextRenderer.DrawText(e.Graphics, (string)e.Value, Font, box, start ? green : Red,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
            else
            {
                foreach (string tag in data.For(p).Tags)
                {
                    Color tone = new[] { Blue, green, Color.Orange, Muted }[(tag.GetHashCode() & 3)];
                    int size = Math.Min(box.Width, TextRenderer.MeasureText(tag, Font).Width + 8);
                    if (size < 18) break;
                    var chip = new Rectangle(box.X, box.Y + 3, size, box.Height - 6);
                    using (var brush = new SolidBrush(Color.FromArgb(23, tone))) e.Graphics.FillRectangle(brush, chip);
                    TextRenderer.DrawText(e.Graphics, tag, Font, chip, tone, TextFormatFlags.EndEllipsis |
                        TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter);
                    box.X += size + 5;
                    box.Width -= size + 5;
                }
            }
            e.Handled = true;
        }

        void Activate(int row, int column)
        {
            if (exiting || changing) return;
            if (row < 0)
            {
                if (column != 0) return;
                if (selected.Count == grid.Rows.Count) selected.Clear();
                else selected.UnionWith(grid.Rows.Cast<DataGridViewRow>().Select(r => (Profile)r.Tag));
            }
            else
            {
                var p = (Profile)grid.Rows[row].Tag;
                if (column == 0)
                {
                    if (!selected.Remove(p)) selected.Add(p);
                }
                else if (column == 1 && loadError == null) Run(delegate
                {
                    data.For(p).Favorite = !data.For(p).Favorite;
                    Save();
                });
                else if (column == 6 && verified && !launchQueue.Contains(p)) Run(delegate
                {
                    if (p.Pid == 0) Launch(p, false);
                    else p.Close();
                });
                else
                {
                    focused = p;
                    if (column == 7 && loadError == null) grid.BeginEdit(true);
                    if (column == 8 && loadError == null) Run(() => EditProfile(p));
                }
            }
            RenderRows();
        }
    }
}
