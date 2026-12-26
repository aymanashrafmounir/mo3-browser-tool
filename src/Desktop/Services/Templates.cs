using System;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using System.Collections.Generic;

namespace Switcher
{
    public sealed class TemplateFile
    {
        public int Version;
        public string Name;
        public Settings Options;
    }

    public static class Templates
    {
        public static string[] Names = {"Default","Work","Personal","Development","Testing"};

        public static Settings Preset(string name)
        {
            return new Settings { Pattern=name+"-{number}", Description=name+" profiles",
                Icon=name=="Development"?"Code":name=="Work"?"Work":"Browser",DefaultTags=name };
        }

        public static string Number(string pattern,IEnumerable<string> existing,int offset)
        {
            var reserved=new HashSet<string>(existing,StringComparer.OrdinalIgnoreCase);
            if(!pattern.Contains("{number}")) pattern+="-{number}";
            for(int i=1;;i++)
            {
                string candidate=pattern.Replace("{number}",i.ToString("00")).Replace("{date}",DateTime.Today.ToString("yyyy-MM-dd"));
                if(!reserved.Contains(candidate) && offset--==0) return candidate;
            }
        }

        public static void Validate(string name,Settings value)
        {
            if(string.IsNullOrWhiteSpace(name) || name.Length>48 || name.Equals("Custom",StringComparison.OrdinalIgnoreCase)
                || name.Any(char.IsControl) || value==null || value.Folders==null || value.Locks==null ||
                value.Locks.Length!=5 || !DraftService.Languages.Contains(value.Language) ||
                !DraftService.Sizes.Contains(value.Size) || !DraftService.Icons.Contains(value.Icon) ||
                value.Folders.Any(string.IsNullOrWhiteSpace) ||
                (value.Browser!=null && !BrowserAdapter.All.Any(x=>x.Family==value.Browser)) ||
                (!string.IsNullOrWhiteSpace(value.Pattern) && Number(value.Pattern,new string[0],0).Length>48))
                throw new InvalidDataException("Invalid template name, pattern or configuration.");
            if(value.ProxyReference!=null && ProxyRoute.Parse(value.ProxyReference).Authenticated)
                throw new InvalidDataException("Template proxy credentials are not supported.");
            if(value.Browser=="Firefox" && (value.ProxyReference!=null || value.Size!="Default" || value.Language!="System"))
                throw new InvalidDataException("Firefox templates need System language, Default size and no proxy.");
            if(value.Extensions!=null && value.Extensions.Length!=0)
                throw new InvalidDataException("Browser extension provisioning is unavailable.");
            value.Arguments();
            value.Page();
        }

        public static Settings Capture(Details source)
        {
            var copy=source.Options.Copy();
            copy.Browser=source.BrowserFamily??copy.Browser;
            copy.Folders=source.Folders.ToList();
            copy.DefaultNote=source.Note;
            copy.DefaultTags=String.Join(", ",source.Tags);
            return copy;
        }

        public static void Export(string file,string name,Settings value)
        {
            Validate(name,value);
            var copy=value.Copy();
            copy.ProxyReference=null;
            copy.DefaultNote="";
            foreach(var page in StartupPage.Read(copy))
            {
                Uri uri=new Uri(page.Address);
                if(!String.IsNullOrEmpty(uri.Query+uri.Fragment))
                    throw new InvalidDataException("Remove query strings and fragments before sharing a template.");
            }
            Storage.Write(file,new JavaScriptSerializer().Serialize(new TemplateFile {Name=name,Version=1,Options=copy}));
        }

        public static TemplateFile Import(string file)
        {
            if(new FileInfo(file).Length>262144) throw new InvalidDataException("Template exceeds 256 KiB.");
            var item=new JavaScriptSerializer {RecursionLimit=16}.Deserialize<TemplateFile>(File.ReadAllText(file));
            if(item==null || item.Version!=1 || item.Options==null || item.Options.ProxyReference!=null)
                throw new InvalidDataException("Unsupported template version or proxy reference.");
            Validate(item.Name,item.Options);
            return item;
        }
    }
}
