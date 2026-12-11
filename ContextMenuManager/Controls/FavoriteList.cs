using BluePointLilac.Controls;
using BluePointLilac.Methods;
using ContextMenuManager.Controls.Interfaces;
using ContextMenuManager.Methods;
using System;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace ContextMenuManager.Controls
{
    sealed class FavoriteList : MyList
    {
        public void LoadItems()
        {
            this.ClearItems();
            this.AddItem(new FavoriteTitleItem());
            this.AddItem(new FavoriteDisableItem(this));
            this.AddItem(new FavoriteExportItem(this));
            foreach(FavoriteEntry entry in FavoriteStore.Load()) AddEntry(entry);
        }

        public static void Toggle(MyListItem item)
        {
            if(item.Parent is FavoriteList list)
            {
                list.RemoveItem(item);
                return;
            }
            if(!FavoriteMarker.TryGetIdentity(item, out string kind, out string regPath)) return;
            if(FavoriteStore.Contains(kind, regPath))
            {
                FavoriteStore.Remove(kind, regPath);
                FavoriteMarker.Refresh(item);
                return;
            }
            bool added = false;
            if(item is ShellExItem shellEx) added = AddShellEx(shellEx);
            else if(item is ShellItem shell) added = AddShell(shell);
            if(added) FavoriteMarker.Refresh(item);
        }

        public void RemoveItem(MyListItem item)
        {
            string kind;
            string regPath;
            if(item is FavoriteMissingItem missing)
            {
                kind = missing.Kind;
                regPath = missing.RegPath;
            }
            else if(item is ShellExItem shellEx)
            {
                kind = "ShellEx";
                regPath = FavoriteStore.ToEnabledPath(shellEx.RegPath, shellEx.IsDragDropItem);
            }
            else if(item is ShellItem shell)
            {
                kind = "Shell";
                regPath = shell.RegPath;
            }
            else return;
            FavoriteStore.Remove(kind, regPath);
            if(this.IsHandleCreated) this.BeginInvoke(new Action(LoadItems));
            else LoadItems();
        }

        public void DisableAll()
        {
            int total = 0;
            int enabled = 0;
            foreach(Control ctr in this.Controls)
            {
                if(!(ctr is IChkVisibleItem item)) continue;
                total++;
                if(item.ItemVisible) enabled++;
            }
            if(total == 0)
            {
                AppMessageBox.Show(AppString.Message.FavoriteListEmpty, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if(enabled == 0)
            {
                AppMessageBox.Show(AppString.Message.FavoritesAlreadyOff, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            int closed = 0;
            foreach(Control ctr in this.Controls)
            {
                if(!(ctr is IChkVisibleItem item) || !item.ItemVisible) continue;
                item.ChkVisible.Checked = false;
                if(!item.ItemVisible) closed++;
            }
            if(closed > 0) ExplorerRestarter.Show();
            AppMessageBox.Show(AppString.Message.FavoritesClosed.Replace("%n", closed.ToString()),
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        public void ExportDisableReg()
        {
            string content = FavoriteRegExporter.Build(out int written, out int skipped);
            if(written == 0)
            {
                AppMessageBox.Show(AppString.Message.ExportDisableRegEmpty, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            using(SaveFileDialog dlg = new SaveFileDialog())
            {
                dlg.FileName = "关闭收藏的右键菜单.reg";
                dlg.Filter = AppString.Dialog.RegistryFile + "|*.reg";
                if(Directory.Exists(AppConfig.BackupDir)) dlg.InitialDirectory = AppConfig.BackupDir;
                if(dlg.ShowDialog() != DialogResult.OK) return;
                File.WriteAllText(dlg.FileName, content, Encoding.Unicode);
                string message = AppString.Message.ExportDisableRegDone.Replace("%n", written.ToString()).Replace("%s", dlg.FileName);
                if(skipped > 0) message += "\r\n" + AppString.Message.ExportDisableRegSkipped.Replace("%m", skipped.ToString());
                AppMessageBox.Show(message, MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        static bool AddShell(ShellItem item)
        {
            return FavoriteStore.Add(new FavoriteEntry
            {
                Kind = "Shell",
                RegPath = item.RegPath,
                Text = item.Text
            });
        }

        static bool AddShellEx(ShellExItem item)
        {
            return FavoriteStore.Add(new FavoriteEntry
            {
                Kind = "ShellEx",
                RegPath = FavoriteStore.ToEnabledPath(item.RegPath, item.IsDragDropItem),
                Text = item.Text,
                Guid = item.Guid.ToString("B"),
                DragDrop = item.IsDragDropItem
            });
        }

        void AddEntry(FavoriteEntry entry)
        {
            try
            {
                AddEntryCore(entry);
            }
            catch
            {
                this.AddItem(new FavoriteMissingItem(this, entry));
            }
        }

        void AddEntryCore(FavoriteEntry entry)
        {
            if(entry.IsShellEx)
            {
                if(!GuidEx.TryParse(entry.Guid, out Guid guid))
                {
                    this.AddItem(new FavoriteMissingItem(this, entry));
                    return;
                }
                string enabledPath = FavoriteStore.ToEnabledPath(entry.RegPath, entry.DragDrop);
                string disabledPath = FavoriteStore.ToDisabledPath(entry.RegPath, entry.DragDrop);
                if(FavoriteStore.RegKeyExists(enabledPath)) this.AddItem(new ShellExItem(guid, enabledPath));
                else if(FavoriteStore.RegKeyExists(disabledPath)) this.AddItem(new ShellExItem(guid, disabledPath));
                else this.AddItem(new FavoriteMissingItem(this, entry));
                return;
            }
            if(FavoriteStore.RegKeyExists(entry.RegPath)) this.AddItem(new ShellItem(entry.RegPath));
            else this.AddItem(new FavoriteMissingItem(this, entry));
        }

        sealed class FavoriteTitleItem : MyListItem
        {
            public FavoriteTitleItem()
            {
                this.Text = AppString.SideBar.Favorite;
                this.Image = AppImage.Star;
                this.Font = new Font(this.Font, FontStyle.Bold);
                this.ForeColor = Color.FromArgb(0, 138, 217);
            }
        }

        sealed class FavoriteDisableItem : MyListItem
        {
            public FavoriteDisableItem(FavoriteList list)
            {
                this.Text = AppString.Other.DisableFavorites;
                this.Image = AppImage.Star;
                PictureButton btnDisable = new PictureButton(AppImage.Lock);
                this.AddCtr(btnDisable);
                ToolTipBox.SetToolTip(btnDisable, AppString.Tip.DisableFavorites);
                btnDisable.MouseDown += (sender, e) => list.DisableAll();
                this.MouseDown += (sender, e) =>
                {
                    if(e.Button == MouseButtons.Left) list.DisableAll();
                };
            }
        }

        sealed class FavoriteExportItem : MyListItem
        {
            public FavoriteExportItem(FavoriteList list)
            {
                this.Text = AppString.Other.ExportDisableReg;
                this.Image = AppImage.File;
                PictureButton btnExport = new PictureButton(AppImage.Open);
                this.AddCtr(btnExport);
                ToolTipBox.SetToolTip(btnExport, AppString.Tip.ExportDisableReg);
                btnExport.MouseDown += (sender, e) => list.ExportDisableReg();
                this.MouseDown += (sender, e) =>
                {
                    if(e.Button == MouseButtons.Left) list.ExportDisableReg();
                };
            }
        }

        sealed class FavoriteMissingItem : MyListItem, IBtnShowMenuItem
        {
            public FavoriteMissingItem(FavoriteList list, FavoriteEntry entry)
            {
                this.Kind = entry.IsShellEx ? "ShellEx" : "Shell";
                this.RegPath = entry.RegPath;
                this.Text = entry.Text.IsNullOrWhiteSpace() ? RegistryEx.GetKeyName(entry.RegPath) : entry.Text;
                this.Image = AppImage.NotFound;
                BtnShowMenu = new MenuButton(this);
                ToolStripMenuItem tsiRemove = new ToolStripMenuItem(AppString.Menu.RemoveFavorite);
                tsiRemove.Click += (sender, e) => list.RemoveItem(this);
                this.ContextMenuStrip.Items.Add(tsiRemove);
                this.SetFavoriteMark(true, AppString.Other.FavoritedMark);
            }

            public string Kind { get; }
            public string RegPath { get; }
            public MenuButton BtnShowMenu { get; set; }
        }
    }

    static class FavoriteMarker
    {
        public static void Refresh(MyListItem item)
        {
            item.SetFavoriteMark(IsFavorited(item), AppString.Other.FavoritedMark);
        }

        public static string MenuText(MyListItem item)
        {
            return IsFavorited(item) ? AppString.Menu.RemoveFavorite : AppString.Menu.AddFavorite;
        }

        public static bool IsFavorited(MyListItem item)
        {
            if(item.Parent is FavoriteList) return true;
            if(!TryGetIdentity(item, out string kind, out string regPath)) return false;
            return FavoriteStore.Contains(kind, regPath);
        }

        public static bool TryGetIdentity(MyListItem item, out string kind, out string regPath)
        {
            if(item is ShellExItem shellEx)
            {
                kind = "ShellEx";
                regPath = FavoriteStore.ToEnabledPath(shellEx.RegPath, shellEx.IsDragDropItem);
                return true;
            }
            if(item is ShellItem shell)
            {
                kind = "Shell";
                regPath = shell.RegPath;
                return !regPath.IsNullOrWhiteSpace();
            }
            kind = null;
            regPath = null;
            return false;
        }
    }
}
