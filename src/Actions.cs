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
        void Save()
        {
            try { data.Save(); }
            catch
            {
                data = Organization.Load();
                ReloadFilters();
                RenderRows();
                throw;
            }
            ReloadFilters();
        }

        Form Dialog(string title, int height)
        {
            return new Form { Text = title, Font = Font, ClientSize = new Size(410, height),
                StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog,
                ShowInTaskbar = false, MaximizeBox = false, MinimizeBox = false };
        }

        TextBox Field(Form form, string label, int top, string value)
        {
            TextAt(form, label, 18, top, 370, 25);
            var input = new TextBox { Bounds = new Rectangle(20, top + 28, 370, 28), Text = value };
            form.Controls.Add(input);
            return input;
        }

        bool Confirm(Form form, string label, Func<string> validate)
        {
            int y = form.ClientSize.Height - 51;
            var error = TextAt(form, "", 18, y - 34, 374, 30);
            error.ForeColor = Red;
            var save = new Button { Bounds = new Rectangle(280, y, 110, 34), Text = label };
            var cancel = new Button { Bounds = new Rectangle(165, y, 105, 34), Text = "Cancel",
                DialogResult = DialogResult.Cancel };
            form.Controls.AddRange(new Control[] { save, cancel });
            form.AcceptButton = label == "Delete" ? cancel : save;
            if (label == "Delete") form.Shown += delegate { cancel.Focus(); };
            form.CancelButton = cancel;
            save.Click += delegate
            {
                error.Text = validate();
                if (error.Text.Length == 0) form.DialogResult = DialogResult.OK;
            };
            StyleControls(form);
            return form.ShowDialog(this) == DialogResult.OK;
        }

        void AddProfile()
        {
            EditProfile(null);
        }

        static List<string> ParseTags(string value)
        {
            return value.Split(',').Select(t => t.Trim()).Where(t => t.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        void ChangeFolder(bool rename)
        {
            string old = rename ? Folder : null;
            using (var form = Dialog(rename ? "Rename folder" : "New folder", 165))
            {
                var field = Field(form, "Folder name", 10, old ?? "");
                field.MaxLength = 48;
                if (!Confirm(form, "Save", delegate
                {
                    string value = field.Text.Trim();
                    if (value.Length == 0) return "Enter a folder name.";
                    return views.Items.Cast<string>().Any(f => f != old &&
                        string.Equals(f, value, StringComparison.OrdinalIgnoreCase)) ? "Name already used." : "";
                })) return;
                string name = field.Text.Trim();
                if (old == null) data.Folders.Add(name);
                else
                {
                    data.Folders[View - 3] = name;
                    foreach (var d in data.Entries.Values)
                        if (d.Folders.Remove(old)) d.Folders.Add(name);
                }
                Save();
                views.SelectedIndex = data.Folders.IndexOf(name) + 3;
            }
        }

        void RemoveFolder()
        {
            string folder = Folder;
            if (MessageBox.Show(this, "Remove " + folder + "? Profiles will stay in All Profiles.", Text,
                MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            views.SelectedIndex = 0;
            data.Folders.Remove(folder);
            foreach (var d in data.Entries.Values) d.Folders.Remove(folder);
            Save();
        }

        void Detach()
        {
            foreach (var p in selected) data.For(p).Folders.Remove(Folder);
            Save();
        }

        void FolderActions()
        {
            if (data.Folders.Count == 0)
            {
                MessageBox.Show(this, "Create a folder with + Folder first.", Text);
                return;
            }
            using (var form = Dialog("Organize profiles", 210))
            {
                TextAt(form, "Destination folder", 18, 10, 370, 25);
                var choice = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList,
                    Bounds = new Rectangle(20, 40, 370, 30) };
                choice.Items.AddRange(data.Folders.ToArray());
                choice.SelectedIndex = 0;
                var move = new CheckBox { Text = "Move from " + Folder, Visible = Folder != null,
                    Bounds = new Rectangle(20, 78, 370, 32) };
                form.Controls.AddRange(new Control[] { choice, move });
                if (!Confirm(form, "Apply", () => move.Checked && Folder == choice.Text ?
                    "Choose a different folder." : "")) return;
                foreach (var p in selected)
                {
                    var membership = data.For(p).Folders;
                    if (move.Checked) membership.Remove(Folder);
                    if (!membership.Contains(choice.Text)) membership.Add(choice.Text);
                }
                Save();
            }
        }

        void TagActions()
        {
            using (var form = Dialog("Manage tags", 210))
            {
                var field = Field(form, "Tags (comma separated)", 10, "");
                field.MaxLength = 500;
                var remove = new CheckBox { Text = "Remove these tags", Bounds = new Rectangle(20, 78, 360, 30) };
                form.Controls.Add(remove);
                if (!Confirm(form, "Apply", () => ParseTags(field.Text).Count == 0 ? "Enter a tag." : "")) return;
                var values = ParseTags(field.Text);
                foreach (var p in selected)
                {
                    var d = data.For(p);
                    d.Tags = (remove.Checked ? d.Tags.Except(values, StringComparer.OrdinalIgnoreCase) :
                        d.Tags.Union(values, StringComparer.OrdinalIgnoreCase)).ToList();
                }
                Save();
            }
        }

        void FavoriteActions()
        {
            var menu = BuildMenu();
            {
                menu.Items.Add("Add to Favorites").Tag = true;
                menu.Items.Add("Remove from Favorites").Tag = false;
                menu.ItemClicked += delegate(object sender, ToolStripItemClickedEventArgs e)
                {
                    Run(delegate
                    {
                        foreach (var p in selected) data.For(p).Favorite = (bool)e.ClickedItem.Tag;
                        Save();
                    });
                };

                menu.Show(actions, new Point(250, 36));
            }
        }

        void StartSelected()
        {
            foreach (var p in selected.Where(CanStart).ToArray()) launchQueue.Enqueue(p);
            LaunchNext();
        }

        void LaunchNext()
        {
            if (launchQueue.Count == 0) { launchTimer.Stop(); return; }
            var p = launchQueue.Dequeue();
            try
            {
                Profile.Refresh(profiles);
                if (profiles.Contains(p) && p.Pid == 0) Launch(p, false);
            }
            catch (Exception error) { feedback = p.Name + " — " + error.Message; }
            launchTimer.Enabled = launchQueue.Count > 0;
            UpdateProfiles();
        }

        void StopSelected()
        {
            var pending = launchQueue.Where(p => !selected.Contains(p)).ToArray();
            launchQueue.Clear();
            foreach (var p in pending) launchQueue.Enqueue(p);
            foreach (var p in selected.ToArray()) p.Close();
        }

        void CleanSelected()
        {
            ApplyToClosed(false);
        }

        void DeleteSelected()
        {
            if (View == 0 && loadError == null) ApplyToClosed(true);
        }

        void ApplyToClosed(bool delete)
        {
            var targets = selected.Where(CanStart).ToArray();
            int skipped = selected.Count - targets.Length;
            int succeeded = 0;
            if (targets.Length == 0) return;
            if (delete)
            {
                using (var form = Dialog("Delete permanently", 315))
                {
                    TextAt(form, "Delete these profiles and all their data?", 18, 10, 370, 30);
                    var names = new ListBox { Bounds = new Rectangle(20, 48, 370, 140) };
                    names.Items.AddRange(targets.Select(p => p.Name).ToArray());
                    form.Controls.Add(names);
                    TextAt(form, skipped + " running or queued profiles excluded", 18, 192, 370, 30);
                    if (!Confirm(form, "Delete", () => "")) return;
                }
            }
            Profile.Refresh(profiles);
            var failed = new List<string>();
            foreach (var p in targets)
            {
                if (!CanStart(p)) { skipped++; continue; }
                try
                {
                    if (delete)
                    {
                        p.Delete();
                        profiles.Remove(p);
                        data.Entries.Remove(Path.GetFileName(p.Folder));
                    }
                    else p.Clean();
                    succeeded++;
                }
                catch (Exception error) { failed.Add(p.Name + " — " + error.Message); }
            }
            if (delete) Save();
            feedback = succeeded +
                (delete ? " deleted" : " cleaned") + "   ·   " + skipped + " skipped   ·   " + failed.Count + " failed";
            if (failed.Count > 0) MessageBox.Show(this, string.Join(Environment.NewLine, failed), Text);
        }
    }
}
