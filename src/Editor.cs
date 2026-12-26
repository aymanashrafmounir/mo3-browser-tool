using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace Switcher
{
    public sealed partial class Manager
    {
        static readonly string[] Sizes = { "Default", "1280×720", "1366×768", "1440×900", "1600×900" };
        static readonly string[] Languages = { "System", "en-US", "ar-EG", "fr-FR", "de-DE", "es-ES" };
        readonly Random random = new Random();

        void EditProfile(Profile profile)
        {
            var options = profile == null ? new Settings() : data.For(profile).Options.Copy();
            options.Folders = profile == null ? new List<string>() : data.For(profile).Folders.ToList();
            if (profile == null && Folder != null) options.Folders.Add(Folder);
            Editor(profile, options, profile == null ? "" : profile.Name);
        }

        void Quick()
        {
            int number = 1;
            while (profiles.Any(p => p.Name.Equals("Profile " + number, StringComparison.OrdinalIgnoreCase))) number++;
            var options = new Settings();
            if (Folder != null) options.Folders.Add(Folder);
            AddDraft("Profile " + number, options, "", "New", "");
            Save();
        }

        void AddDraft(string name, Settings options, string notes, string state, string labels)
        {
            var profile = Profile.Create(name);
            profiles.Add(profile);
            var details = data.For(profile);
            details.Options = options.Copy();
            details.Folders = options.Folders.ToList();
            details.Note = notes;
            details.Tags = ParseTags(labels);
            details.Status = state;
            focused = profile;
        }

        public Settings Generate(Settings source, int index, Settings previous)
        {
            var draft = source.Copy();
            Func<string[], string, string, string> pick = (list, start, old) =>
            {
                int at = Math.Max(0, Array.IndexOf(list, old ?? start));
                int step = old == null ? index : random.Next(1, list.Length);
                return list[(at + step) % list.Length];
            };
            if (!source.Locks[0]) draft.Language = pick(Languages, source.Language, previous == null ? null : previous.Language);
            if (!source.Locks[1])
            {
                var pages = new[] { source.StartPage, "" }.Distinct().ToArray();
                if (pages.Length > 1) draft.StartPage = pick(pages, source.StartPage, previous == null ? null : previous.StartPage);
            }
            if (!source.Locks[2] && data.Folders.Count > 0)
            {
                var folders = data.Folders.ToArray();
                draft.Folders = new List<string> { folders.Length == 1 ? folders[0] :
                    pick(folders, source.Folders.FirstOrDefault(), previous == null ? null : previous.Folders.FirstOrDefault()) };
            }
            if (!source.Locks[3]) draft.Size = pick(Sizes, source.Size, previous == null ? null : previous.Size);
            if (!source.Locks[4]) draft.Icon = pick(Icons, source.Icon, previous == null ? null : previous.Icon);
            return draft;
        }

        ComboBox Choice(Form form, string title, int x, int y, int width, string[] values)
        {
            TextAt(form, title, x, y, width, 22);
            var choice = new ComboBox { Bounds = new Rectangle(x, y + 24, width, 30),
                DropDownStyle = ComboBoxStyle.DropDownList };
            choice.Items.AddRange(values);
            choice.SelectedIndex = 0;
            form.Controls.Add(choice);
            return choice;
        }

        Button Command(Form form, string text, int x, int y, int width, Action click)
        {
            var button = new Button { Text = text, Bounds = new Rectangle(x, y, width, 36) };
            button.Click += delegate
            {
                try { click(); }
                catch (Exception error) { MessageBox.Show(form, error.Message, Text); }
            };
            form.Controls.Add(button);
            return button;
        }

        void Editor(Profile profile, Settings initial, string title)
        {
            bool editing = profile != null;
            var details = editing ? data.For(profile) : new Details();
            using (var form = Dialog(editing ? "Edit profile" : "Create profile", 650))
            {
                form.ClientSize = new Size(1010, 650);
                form.MinimumSize = new Size(1026, 689);
                form.FormBorderStyle = FormBorderStyle.Sizable;
                form.MaximizeBox = true;
                form.AutoScroll = true;
                form.Icon = Icon;
                var name = Field(form, "Profile name", 12, title);
                name.MaxLength = 48;
                name.Width = 315;
                var quantity = new NumericUpDown { Bounds = new Rectangle(355, 40, 85, 28),
                    Minimum = 1, Maximum = 100, Value = 1, Enabled = !editing };
                TextAt(form, "Quantity", 355, 12, 95, 24);
                form.Controls.Add(quantity);
                var template = Choice(form, "Template", 463, 12, 270, new[] { "Custom" });
                template.Items.AddRange(data.Templates.Keys.ToArray());
                var language = Choice(form, "Language", 20, 88, 235, Languages);
                var url = Field(form, "Startup page · HTTP or HTTPS", 152, "");
                url.Width = 235;
                var size = Choice(form, "Window size", 20, 310, 235, Sizes);
                var icon = Choice(form, "Profile icon", 20, 374, 235, Icons);
                var state = Choice(form, "Status", 20, 438, 235, States);
                state.SelectedItem = details.Status;
                TextAt(form, "Folders", 20, 216, 235, 24);
                var folders = new CheckedListBox { Bounds = new Rectangle(20, 242, 235, 60),
                    IntegralHeight = false, CheckOnClick = true };
                folders.Items.AddRange(data.Folders.ToArray());
                form.Controls.Add(folders);
                var labels = Field(form, "Tags", 503, string.Join(", ", details.Tags));
                labels.Width = 235;
                var notes = new TextBox { Multiline = true, MaxLength = 4000, Text = details.Note,
                    Bounds = new Rectangle(322, 514, 665, 62), ScrollBars = ScrollBars.Vertical };
                TextAt(form, "Notes", 322, 486, 300, 25);
                form.Controls.Add(notes);
                var locks = new List<CheckBox>();
                foreach (int y in new[] { 111, 175, 242, 333, 397 })
                {
                    var box = new CheckBox { Appearance = Appearance.Button, FlatStyle = FlatStyle.Flat,
                        Bounds = new Rectangle(264, y, 38, 30), Font = symbols, TextAlign = ContentAlignment.MiddleCenter };
                    box.FlatAppearance.BorderSize = 0;
                    box.CheckedChanged += delegate
                    {
                        box.Text = box.Checked ? "" : "";
                        box.ForeColor = box.Checked ? Blue : Muted;
                        box.BackColor = box.Checked ? highlight : background;
                    };
                    box.AccessibleName = "Lock " + new[] { "language", "page", "folders", "size", "icon" }[locks.Count];
                    locks.Add(box);
                    form.Controls.Add(box);
                }
                var table = new DataGridView { Bounds = new Rectangle(322, 136, 665, 344),
                    BackgroundColor = surface, GridColor = line, RowHeadersVisible = false, ReadOnly = true,
                    AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeRows = false,
                    AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, BorderStyle = BorderStyle.None,
                    EnableHeadersVisualStyles = false, ColumnHeadersHeight = 36, MultiSelect = false };
                table.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
                table.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
                table.DefaultCellStyle.BackColor = surface;
                table.DefaultCellStyle.ForeColor = Ink;
                table.DefaultCellStyle.SelectionBackColor = highlight;
                table.DefaultCellStyle.SelectionForeColor = Ink;
                table.ColumnHeadersDefaultCellStyle.BackColor = background;
                table.ColumnHeadersDefaultCellStyle.ForeColor = Muted;
                table.RowTemplate.Height = 38;
                table.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom;
                notes.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom;
                form.Controls.Add(table);
                var message = TextAt(form, "", 20, 592, 645, 40);
                message.Anchor = AnchorStyles.Left | AnchorStyles.Bottom;
                var drafts = new List<Settings>();
                bool loading = false, compare = false;
                var completed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                int current = 0;
                Func<int, string> draftName = i => name.Text.Trim() + (quantity.Value == 1 ? "" : " " + (i + 1).ToString("00"));
                Func<Settings> read = () => new Settings { Language = language.Text, StartPage = url.Text.Trim(),
                    Size = size.Text, Icon = icon.Text, Folders = folders.CheckedItems.Cast<string>().ToList(),
                    Locks = locks.Select(c => c.Checked).ToArray() };
                Action<Settings> fill = value =>
                {
                    loading = true;
                    language.SelectedItem = value.Language;
                    url.Text = value.StartPage;
                    size.SelectedItem = value.Size;
                    icon.SelectedItem = value.Icon;
                    for (int i = 0; i < folders.Items.Count; i++)
                        folders.SetItemChecked(i, value.Folders.Contains((string)folders.Items[i]));
                    for (int i = 0; i < locks.Count; i++) locks[i].Checked = value.Locks[i];
                    loading = false;
                };
                Button save = null, shuffle = null;
                Action draw = delegate
                {
                    table.Columns.Clear();
                    current = Math.Min(current, drafts.Count - 1);
                    var d = drafts[current];
                    if (compare)
                    {
                        foreach (string key in new[] { "Parameter", "Your PC", "Profile", "Test page" }) table.Columns.Add(key, key);
                        var last = details.Last;
                        var actual = last == null ? null : last.Values;
                        string[] fields = { "System", "Graphics", "Language", "Window", "Time zone", "Architecture", "Viewport", "Camera" };
                        string[] host = { Environment.OSVersion.VersionString, "—", System.Globalization.CultureInfo.CurrentCulture.Name,
                            Screen.PrimaryScreen.Bounds.Size.Width + "×" + Screen.PrimaryScreen.Bounds.Size.Height,
                            TimeZoneInfo.Local.Id, Environment.Is64BitOperatingSystem ? "64-bit" : "32-bit", "—", "—" };
                        string[] expected = { "System", "System", d.Language, d.Size, "System", "System", "—", "Ask first" };
                        for (int i = 0; i < fields.Length; i++)
                        {
                            string result = i == 7 ? "Not requested" : actual == null ? "Pending" :
                                string.IsNullOrEmpty(actual[i]) ? "Unavailable" : actual[i];
                            if (actual != null && (i == 2 || i == 3) && expected[i] != "System" && expected[i] != "Default")
                                result += result == expected[i] ? " ✓" : " ≠";
                            table.Rows.Add(fields[i], host[i], expected[i], result);
                        }
                        message.Text = draftName(current) + " · " + (last == null ? "Automatic check on first launch" :
                            last.Time.ToString("g") + (last.Key == d.Key ? "" : " · Recheck required"));
                    }
                    else
                    {
                        foreach (string key in new[] { "Profile", "Window", "Language", "Folders", "Startup page", "Icon" }) table.Columns.Add(key, key);
                        for (int i = 0; i < drafts.Count; i++)
                        {
                            var row = drafts[i];
                            table.Rows.Add(draftName(i), row.Size, row.Language, string.Join(", ", row.Folders),
                                row.StartPage, row.Icon);
                        }
                        message.Text = drafts.Count + " draft(s) · Only unlocked fields vary";
                    }
                    foreach (DataGridViewColumn col in table.Columns) col.SortMode = DataGridViewColumnSortMode.NotSortable;
                    shuffle.Enabled = locks.Any(c => !c.Checked);
                    save.Text = editing ? "Save" : "Create " + drafts.Count;
                    save.Enabled = name.Text.Trim().Length > 0;
                };
                Action<bool> generate = shuffleValues =>
                {
                    var source = read();
                    var old = drafts;
                    drafts = Enumerable.Range(0, (int)quantity.Value).Select(i => Generate(source, i,
                        shuffleValues && i < old.Count ? old[i] : null)).ToList();
                    compare = false;
                    draw();
                };
                Command(form, "Save template", 750, 34, 145, delegate
                {
                    using (var prompt = Dialog("Save template", 165))
                    {
                        var field = Field(prompt, "Template name", 10, "");
                        if (!Confirm(prompt, "Save", () => field.Text.Trim().Length == 0 ||
                            template.Items.Contains(field.Text.Trim()) ? "Choose a unique name." : "")) return;
                        data.Templates.Add(field.Text.Trim(), read());
                        Save();
                        template.Items.Add(field.Text.Trim());
                        template.SelectedItem = field.Text.Trim();
                    }
                });
                Command(form, "Batch preview", 322, 88, 140, delegate { compare = false; draw(); });
                Command(form, "Compare specs", 470, 88, 150, delegate
                {
                    if (!compare && table.CurrentRow != null) current = table.CurrentRow.Index;
                    compare = true;
                    draw();
                });
                var verify = Command(form, "Verify", 630, 88, 95, delegate
                {
                    if (drafts[0].Key != details.Options.Key) throw new InvalidOperationException("Save changes before checking.");
                    compare = true;
                    draw();
                    Run(() => Launch(profile, true));
                    message.Text = "Checking in Chrome…";
                });
                verify.Enabled = editing;
                var refresh = new System.Windows.Forms.Timer { Interval = 500 };
                {
                    Reading seen = details.Last;
                    refresh.Tick += delegate
                    {
                        if (!editing || !compare || seen == details.Last) return;
                        seen = details.Last;
                        draw();
                    };
                    form.Shown += delegate { refresh.Start(); };
                    form.FormClosed += delegate { refresh.Dispose(); };
                }
                Command(form, "Generate", 20, 558, 115, () => generate(false));
                shuffle = Command(form, "Randomize", 144, 558, 140, () => generate(true));
                var cancel = Command(form, "Cancel", 733, 594, 105, () => form.Close());
                cancel.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
                form.CancelButton = cancel;
                save = Command(form, "Create", 850, 594, 137, delegate
                {
                    if (name.Text.Trim().Length == 0) return;
                    for (int i = 0; i < drafts.Count; i++)
                    {
                        if (completed.Contains(draftName(i))) continue;
                        drafts[i].Arguments();
                        drafts[i].Page();
                        if (draftName(i).Length > 48 ||
                            profiles.Any(p => p != profile && p.Name.Equals(draftName(i), StringComparison.OrdinalIgnoreCase)))
                            throw new InvalidOperationException("Check name length or duplicate: " + draftName(i));
                    }
                    if (editing)
                    {
                        profile.Rename(draftName(0));
                        details.Options = drafts[0];
                        details.Folders = drafts[0].Folders.ToList();
                        details.Note = notes.Text;
                        details.Tags = ParseTags(labels.Text);
                        details.Status = state.Text;
                    }
                    else
                    {
                        for (int i = 0; i < drafts.Count; i++)
                        {
                            if (completed.Contains(draftName(i))) continue;
                            try
                            {
                                AddDraft(draftName(i), drafts[i], notes.Text, state.Text, labels.Text);
                                completed.Add(draftName(i));
                            }
                            catch (Exception error)
                            {
                                Save();
                                message.Text = completed.Count + " created · Retry from " + draftName(i) + " · " + error.Message;
                                save.Text = "Retry remaining";
                                return;
                            }
                        }
                    }
                    Save();
                    form.Close();
                });
                save.Name = "primary";
                save.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
                fill(initial);
                StyleControls(form);
                foreach (var box in locks)
                {
                    box.Text = box.Checked ? "" : "";
                    box.ForeColor = box.Checked ? Blue : Muted;
                }
                generate(false);
                Action update = delegate
                {
                    if (loading || form.Disposing || form.IsDisposed) return;
                    var options = read();
                    for (int i = 0; i < drafts.Count; i++)
                    {
                        var d = drafts[i];
                        if (options.Locks[0] || language.Focused) d.Language = options.Language;
                        if (options.Locks[1] || url.Focused) d.StartPage = options.StartPage;
                        if (options.Locks[2] || folders.Focused) d.Folders = options.Folders.ToList();
                        if (options.Locks[3] || size.Focused) d.Size = options.Size;
                        if (options.Locks[4] || icon.Focused) d.Icon = options.Icon;
                        d.Locks = (bool[])options.Locks.Clone();
                    }
                    draw();
                };
                foreach (var box in locks) box.CheckedChanged += delegate { update(); };
                foreach (var choice in new[] { language, size, icon }) choice.SelectedIndexChanged += delegate { update(); };
                url.TextChanged += delegate { update(); };
                folders.ItemCheck += delegate { if (!loading && form.IsHandleCreated) form.BeginInvoke(update); };
                name.TextChanged += delegate { draw(); };
                quantity.ValueChanged += delegate { generate(false); };
                template.SelectedIndexChanged += delegate
                {
                    if (template.SelectedIndex > 0) { fill(data.Templates[template.Text]); generate(false); }
                };
                table.CellDoubleClick += delegate(object sender, DataGridViewCellEventArgs e)
                {
                    if (e.RowIndex >= 0 && !compare) { current = e.RowIndex; compare = true; draw(); }
                };
                form.ShowDialog(this);
            }
        }
    }
}
