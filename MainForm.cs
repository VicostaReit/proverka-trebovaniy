using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace ReqCheck
{
    public class MainForm : Form
    {
        Hardware _hw;
        List<Game> _games = new List<Game>();
        List<Game> _shown = new List<Game>();
        ListBox _list;
        TextBox _search;
        DetailsView _details;
        Label _count;
        HwCard _cCpu, _cGpu, _cRam, _cDisk, _cOs;
        bool _placeholder = true;

        public static string BaseDir
        {
            get { return AppDomain.CurrentDomain.BaseDirectory; }
        }

        public static string BuiltinPath
        {
            get { return Path.Combine(BaseDir, "games.json"); }
        }

        public static string UserPath
        {
            get { return Path.Combine(BaseDir, "my_games.json"); }
        }

        public MainForm()
        {
            Text = "Проверка требований";
            BackColor = T.Bg;
            ForeColor = T.Text;
            Font = Fonts.Body;
            ClientSize = new Size(1260, 820);
            MinimumSize = new Size(1100, 760);
            StartPosition = FormStartPosition.CenterScreen;
            DoubleBuffered = true;

            LoadGames();
            _hw = Hardware.Scan();

            BuildUi();
            UpdateHwCards();
            RefreshList();
        }

        void BuildUi()
        {
            var main = new Panel { Dock = DockStyle.Fill, BackColor = T.Bg, Padding = new Padding(16, 6, 16, 6) };

            var bottom = new Panel { Dock = DockStyle.Bottom, Height = 56, BackColor = T.Bg };

            var hwPanel = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 104,
                BackColor = T.Bg,
                Padding = new Padding(12, 0, 12, 8),
                ColumnCount = 5,
                RowCount = 1
            };
            for (int i = 0; i < 5; i++)
                hwPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, i < 2 ? 24f : 17.34f));
            hwPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            _cCpu = new HwCard();
            _cGpu = new HwCard();
            _cRam = new HwCard();
            _cDisk = new HwCard();
            _cOs = new HwCard();
            var cards = new HwCard[] { _cCpu, _cGpu, _cRam, _cDisk, _cOs };
            foreach (var c in cards)
            {
                c.Dock = DockStyle.Fill;
                c.Margin = new Padding(4, 0, 4, 0);
                hwPanel.Controls.Add(c);
            }

            var header = new Panel { Dock = DockStyle.Top, Height = 78, BackColor = T.Bg };
            header.Controls.Add(new Label
            {
                Text = "Проверка требований",
                Font = Fonts.Title,
                ForeColor = T.Text,
                AutoSize = true,
                Location = new Point(20, 12)
            });
            header.Controls.Add(new Label
            {
                Text = "Сканирование ПК и сравнение с системными требованиями игр",
                Font = Fonts.Small,
                ForeColor = T.Muted,
                AutoSize = true,
                Location = new Point(23, 48)
            });

            Controls.Add(main);
            Controls.Add(bottom);
            Controls.Add(hwPanel);
            Controls.Add(header);

            BuildBottom(bottom);

            var left = new Panel { Dock = DockStyle.Left, Width = 350, BackColor = T.Card, Padding = new Padding(12, 10, 12, 12) };
            var spacer = new Panel { Dock = DockStyle.Left, Width = 12, BackColor = T.Bg };
            _details = new DetailsView { Dock = DockStyle.Fill, Hw = _hw };

            main.Controls.Add(_details);
            main.Controls.Add(spacer);
            main.Controls.Add(left);

            _list = new ListBox
            {
                Dock = DockStyle.Fill,
                BackColor = T.Card,
                ForeColor = T.Text,
                BorderStyle = BorderStyle.None,
                DrawMode = DrawMode.OwnerDrawFixed,
                ItemHeight = 54,
                Font = Fonts.Body,
                IntegralHeight = false
            };
            _list.DrawItem += ListDraw;
            _list.SelectedIndexChanged += delegate
            {
                if (_list.SelectedIndex >= 0 && _list.SelectedIndex < _shown.Count)
                {
                    _details.Game = _shown[_list.SelectedIndex];
                    _details.Invalidate();
                }
            };

            var topRow = new Panel { Dock = DockStyle.Top, Height = 28, BackColor = T.Card };
            topRow.Controls.Add(new Label
            {
                Text = "ИГРЫ",
                Font = Fonts.BodyB,
                ForeColor = T.Text,
                AutoSize = true,
                Location = new Point(2, 6)
            });
            _count = new Label
            {
                Dock = DockStyle.Right,
                Width = 110,
                TextAlign = ContentAlignment.MiddleRight,
                Font = Fonts.Tiny,
                ForeColor = T.Muted
            };
            topRow.Controls.Add(_count);

            var searchWrap = new Panel { Dock = DockStyle.Top, Height = 38, BackColor = T.Card, Padding = new Padding(0, 7, 0, 7) };
            _search = new TextBox
            {
                Dock = DockStyle.Top,
                BorderStyle = BorderStyle.FixedSingle,
                BackColor = T.Card2,
                ForeColor = T.Muted,
                Font = Fonts.Body,
                Text = "Поиск игры…"
            };
            _search.Enter += SearchEnter;
            _search.Leave += SearchLeave;
            _search.TextChanged += delegate { if (!_placeholder) RefreshList(); };
            searchWrap.Controls.Add(_search);

            left.Controls.Add(_list);
            left.Controls.Add(searchWrap);
            left.Controls.Add(topRow);
        }

        void BuildBottom(Panel bottom)
        {
            var flow = new FlowLayoutPanel
            {
                Dock = DockStyle.Left,
                AutoSize = true,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Padding = new Padding(14, 12, 0, 0),
                BackColor = T.Bg
            };
            flow.Controls.Add(MakeBtn("Обновить ПК", delegate { Rescan(); }));
            flow.Controls.Add(MakeBtn("Найти игры", delegate { ScanGames(); }));
            flow.Controls.Add(MakeBtn("Найти в интернете", delegate { OnlineSearch(); }));
            flow.Controls.Add(MakeBtn("Добавить игру", delegate { AddGame(); }));
            flow.Controls.Add(MakeBtn("Удалить", delegate { DeleteGame(); }));
            flow.Controls.Add(MakeBtn("Папка программы", delegate
            {
                try { Process.Start("explorer.exe", BaseDir); } catch { }
            }));
            bottom.Controls.Add(flow);

            bottom.Controls.Add(new Label
            {
                Dock = DockStyle.Right,
                AutoSize = true,
                Padding = new Padding(0, 18, 20, 0),
                Font = Fonts.Tiny,
                ForeColor = T.Muted,
                Text = "Оценка приблизительная · данные берутся из базы games.json"
            });
        }

        static Button MakeBtn(string text, EventHandler click)
        {
            var b = new Button
            {
                Text = text,
                FlatStyle = FlatStyle.Flat,
                BackColor = T.Card2,
                ForeColor = T.Text,
                Font = Fonts.Body,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                MinimumSize = new Size(0, 33),
                Padding = new Padding(12, 0, 12, 0),
                Margin = new Padding(0, 0, 8, 0),
                Cursor = Cursors.Hand,
                UseVisualStyleBackColor = false
            };
            b.FlatAppearance.BorderColor = T.Line;
            b.FlatAppearance.MouseOverBackColor = Color.FromArgb(40, 49, 66);
            b.FlatAppearance.MouseDownBackColor = Color.FromArgb(48, 59, 80);
            b.Click += click;
            return b;
        }

        void SearchEnter(object s, EventArgs e)
        {
            if (!_placeholder) return;
            _placeholder = false;
            _search.Text = "";
            _search.ForeColor = T.Text;
        }

        void SearchLeave(object s, EventArgs e)
        {
            if (_search.Text.Trim().Length > 0) return;
            _placeholder = true;
            _search.Text = "Поиск игры…";
            _search.ForeColor = T.Muted;
            RefreshList();
        }

        void UpdateHwCards()
        {
            _cCpu.Cap = "ПРОЦЕССОР";
            _cCpu.Val = _hw.CpuShort;
            _cCpu.Sub = _hw.CpuCores + " ядер / " + _hw.CpuThreads + " потоков · "
                + (_hw.CpuApprox ? "≈ " : "") + Fmt.Num(_hw.CpuScore) + " баллов";

            _cGpu.Cap = "ВИДЕОКАРТА";
            _cGpu.Val = _hw.GpuShort;
            _cGpu.Sub = (_hw.Vram > 0 ? Fmt.Gb(Math.Round(_hw.Vram)) : "видеопамять не определена")
                + (_hw.GpuScore > 0 ? " · ≈ " + Fmt.Num(_hw.GpuScore) + " баллов" : " · нет в базе");

            _cRam.Cap = "ПАМЯТЬ";
            _cRam.Val = Fmt.Gb(_hw.Ram);
            _cRam.Sub = "физическая оперативная память";

            _cDisk.Cap = "ДИСК";
            _cDisk.Val = string.IsNullOrEmpty(_hw.DiskDrive) ? "—" : _hw.DiskDrive;
            _cDisk.Sub = Fmt.Gb(Math.Round(_hw.DiskFree)) + " свободно из "
                + Math.Round(_hw.DiskTotal).ToString("0") + " ГБ";

            _cOs.Cap = "СИСТЕМА";
            _cOs.Val = _hw.OsName;
            _cOs.Sub = "DirectX " + _hw.Dx + " · 64-бит";

            foreach (var c in new HwCard[] { _cCpu, _cGpu, _cRam, _cDisk, _cOs }) c.Invalidate();
        }

        void RefreshList()
        {
            string q = _placeholder ? "" : _search.Text.Trim().ToLowerInvariant();
            _shown = _games.Where(g =>
                q.Length == 0 || (g.name ?? "").ToLowerInvariant().Contains(q)).ToList();

            _list.BeginUpdate();
            _list.Items.Clear();
            foreach (var g in _shown) _list.Items.Add(g.name);
            _list.EndUpdate();

            _count.Text = _shown.Count + " из " + _games.Count;
            if (_shown.Count > 0)
            {
                _list.SelectedIndex = 0;
                _details.Game = _shown[0];
            }
            else
            {
                _list.SelectedIndex = -1;
                _details.Game = null;
            }
            _details.Invalidate();
        }

        void ListDraw(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= _shown.Count) return;
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var item = _shown[e.Index];
            bool sel = (e.State & DrawItemState.Selected) != 0;

            var r = new Rectangle(e.Bounds.X + 6, e.Bounds.Y + 3, e.Bounds.Width - 13, e.Bounds.Height - 7);
            if (sel)
            {
                using (var p = Draw.Round(r, 8))
                {
                    using (var b = new SolidBrush(T.Card2)) g.FillPath(b, p);
                    using (var pen = new Pen(Color.FromArgb(72, 112, 190))) g.DrawPath(pen, p);
                }
            }

            var v = Logic.Eval(item, _hw);
            var col = Logic.LevelColor(v.Level);
            Draw.Bullet(g, r.X + 14, r.Y + r.Height / 2, col, 4);

            int textX = r.X + 28;
            int textW = Math.Max(60, r.Width - 28 - 92);
            Draw.Text(g, item.name, Fonts.BodyB, new Rectangle(textX, r.Y + 8, textW, 20), T.Text,
                TextFormatFlags.EndEllipsis);
            string sub = (item.year ?? "");
            if (!string.IsNullOrEmpty(item.genre))
                sub = (sub.Length > 0 ? sub + " · " : "") + item.genre;
            Draw.Text(g, sub, Fonts.Tiny, new Rectangle(textX, r.Y + 28, textW, 16), T.Muted,
                TextFormatFlags.EndEllipsis);
            Draw.Text(g, Logic.LevelTag(v.Level), Fonts.Tiny,
                new Rectangle(r.Right - 92, r.Y + 17, 76, 18), col,
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
        }

        void Rescan()
        {
            Cursor = Cursors.WaitCursor;
            try
            {
                _hw = Hardware.Scan();
                _details.Hw = _hw;
                UpdateHwCards();
                _details.Invalidate();
                _list.Invalidate();
            }
            finally
            {
                Cursor = Cursors.Default;
            }
        }

        void AddGame()
        {
            using (var f = new AddGameForm())
            {
                if (f.ShowDialog(this) != DialogResult.OK || f.Result == null) return;
                var added = f.Result;
                _games.Add(added);
                SaveUserGames();
                RefreshList();
                int idx = _shown.FindIndex(g => object.ReferenceEquals(g, added));
                if (idx >= 0)
                {
                    _list.SelectedIndex = idx;
                    _list.TopIndex = Math.Max(0, idx - 4);
                }
            }
        }

        void ScanGames()
        {
            using (var f = new ScanForm(_games, _hw))
            {
                if (f.ShowDialog(this) != DialogResult.OK || f.SelectedGame == null) return;
                SelectGame(f.SelectedGame);
            }
        }

        void OnlineSearch()
        {
            using (var f = new OnlineForm(_hw))
            {
                if (f.ShowDialog(this) != DialogResult.OK || f.Result == null) return;

                var g = f.Result;
                var existing = _games.FirstOrDefault(x =>
                    string.Equals(x.name, g.name, StringComparison.OrdinalIgnoreCase));
                if (existing != null)
                {
                    MessageBox.Show(this,
                        "Эта игра уже есть в списке.\nОткрыл её в основном окне.",
                        "Поиск в интернете", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    SelectGame(existing);
                    return;
                }

                g.user = true;
                _games.Add(g);
                SaveUserGames();
                RefreshList();
                SelectGame(g);
            }
        }

        void SelectGame(Game g)
        {
            if (g == null) return;
            if (_placeholder)
            {
                _placeholder = false;
                _search.ForeColor = T.Text;
            }
            if (_search.Text.Length > 0) _search.Text = "";
            RefreshList();

            int idx = _shown.FindIndex(x => object.ReferenceEquals(x, g) || x.name == g.name);
            if (idx < 0) return;
            _list.SelectedIndex = idx;
            _list.TopIndex = Math.Max(0, idx - 4);
        }

        void DeleteGame()
        {
            if (_list.SelectedIndex < 0 || _list.SelectedIndex >= _shown.Count) return;
            var g = _shown[_list.SelectedIndex];
            if (!g.user)
            {
                MessageBox.Show(this, "Встроенную игру удалить нельзя.\nМожно удалить только игру, добавленную вручную.",
                    "Удаление", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (MessageBox.Show(this, "Удалить \"" + g.name + "\"?", "Удаление",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            _games.Remove(g);
            SaveUserGames();
            RefreshList();
        }

        void LoadGames()
        {
            try
            {
                if (File.Exists(BuiltinPath))
                {
                    string json = File.ReadAllText(BuiltinPath, Encoding.UTF8);
                    var arr = new JavaScriptSerializer().Deserialize<List<Game>>(json);
                    if (arr != null)
                    {
                        foreach (var g in arr)
                        {
                            if (g == null || string.IsNullOrEmpty(g.name)) continue;
                            if (g.min == null) g.min = new Req();
                            if (g.rec == null) g.rec = g.min;
                            _games.Add(g);
                        }
                    }
                }
                else
                {
                    MessageBox.Show("Не найден файл games.json рядом с программой.",
                        "Проверка требований", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка чтения games.json:\n" + ex.Message,
                    "Проверка требований", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }

            try
            {
                if (File.Exists(UserPath))
                {
                    string json = File.ReadAllText(UserPath, Encoding.UTF8);
                    var arr = new JavaScriptSerializer().Deserialize<List<Game>>(json);
                    if (arr != null)
                    {
                        foreach (var g in arr)
                        {
                            if (g == null || string.IsNullOrEmpty(g.name)) continue;
                            if (_games.Any(x => string.Equals(x.name, g.name, StringComparison.OrdinalIgnoreCase))) continue;
                            if (g.min == null) g.min = new Req();
                            if (g.rec == null) g.rec = g.min;
                            g.user = true;
                            _games.Add(g);
                        }
                    }
                }
            }
            catch { }
        }

        void SaveUserGames()
        {
            try
            {
                var mine = _games.Where(g => g.user).ToList();
                string json = new JavaScriptSerializer().Serialize(mine);
                File.WriteAllText(UserPath, json, new UTF8Encoding(true));
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Не удалось сохранить мои игры:\n" + ex.Message,
                    "Проверка требований", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
