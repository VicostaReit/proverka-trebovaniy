using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace ReqCheck
{
    // Окно поиска игры в интернете: имя -> требования Steam -> вердикт для этого ПК.
    public class OnlineForm : Form
    {
        readonly Hardware _hw;
        readonly Dictionary<int, Game> _cache = new Dictionary<int, Game>();

        List<SteamGameInfo> _results = new List<SteamGameInfo>();
        ListBox _list;
        TextBox _search;
        Label _status;
        Button _searchBtn;
        Button _add;
        Button _open;
        DetailsView _details;
        Game _loaded;
        string _storeUrl;
        bool _placeholder = true;
        bool _busy;
        int _loadSeq;

        public Game Result;

        public OnlineForm(Hardware hw)
        {
            _hw = hw;

            Text = "Поиск игры в интернете";
            ClientSize = new Size(1120, 700);
            MinimumSize = new Size(980, 640);
            StartPosition = FormStartPosition.CenterParent;
            BackColor = T.Bg;
            ForeColor = T.Text;
            Font = Fonts.Body;
            ShowInTaskbar = false;
            DoubleBuffered = true;

            var header = new Panel { Dock = DockStyle.Top, Height = 76, BackColor = T.Bg };
            header.Controls.Add(new Label
            {
                Text = "Поиск игры в интернете",
                Font = Fonts.Heading,
                ForeColor = T.Text,
                AutoSize = true,
                Location = new Point(20, 12)
            });
            header.Controls.Add(new Label
            {
                Text = "Введите название — требования загрузятся из Steam и сравнятся с вашим ПК",
                Font = Fonts.Small,
                ForeColor = T.Muted,
                AutoSize = true,
                Location = new Point(22, 44)
            });

            var main = new Panel { Dock = DockStyle.Fill, BackColor = T.Bg, Padding = new Padding(20, 0, 20, 6) };
            var rightWrap = new Panel { Dock = DockStyle.Fill, BackColor = T.Bg, Padding = new Padding(12, 0, 0, 0) };
            _details = new DetailsView { Dock = DockStyle.Fill, Hw = _hw };
            rightWrap.Controls.Add(_details);

            var left = new Panel { Dock = DockStyle.Left, Width = 380, BackColor = T.Card, Padding = new Padding(12, 12, 12, 10) };
            var spacer = new Panel { Dock = DockStyle.Left, Width = 12, BackColor = T.Bg };

            var searchRow = new Panel { Dock = DockStyle.Top, Height = 36, BackColor = T.Card };
            _search = new TextBox
            {
                Dock = DockStyle.Fill,
                BorderStyle = BorderStyle.FixedSingle,
                BackColor = T.Card2,
                ForeColor = T.Muted,
                Font = Fonts.Body,
                Text = "Название игры…"
            };
            _search.Enter += SearchEnter;
            _search.Leave += SearchLeave;
            _search.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    DoSearch();
                }
            };
            searchRow.Controls.Add(_search);

            _searchBtn = Btn("Найти", delegate { DoSearch(); });
            _searchBtn.Dock = DockStyle.Bottom;
            _searchBtn.Margin = new Padding(0);

            _list = new ListBox
            {
                Dock = DockStyle.Fill,
                BackColor = T.Card,
                ForeColor = T.Text,
                BorderStyle = BorderStyle.None,
                DrawMode = DrawMode.OwnerDrawFixed,
                ItemHeight = 44,
                Font = Fonts.Body,
                IntegralHeight = false
            };
            _list.DrawItem += ListDraw;
            _list.SelectedIndexChanged += delegate { LoadSelected(); };

            _status = new Label
            {
                Dock = DockStyle.Bottom,
                Height = 44,
                Font = Fonts.Tiny,
                ForeColor = T.Muted,
                Text = "Введите название игры и нажмите «Найти».",
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true
            };

            left.Controls.Add(_list);
            left.Controls.Add(_status);
            left.Controls.Add(_searchBtn);
            left.Controls.Add(searchRow);

            main.Controls.Add(rightWrap);
            main.Controls.Add(spacer);
            main.Controls.Add(left);

            var bottom = new Panel { Dock = DockStyle.Bottom, Height = 60, BackColor = T.Bg };
            var leftFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Left,
                AutoSize = true,
                WrapContents = false,
                Padding = new Padding(20, 12, 0, 0),
                BackColor = T.Bg
            };
            _add = Btn("Добавить в мои игры", delegate { AddToMyGames(); });
            _open = Btn("Открыть в Steam", delegate { OpenStore(); });
            leftFlow.Controls.Add(_add);
            leftFlow.Controls.Add(_open);

            var rightFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                AutoSize = true,
                WrapContents = false,
                FlowDirection = FlowDirection.RightToLeft,
                Padding = new Padding(0, 12, 20, 0),
                BackColor = T.Bg
            };
            var close = Btn("Закрыть", delegate { Close(); });
            close.DialogResult = DialogResult.Cancel;
            rightFlow.Controls.Add(close);

            bottom.Controls.Add(leftFlow);
            bottom.Controls.Add(rightFlow);

            Controls.Add(main);
            Controls.Add(bottom);
            Controls.Add(header);

            CancelButton = close;
            UpdateButtons();
        }

        static Button Btn(string text, EventHandler click)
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
            _search.Text = "Название игры…";
            _search.ForeColor = T.Muted;
        }

        void SetStatus(string text, Color color)
        {
            _status.Text = text;
            _status.ForeColor = color;
        }

        void DoSearch()
        {
            if (_busy) return;
            string term = _placeholder ? "" : _search.Text.Trim();
            if (term.Length == 0)
            {
                SetStatus("Введите название игры.", T.Muted);
                return;
            }

            _busy = true;
            _searchBtn.Enabled = false;
            SetStatus("Поиск в Steam…", T.Muted);
            _loadSeq++;
            _results.Clear();
            _list.Items.Clear();
            _loaded = null;
            _details.Game = null;
            _details.Invalidate();
            UpdateButtons();

            var worker = new BackgroundWorker();
            worker.DoWork += delegate(object s, DoWorkEventArgs e)
            {
                string err;
                var found = SteamWeb.Search(term, out err);
                e.Result = new object[] { found, err };
            };
            worker.RunWorkerCompleted += delegate(object s, RunWorkerCompletedEventArgs e)
            {
                _busy = false;
                _searchBtn.Enabled = true;
                if (IsDisposed) return;

                var arr = e.Result as object[];
                var found = arr != null ? arr[0] as List<SteamGameInfo> : null;
                string err = arr != null ? arr[1] as string : null;

                if (err != null)
                {
                    SetStatus(err, T.Red);
                    return;
                }
                if (found == null || found.Count == 0)
                {
                    SetStatus("Ничего не найдено. Попробуйте другое название.", T.Muted);
                    return;
                }

                _results = found;
                _list.BeginUpdate();
                foreach (var f in _results) _list.Items.Add(f.Name);
                _list.EndUpdate();
                SetStatus("Найдено: " + _results.Count + ". Загружаю требования…", T.Muted);
                _list.SelectedIndex = 0;
            };
            worker.RunWorkerAsync();
        }

        void LoadSelected()
        {
            int i = _list.SelectedIndex;
            if (i < 0 || i >= _results.Count) return;
            var info = _results[i];

            Game cached;
            if (_cache.TryGetValue(info.Id, out cached))
            {
                ShowGame(cached, info);
                return;
            }

            SetStatus("Загрузка требований: " + info.Name + "…", T.Muted);
            _details.Game = null;
            _details.Invalidate();
            _loaded = null;
            UpdateButtons();

            int id = info.Id;
            int seq = ++_loadSeq;
            var worker = new BackgroundWorker();
            worker.DoWork += delegate(object s, DoWorkEventArgs e)
            {
                string url, err;
                var game = SteamWeb.Load(id, out url, out err);
                e.Result = new object[] { game, url, err };
            };
            worker.RunWorkerCompleted += delegate(object s, RunWorkerCompletedEventArgs e)
            {
                if (IsDisposed) return;
                if (seq != _loadSeq) return;
                var arr = e.Result as object[];
                var game = arr != null ? arr[0] as Game : null;
                string url = arr != null ? arr[1] as string : null;
                string err = arr != null ? arr[2] as string : null;

                if (err != null)
                {
                    SetStatus(err, T.Red);
                    return;
                }
                if (!SteamWeb.HasRequirements(game))
                {
                    SetStatus("В Steam для этой игры не указаны требования.", T.Red);
                    return;
                }

                _cache[id] = game;
                ShowGame(game, info);
                _storeUrl = url;
            };
            worker.RunWorkerAsync();
        }

        void ShowGame(Game game, SteamGameInfo info)
        {
            _loaded = game;
            _details.Game = game;
            _details.Invalidate();
            _storeUrl = "https://store.steampowered.com/app/" + info.Id;
            SetStatus("Требования загружены из Steam: " + game.name, T.Green);
            UpdateButtons();
        }

        void UpdateButtons()
        {
            bool ready = _loaded != null;
            _add.Enabled = ready;
            _open.Enabled = ready;
        }

        void AddToMyGames()
        {
            if (_loaded == null) return;
            Result = _loaded;
            DialogResult = DialogResult.OK;
            Close();
        }

        void OpenStore()
        {
            if (string.IsNullOrEmpty(_storeUrl)) return;
            try { Process.Start(_storeUrl); }
            catch { }
        }

        void ListDraw(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= _results.Count) return;
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var f = _results[e.Index];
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

            Draw.Text(g, f.Name, Fonts.BodyB, new Rectangle(r.X + 12, r.Y + 5, r.Width - 24, 20), T.Text,
                TextFormatFlags.EndEllipsis);
            Draw.Text(g, "Steam · " + f.Id, Fonts.Tiny, new Rectangle(r.X + 12, r.Y + 24, r.Width - 24, 14), T.Muted,
                TextFormatFlags.EndEllipsis);
        }
    }
}
