using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace ReqCheck
{
    public class ScanForm : Form
    {
        readonly List<Game> _db;
        readonly Hardware _hw;
        List<FoundGame> _items = new List<FoundGame>();
        ListBox _list;
        Label _status;
        Label _empty;
        ProgressBar _bar;
        Button _rescan;
        Button _open;
        Button _show;
        BackgroundWorker _worker;
        bool _closed;

        public Game SelectedGame;

        public ScanForm(List<Game> db, Hardware hw)
        {
            _db = new List<Game>(db ?? new List<Game>());
            _hw = hw;

            Text = "Игры на компьютере";
            ClientSize = new Size(960, 640);
            MinimumSize = new Size(820, 520);
            StartPosition = FormStartPosition.CenterParent;
            BackColor = T.Bg;
            ForeColor = T.Text;
            Font = Fonts.Body;
            ShowInTaskbar = false;
            DoubleBuffered = true;

            var header = new Panel { Dock = DockStyle.Top, Height = 76, BackColor = T.Bg };
            header.Controls.Add(new Label
            {
                Text = "Игры на компьютере",
                Font = Fonts.Heading,
                ForeColor = T.Text,
                AutoSize = true,
                Location = new Point(20, 12)
            });
            header.Controls.Add(new Label
            {
                Text = "Поиск в Steam, Epic Games, GOG и папках на дисках",
                Font = Fonts.Small,
                ForeColor = T.Muted,
                AutoSize = true,
                Location = new Point(22, 44)
            });

            var statusRow = new Panel { Dock = DockStyle.Top, Height = 26, BackColor = T.Bg, Padding = new Padding(22, 0, 22, 0) };
            _status = new Label
            {
                Dock = DockStyle.Fill,
                Font = Fonts.Tiny,
                ForeColor = T.Muted,
                Text = "Подготовка…",
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true
            };
            var barWrap = new Panel { Dock = DockStyle.Right, Width = 160, Height = 26, BackColor = T.Bg, Padding = new Padding(8, 10, 0, 10) };
            _bar = new ProgressBar { Dock = DockStyle.Fill, Style = ProgressBarStyle.Marquee, MarqueeAnimationSpeed = 28, Visible = false };
            barWrap.Controls.Add(_bar);
            statusRow.Controls.Add(_status);
            statusRow.Controls.Add(barWrap);

            var main = new Panel { Dock = DockStyle.Fill, BackColor = T.Bg, Padding = new Padding(20, 0, 20, 4) };
            var listWrap = new Panel { Dock = DockStyle.Fill, BackColor = T.Card, Padding = new Padding(8, 6, 8, 8) };
            _list = new ListBox
            {
                Dock = DockStyle.Fill,
                BackColor = T.Card,
                ForeColor = T.Text,
                BorderStyle = BorderStyle.None,
                DrawMode = DrawMode.OwnerDrawFixed,
                ItemHeight = 66,
                Font = Fonts.Body,
                IntegralHeight = false
            };
            _list.DrawItem += ListDraw;
            _list.SelectedIndexChanged += delegate { UpdateButtons(); };
            _list.DoubleClick += delegate { OpenFolder(); };
            _list.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter) ShowInBase();
            };

            _empty = new Label
            {
                Dock = DockStyle.Fill,
                Text = "Игры не найдены",
                TextAlign = ContentAlignment.MiddleCenter,
                Font = Fonts.H2,
                ForeColor = T.Muted,
                BackColor = T.Card,
                Visible = false
            };

            listWrap.Controls.Add(_list);
            listWrap.Controls.Add(_empty);
            _empty.BringToFront();
            main.Controls.Add(listWrap);

            var bottom = new Panel { Dock = DockStyle.Bottom, Height = 60, BackColor = T.Bg };
            var left = new FlowLayoutPanel
            {
                Dock = DockStyle.Left,
                AutoSize = true,
                WrapContents = false,
                Padding = new Padding(20, 12, 0, 0),
                BackColor = T.Bg
            };
            _rescan = Btn("Сканировать заново", delegate { StartScan(); });
            _open = Btn("Открыть папку", delegate { OpenFolder(); });
            _show = Btn("Показать в базе", delegate { ShowInBase(); });
            left.Controls.Add(_rescan);
            left.Controls.Add(_open);
            left.Controls.Add(_show);

            var right = new FlowLayoutPanel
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
            right.Controls.Add(close);

            bottom.Controls.Add(left);
            bottom.Controls.Add(right);

            Controls.Add(main);
            Controls.Add(bottom);
            Controls.Add(statusRow);
            Controls.Add(header);

            CancelButton = close;
            Shown += delegate { StartScan(); };
            UpdateButtons();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            _closed = true;
            base.OnFormClosed(e);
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

        void StartScan()
        {
            if (_worker != null && _worker.IsBusy) return;

            _items.Clear();
            _list.Items.Clear();
            _empty.Visible = false;
            _status.Text = "Сканирование…";
            _bar.Visible = true;
            _rescan.Enabled = false;
            _open.Enabled = false;
            _show.Enabled = false;

            var worker = new BackgroundWorker();
            worker.WorkerReportsProgress = true;
            worker.DoWork += delegate(object s, DoWorkEventArgs e)
            {
                var db = (List<Game>)e.Argument;
                e.Result = GameScanner.Scan(db, delegate(string msg)
                {
                    if (!_closed) worker.ReportProgress(0, msg);
                });
            };
            worker.ProgressChanged += delegate(object s, ProgressChangedEventArgs e)
            {
                if (IsDisposed) return;
                _status.Text = Convert.ToString(e.UserState);
            };
            worker.RunWorkerCompleted += delegate(object s, RunWorkerCompletedEventArgs e)
            {
                if (IsDisposed) return;
                _worker = null;
                _bar.Visible = false;
                _rescan.Enabled = true;

                if (e.Error != null)
                {
                    _status.Text = "Ошибка сканирования: " + e.Error.Message;
                    _empty.Visible = true;
                    _empty.Text = "Не удалось выполнить сканирование";
                    return;
                }

                _items = e.Result as List<FoundGame> ?? new List<FoundGame>();
                _list.BeginUpdate();
                _list.Items.Clear();
                foreach (var f in _items) _list.Items.Add(f.Name);
                _list.EndUpdate();

                if (_items.Count > 0)
                {
                    _list.SelectedIndex = 0;
                    _status.Text = "Найдено игр: " + _items.Count;
                }
                else
                {
                    _status.Text = "Игры не найдены";
                    _empty.Text = "Игры не найдены";
                    _empty.Visible = true;
                }
                UpdateButtons();
            };
            _worker = worker;
            worker.RunWorkerAsync(_db);
        }

        void UpdateButtons()
        {
            bool has = _list.SelectedIndex >= 0 && _list.SelectedIndex < _items.Count;
            _open.Enabled = has;
            _show.Enabled = has && _items[_list.SelectedIndex].Match != null;
        }

        FoundGame Current
        {
            get
            {
                int i = _list.SelectedIndex;
                return i >= 0 && i < _items.Count ? _items[i] : null;
            }
        }

        void OpenFolder()
        {
            var f = Current;
            if (f == null) return;
            try { Process.Start("explorer.exe", "\"" + f.Path + "\""); }
            catch { }
        }

        void ShowInBase()
        {
            var f = Current;
            if (f == null || f.Match == null) return;
            SelectedGame = f.Match;
            DialogResult = DialogResult.OK;
            Close();
        }

        void ListDraw(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= _items.Count) return;
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var f = _items[e.Index];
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

            Color col;
            string tag;
            if (f.Match != null && _hw != null)
            {
                var v = Logic.Eval(f.Match, _hw);
                col = Logic.LevelColor(v.Level);
                tag = Logic.LevelTag(v.Level);
            }
            else
            {
                col = T.Muted;
                tag = "нет в базе";
            }

            Draw.Bullet(g, r.X + 14, r.Y + 20, col, 4);

            int textX = r.X + 28;
            int tagW = 104;
            int textW = Math.Max(80, r.Width - 28 - tagW - 12);
            Draw.Text(g, f.Name, Fonts.BodyB, new Rectangle(textX, r.Y + 8, textW, 20), T.Text,
                TextFormatFlags.EndEllipsis);
            Draw.Text(g, GameScanner.FormatSize(f.Bytes) + "  ·  " + f.Source, Fonts.Tiny,
                new Rectangle(textX, r.Y + 29, textW, 16), T.Muted, TextFormatFlags.EndEllipsis);
            Draw.Text(g, f.Path, Fonts.Tiny, new Rectangle(textX, r.Y + 46, r.Width - 28 - 12, 16), T.Muted,
                TextFormatFlags.EndEllipsis);
            Draw.Text(g, tag, Fonts.Tiny, new Rectangle(r.Right - tagW - 10, r.Y + 8, tagW, 18), col,
                TextFormatFlags.Right);
        }
    }
}
