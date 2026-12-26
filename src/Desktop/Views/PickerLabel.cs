using System;
using System.Globalization;
using System.Windows.Data;

namespace Switcher
{
    public sealed class PickerLabel : IValueConverter
    {
        public bool Icon { get; set; }

        public object Convert(object value,Type target,object parameter,CultureInfo culture)
        {
            var text = value as string;
            if (string.IsNullOrEmpty(text) || text == "System") return text;
            if (!Icon) return CultureInfo.GetCultureInfo(text).EnglishName + " · " + text;
            int index = Array.IndexOf(DraftService.Icons,text);
            return new[] { "\uE774","\uE8F2","\uE736","\uE821","\uE943","\uE715" }[Math.Max(0,index)];
        }

        public object ConvertBack(object value,Type target,object parameter,CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }
}
