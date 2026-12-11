using BluePointLilac.Methods;
using Microsoft.Win32;
using System;
using System.Text;

namespace ContextMenuManager.Methods
{
    static class FavoriteRegExporter
    {
        const string OpenInNewWindowPath = @"HKEY_CLASSES_ROOT\Folder\shell\opennewwindow";

        public static string Build(out int written, out int skipped)
        {
            written = 0;
            skipped = 0;
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Windows Registry Editor Version 5.00");
            sb.AppendLine();
            sb.AppendLine("; 导入后关闭收藏列表中的右键菜单。");
            sb.AppendLine("; 软件更新把菜单加回来之后，可以再次双击本文件导入。");
            foreach(FavoriteEntry entry in FavoriteStore.Load())
            {
                try
                {
                    if(entry.IsShellEx)
                    {
                        if(AppendShellEx(sb, entry)) written++;
                        else skipped++;
                    }
                    else
                    {
                        if(AppendShell(sb, entry.RegPath)) written++;
                        else skipped++;
                    }
                }
                catch
                {
                    skipped++;
                }
            }
            sb.AppendLine();
            return sb.ToString();
        }

        static bool AppendShell(StringBuilder sb, string regPath)
        {
            if(regPath.IsNullOrWhiteSpace() || !FavoriteStore.RegKeyExists(regPath)) return false;
            sb.AppendLine();
            sb.Append('[').Append(regPath).AppendLine("]");
            sb.AppendLine("\"HideBasedOnVelocityId\"=dword:00639bc8");
            if(!regPath.StartsWith(OpenInNewWindowPath, StringComparison.OrdinalIgnoreCase))
                sb.AppendLine("\"LegacyDisable\"=\"\"");
            sb.AppendLine("\"ProgrammaticAccessOnly\"=\"\"");
            return true;
        }

        static bool AppendShellEx(StringBuilder sb, FavoriteEntry entry)
        {
            if(entry.RegPath.IsNullOrWhiteSpace()) return false;
            string enabled = FavoriteStore.ToEnabledPath(entry.RegPath, entry.DragDrop);
            string disabled = FavoriteStore.ToDisabledPath(entry.RegPath, entry.DragDrop);
            string source = null;
            if(FavoriteStore.RegKeyExists(enabled)) source = enabled;
            else if(FavoriteStore.RegKeyExists(disabled)) source = disabled;
            sb.AppendLine();
            sb.Append("[-").Append(enabled).AppendLine("]");
            sb.Append('[').Append(disabled).AppendLine("]");
            if(source != null) AppendValues(sb, source);
            else if(!entry.Guid.IsNullOrWhiteSpace())
                sb.Append("@=\"").Append(Escape(entry.Guid)).AppendLine("\"");
            return true;
        }

        static void AppendValues(StringBuilder sb, string regPath)
        {
            RegistryEx.GetRootAndSubRegPath(regPath, out RegistryKey root, out string subPath);
            using(RegistryKey key = root.OpenSubKey(subPath))
            {
                if(key == null) return;
                foreach(string name in key.GetValueNames())
                {
                    RegistryValueKind kind = key.GetValueKind(name);
                    object value = key.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                    string line = FormatValue(name, kind, value);
                    if(line != null) sb.AppendLine(line);
                }
            }
        }

        static string FormatValue(string name, RegistryValueKind kind, object value)
        {
            string prefix = name.Length == 0 ? "@" : "\"" + Escape(name) + "\"";
            switch(kind)
            {
                case RegistryValueKind.String:
                    return prefix + "=\"" + Escape(value?.ToString() ?? "") + "\"";
                case RegistryValueKind.ExpandString:
                    return prefix + "=hex(2):" + ToHex(Encoding.Unicode.GetBytes((value?.ToString() ?? "") + "\0"));
                case RegistryValueKind.DWord:
                    return prefix + "=dword:" + Convert.ToInt32(value).ToString("x8");
                case RegistryValueKind.QWord:
                    return prefix + "=hex(b):" + ToHex(BitConverter.GetBytes(Convert.ToInt64(value)));
                case RegistryValueKind.Binary:
                    return prefix + "=hex:" + ToHex((byte[])value);
                case RegistryValueKind.MultiString:
                    return prefix + "=hex(7):" + ToHex(EncodeMulti((string[])value));
                default:
                    return null;
            }
        }

        static byte[] EncodeMulti(string[] lines)
        {
            if(lines == null) lines = new string[0];
            StringBuilder text = new StringBuilder();
            foreach(string line in lines) text.Append(line).Append('\0');
            text.Append('\0');
            return Encoding.Unicode.GetBytes(text.ToString());
        }

        static string ToHex(byte[] data)
        {
            if(data == null || data.Length == 0) return "";
            string[] parts = new string[data.Length];
            for(int i = 0; i < data.Length; i++) parts[i] = data[i].ToString("x2");
            return string.Join(",", parts);
        }

        static string Escape(string text)
        {
            if(text == null) return "";
            return text.Replace("\\", "\\\\").Replace("\"", "\\\"");
        }
    }
}
