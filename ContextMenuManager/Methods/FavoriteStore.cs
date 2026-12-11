using BluePointLilac.Methods;
using Microsoft.Win32;
using System;
using System.Collections.Generic;

namespace ContextMenuManager.Methods
{
    sealed class FavoriteEntry
    {
        public string Kind { get; set; }
        public string RegPath { get; set; }
        public string Text { get; set; }
        public string Guid { get; set; }
        public bool DragDrop { get; set; }

        public bool IsShellEx => Kind.Equals("ShellEx", StringComparison.OrdinalIgnoreCase);
    }

    static class FavoriteStore
    {
        static string FilePath => $@"{AppConfig.ConfigDir}\Favorites.ini";
        static HashSet<string> keySet;

        public static bool Contains(string kind, string regPath)
        {
            if(keySet == null) Remember(Load());
            return keySet.Contains(Identity(kind, regPath));
        }

        public static List<FavoriteEntry> Load()
        {
            List<FavoriteEntry> items = new List<FavoriteEntry>();
            IniReader reader = new IniReader(FilePath);
            if(!int.TryParse(reader.GetValue("Favorites", "Count"), out int count) || count <= 0) return items;
            for(int i = 0; i < count; i++)
            {
                string section = "Item" + i;
                string regPath = reader.GetValue(section, "RegPath");
                if(regPath.Length == 0) continue;
                items.Add(new FavoriteEntry
                {
                    Kind = reader.GetValue(section, "Kind"),
                    RegPath = regPath,
                    Text = reader.GetValue(section, "Text"),
                    Guid = reader.GetValue(section, "Guid"),
                    DragDrop = reader.GetValue(section, "DragDrop") == "1"
                });
            }
            return items;
        }

        public static bool Add(FavoriteEntry entry)
        {
            List<FavoriteEntry> items = Load();
            foreach(FavoriteEntry item in items)
            {
                if(Same(item, entry.Kind, entry.RegPath)) return false;
            }
            items.Add(entry);
            Save(items);
            Remember(items);
            return true;
        }

        public static void Remove(string kind, string regPath)
        {
            List<FavoriteEntry> items = Load();
            items.RemoveAll(item => Same(item, kind, regPath));
            Save(items);
            Remember(items);
        }

        public static string ToEnabledPath(string regPath, bool isDragDrop)
        {
            return RebuildHandlerPath(regPath, isDragDrop, false);
        }

        public static string ToDisabledPath(string regPath, bool isDragDrop)
        {
            return RebuildHandlerPath(regPath, isDragDrop, true);
        }

        public static bool RegKeyExists(string regPath)
        {
            try
            {
                RegistryEx.GetRootAndSubRegPath(regPath, out RegistryKey root, out string subPath);
                using(RegistryKey key = root.OpenSubKey(subPath))
                    return key != null;
            }
            catch
            {
                return false;
            }
        }

        static string RebuildHandlerPath(string regPath, bool isDragDrop, bool disabled)
        {
            string keyName = RegistryEx.GetKeyName(regPath);
            string shellExPath = RegistryEx.GetParentPath(RegistryEx.GetParentPath(regPath));
            string folder = isDragDrop
                ? (disabled ? Controls.ShellExItem.DdhParts[1] : Controls.ShellExItem.DdhParts[0])
                : (disabled ? Controls.ShellExItem.CmhParts[1] : Controls.ShellExItem.CmhParts[0]);
            return $@"{shellExPath}\{folder}\{keyName}";
        }

        static string Identity(string kind, string regPath) => (kind ?? "") + "\n" + (regPath ?? "");

        static void Remember(List<FavoriteEntry> items)
        {
            keySet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(FavoriteEntry item in items) keySet.Add(Identity(item.Kind, item.RegPath));
        }

        static bool Same(FavoriteEntry item, string kind, string regPath)
        {
            return item.Kind.Equals(kind, StringComparison.OrdinalIgnoreCase)
                && item.RegPath.Equals(regPath, StringComparison.OrdinalIgnoreCase);
        }

        static void Save(List<FavoriteEntry> items)
        {
            IniReader reader = new IniReader();
            reader.AddValue("Favorites", "Count", items.Count.ToString());
            for(int i = 0; i < items.Count; i++)
            {
                FavoriteEntry item = items[i];
                string section = "Item" + i;
                reader.AddValue(section, "Kind", item.Kind ?? "");
                reader.AddValue(section, "RegPath", item.RegPath ?? "");
                reader.AddValue(section, "Text", item.Text ?? "");
                reader.AddValue(section, "Guid", item.Guid ?? "");
                reader.AddValue(section, "DragDrop", item.DragDrop ? "1" : "0");
            }
            reader.SaveFile(FilePath);
        }
    }
}
