using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Switcher
{
    public partial class ProfileEditor : UserControl
    {
        string original;
        string Snapshot()
        {
            return new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(new
            {
                model.Name, model.Drafts, ShortcutBox.IsChecked, Notes.Text, Tags = Tags.Text, Status.SelectedItem, Quantity = Quantity.Text
            });
        }
        bool HasChanges() { return Proxy.Dirty || Snapshot() != original; }

        void PreviewColumn(object sender, DataGridAutoGeneratingColumnEventArgs e)
        {
            e.Column.Width = new DataGridLength(1,DataGridLengthUnitType.Star);
            e.Column.MinWidth = e.PropertyName == "Window" ? 105 : 85;
            if (e.PropertyName == "Startup" || e.PropertyName == "Observed")
                e.Column.Width = new DataGridLength(2,DataGridLengthUnitType.Star);
            var column = e.Column as DataGridTextColumn;
            if (column != null)
            {
                var style = new Style(typeof(TextBlock));
                style.Setters.Add(new Setter(TextBlock.ForegroundProperty,new DynamicResourceExtension("Ink")));
                style.Setters.Add(new Setter(TextBlock.TextTrimmingProperty,TextTrimming.CharacterEllipsis));
                style.Setters.Add(new Setter(ToolTipService.ToolTipProperty,new System.Windows.Data.Binding(e.PropertyName)));
                column.ElementStyle = style;
            }
        }

        void Draw()
        {
            Commit.Content = model.Editing != null ? "Save" : "Create " + model.Drafts.Count;
            DraftSwitcher.Visibility = Visibility.Collapsed;
            bool single = model.Drafts.Count == 1 && !comparing;
            var first = model.Drafts[0];
            Summary.Visibility = single ? Visibility.Visible : Visibility.Collapsed;
            Preview.Visibility = single ? Visibility.Collapsed : Visibility.Visible;
            Summary.Text = (model.Name.Trim().Length == 0 ? "New profile" : model.DraftName(0)) +
                "\n\n" + (first.Browser??"Default browser")+" · "+first.Icon + " · " + first.Language + " · " + first.Size +
                "\n" + first.StartPage + "\n" + string.Join(", ",first.Folders);
            Proxy.Quantity(QuantityValue);
            Commit.IsEnabled = Proxy.Ready && QuantityValue > 0 && model.Name.Trim().Length > 0 &&
                (model.Editing == null || model.Dirty);
            Randomize.IsEnabled = locks.Any(c => c.IsChecked != true);
            CountLabel.Text = model.Drafts.Count == 1 ? "Summary" : model.Drafts.Count + " drafts";
            bool batch = model.Drafts.Count > 1;
            GenerateButton.Visibility = Randomize.Visibility = batch ? Visibility.Visible : Visibility.Collapsed;
            var names = sessions.Profiles.Where(p => p != model.Editing).Select(p => p.Name);
            var duplicate = Enumerable.Range(0,model.Drafts.Count).Select(model.DraftName)
                .Intersect(names,StringComparer.OrdinalIgnoreCase).FirstOrDefault();
            if (duplicate != null) Commit.IsEnabled = false;
            if (comparing) { Compare(); return; }
            int selected = Preview.SelectedIndex;
            Preview.ItemsSource = model.Drafts.Select((d,i) => new
            {
                Profile = model.DraftName(i), Browser=d.Browser??"Default", Proxy = RouteLabel(i), Window = d.Size, Language = d.Language,
                Folders = string.Join(", ",d.Folders), Startup = d.StartPage, Icon = d.Icon
            }).ToArray();
            Preview.SelectedIndex = Math.Min(selected,model.Drafts.Count - 1);
            SizePreview();
            Message.Text = duplicate != null ? "Name already used · " + duplicate :
                QuantityValue == 0 ? "Enter a quantity from 1 to 100." : batch ? "Only unlocked fields vary" :
                model.Editing != null ? "Browser changes apply on restart and may need verification." :
                "Verify becomes available after saving and browser setup.";
            var size = first.Size.Split('×');
            int w,h;
            if (Commit.IsEnabled && size.Length == 2 && int.TryParse(size[0],out w) && int.TryParse(size[1],out h) &&
                (w > SystemParameters.WorkArea.Width || h > SystemParameters.WorkArea.Height))
                Message.Text = "Requested window exceeds the primary display work area.";
        }

        bool selectingDraft;
        void SwitchDraft(object sender,SelectionChangedEventArgs e)
        {
            if (selectingDraft || !comparing || DraftSwitcher.SelectedIndex < 0) return;
            index = DraftSwitcher.SelectedIndex;
            Compare();
        }

        void Compare()
        {
            Summary.Visibility = Visibility.Collapsed;
            Preview.Visibility = Visibility.Visible;
            selectingDraft = true;
            DraftSwitcher.ItemsSource = Enumerable.Range(0,model.Drafts.Count).Select(model.DraftName).ToArray();
            DraftSwitcher.SelectedIndex = index;
            DraftSwitcher.Visibility = Visibility.Visible;
            GenerateButton.Visibility = Randomize.Visibility = Visibility.Collapsed;
            CountLabel.Text = "Requested / observed";
            selectingDraft = false;
            var d = model.Drafts[index];
            var last = model.Editing == null ? null : sessions.Data.For(model.Editing).Last;
            string[] labels = {"System","Graphics","Language","Window","Time zone","CPU family / OS bits","Viewport","Camera"};
            string[] host = { Environment.OSVersion.VersionString, "—", System.Globalization.CultureInfo.CurrentCulture.Name,
                SystemParameters.PrimaryScreenWidth + "×" + SystemParameters.PrimaryScreenHeight,
                TimeZoneInfo.Local.Id, Environment.Is64BitOperatingSystem ? "64-bit" : "32-bit", "—", "—" };
            string[] expected = {"System","System",d.Language,d.Size,"System","System","—","Ask first"};
            Preview.ItemsSource = labels.Select((label,i) => new
            {
                Parameter = label, Device = host[i], Requested = expected[i],
                Observed = i == 7 ? "Not requested" : last == null ? "Pending" :
                    last.Values == null || last.Values.Length <= i || string.IsNullOrEmpty(last.Values[i]) ? "Unavailable" : last.Values[i] +
                    ((i == 2 || i == 3) && expected[i] != "System" && expected[i] != "Default" ?
                        (expected[i] == last.Values[i] ? " ✓" : " ≠") : "")
            }).ToArray();
            SizePreview();
            lastCheck = model.Editing == null ? "Automatic check on first launch" : sessions.CheckState(model.Editing);
            Message.Text = model.DraftName(index) + " · " + (BrowserChoice.Ready ? BrowserChoice.Family + " · " : "") + (last != null && last.Key != d.Key ? "Recheck required" : lastCheck);
        }

        void SizePreview()
        {
            if (Preview.Columns.Count == 0) return;
            double total = Preview.Columns.Sum(c => c.MinWidth);
            double extra = Math.Max(0,Preview.ActualWidth - total - 18);
            foreach (var col in Preview.Columns)
            {
                double share = col.Header.ToString() == "Startup" || col.Header.ToString() == "Observed" ? 2 : 1;
                col.Width = col.MinWidth + extra * share / (Preview.Columns.Count + 1);
            }
        }

    }
}
