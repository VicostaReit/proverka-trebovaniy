using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace ReqCheck
{
    public class AddGameForm : Form
    {
        TextBox _name;
        TextBox _year;
        TextBox _genre;
        ComboBox _minCpu, _minGpu, _recCpu, _recGpu;
        NumericUpDown _minVram, _minRam, _minDisk;
        NumericUpDown _recVram, _recRam, _recDisk;

        public Game Result;

        public AddGameForm()
        {
            Text = "Добавить игру";
            ClientSize = new Size(700, 548);
            BackColor = T.Bg;
            ForeColor = T.Text;
            Font = Fonts.Body;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;

            Controls.Add(new Label
            {
                Text = "Новая игра",
                Font = Fonts.H2,
                ForeColor = T.Text,
                AutoSize = true,
                Location = new Point(24, 14)
            });

            _name = Box(24, 72, 420);
            _year = Box(464, 72, 80);
            _genre = Box(564, 72, 112);
            Caption("Название", 24, 52);
            Caption("Год", 464, 52);
            Caption("Жанр", 564, 52);

            Section("Минимальные требования", 112);
            Caption("Процессор", 24, 138);
            _minCpu = CpuCombo(24, 156, "Intel Core i5-8400");
            Caption("Видеокарта", 24, 188);
            _minGpu = GpuCombo(24, 206, "NVIDIA GeForce GTX 1060");
            Caption("Видеопамять, ГБ", 24, 238);
            Caption("ОЗУ, ГБ", 234, 238);
            Caption("Диск, ГБ", 444, 238);
            _minVram = Num(24, 256);
            _minRam = Num(234, 256);
            _minDisk = Num(444, 256);
            _minVram.Value = 6;
            _minRam.Value = 8;
            _minDisk.Value = 20;

            Section("Рекомендуемые требования", 300);
            Caption("Процессор", 24, 326);
            _recCpu = CpuCombo(24, 344, "Intel Core i7-8700");
            Caption("Видеокарта", 24, 376);
            _recGpu = GpuCombo(24, 394, "NVIDIA GeForce GTX 1070");
            Caption("Видеопамять, ГБ", 24, 426);
            Caption("ОЗУ, ГБ", 234, 426);
            Caption("Диск, ГБ", 444, 426);
            _recVram = Num(24, 444);
            _recRam = Num(234, 444);
            _recDisk = Num(444, 444);
            _recVram.Value = 4;
            _recRam.Value = 16;
            _recDisk.Value = 40;

            var bottom = new Panel { Dock = DockStyle.Bottom, Height = 58, BackColor = T.Bg };
            var flow = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                AutoSize = true,
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false,
                Padding = new Padding(0, 12, 18, 0),
                BackColor = T.Bg
            };
            var cancel = new Button
            {
                Text = "Отмена",
                DialogResult = DialogResult.Cancel,
                FlatStyle = FlatStyle.Flat,
                BackColor = T.Card2,
                ForeColor = T.Text,
                AutoSize = true,
                MinimumSize = new Size(0, 33),
                Padding = new Padding(16, 0, 16, 0),
                Margin = new Padding(8, 0, 0, 0)
            };
            cancel.FlatAppearance.BorderColor = T.Line;
            var ok = new Button
            {
                Text = "Добавить",
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(26, 68, 45),
                ForeColor = Color.FromArgb(150, 240, 190),
                AutoSize = true,
                MinimumSize = new Size(0, 33),
                Padding = new Padding(16, 0, 16, 0),
                Margin = new Padding(8, 0, 0, 0)
            };
            ok.FlatAppearance.BorderColor = Color.FromArgb(45, 110, 75);
            ok.Click += OkClick;
            flow.Controls.Add(cancel);
            flow.Controls.Add(ok);
            bottom.Controls.Add(flow);
            Controls.Add(bottom);

            AcceptButton = ok;
            CancelButton = cancel;
        }

        Label Caption(string text, int x, int y)
        {
            var l = new Label
            {
                Text = text,
                Location = new Point(x, y),
                AutoSize = true,
                ForeColor = T.Muted,
                Font = Fonts.Tiny
            };
            Controls.Add(l);
            return l;
        }

        void Section(string text, int y)
        {
            Controls.Add(new Label
            {
                Text = text,
                Location = new Point(24, y),
                AutoSize = true,
                ForeColor = T.Text,
                Font = Fonts.BodyB
            });
            Controls.Add(new Panel
            {
                Location = new Point(24, y + 20),
                Size = new Size(652, 1),
                BackColor = T.Line
            });
        }

        TextBox Box(int x, int y, int w)
        {
            var t = new TextBox
            {
                Location = new Point(x, y),
                Width = w,
                BorderStyle = BorderStyle.FixedSingle,
                BackColor = T.Card2,
                ForeColor = T.Text,
                Font = Fonts.Body
            };
            Controls.Add(t);
            return t;
        }

        NumericUpDown Num(int x, int y)
        {
            var n = new NumericUpDown
            {
                Location = new Point(x, y),
                Width = 92,
                Minimum = 0,
                Maximum = 2048,
                BackColor = T.Card2,
                ForeColor = T.Text,
                BorderStyle = BorderStyle.FixedSingle,
                Font = Fonts.Body
            };
            Controls.Add(n);
            return n;
        }

        ComboBox MakeCombo(int x, int y, List<HwItem> items, string def)
        {
            var c = new ComboBox
            {
                Location = new Point(x, y),
                Width = 652,
                DropDownStyle = ComboBoxStyle.DropDownList,
                DrawMode = DrawMode.OwnerDrawFixed,
                ItemHeight = 20,
                FlatStyle = FlatStyle.Flat,
                BackColor = T.Card2,
                ForeColor = T.Text,
                Font = Fonts.Body
            };
            foreach (var it in items) c.Items.Add(it);
            c.DrawItem += ComboDraw;
            c.SelectedIndex = 0;
            for (int i = 0; i < c.Items.Count; i++)
            {
                var it = c.Items[i] as HwItem;
                if (it != null && it.Name == def) { c.SelectedIndex = i; break; }
            }
            Controls.Add(c);
            return c;
        }

        static void ComboDraw(object sender, DrawItemEventArgs e)
        {
            var c = sender as ComboBox;
            if (c == null || e.Index < 0) return;
            bool sel = (e.State & DrawItemState.Selected) != 0;
            using (var b = new SolidBrush(sel ? T.Line : T.Card2))
                e.Graphics.FillRectangle(b, e.Bounds);
            string text = c.GetItemText(c.Items[e.Index]);
            TextRenderer.DrawText(e.Graphics, text, Fonts.Body,
                new Rectangle(e.Bounds.X + 5, e.Bounds.Y, e.Bounds.Width - 6, e.Bounds.Height),
                T.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        ComboBox CpuCombo(int x, int y, string def)
        {
            return MakeCombo(x, y, HwDb.Cpus.OrderBy(i => i.Name).ToList(), def);
        }

        ComboBox GpuCombo(int x, int y, string def)
        {
            return MakeCombo(x, y, HwDb.Gpus.OrderBy(i => i.Name).ToList(), def);
        }

        static HwItem Sel(ComboBox c)
        {
            return c.SelectedItem as HwItem;
        }

        static Req MakeReq(ComboBox cpu, ComboBox gpu, NumericUpDown vram, NumericUpDown ram, NumericUpDown disk)
        {
            var r = new Req();
            var c = Sel(cpu);
            var g = Sel(gpu);
            r.cpu = c != null ? c.Name : "";
            r.cpuScore = c != null ? c.Score : 0;
            r.gpu = g != null ? g.Name : "";
            r.gpuScore = g != null ? g.Score : 0;
            r.vram = (double)vram.Value;
            r.ram = (double)ram.Value;
            r.disk = (double)disk.Value;
            r.os = "Windows 10";
            return r;
        }

        void OkClick(object sender, EventArgs e)
        {
            if (_name.Text.Trim().Length == 0)
            {
                MessageBox.Show(this, "Введите название игры.", "Проверка требований",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                _name.Focus();
                return;
            }

            var g = new Game();
            g.name = _name.Text.Trim();
            g.year = _year.Text.Trim();
            g.genre = _genre.Text.Trim();
            g.min = MakeReq(_minCpu, _minGpu, _minVram, _minRam, _minDisk);
            g.rec = MakeReq(_recCpu, _recGpu, _recVram, _recRam, _recDisk);
            g.user = true;

            Result = g;
            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
