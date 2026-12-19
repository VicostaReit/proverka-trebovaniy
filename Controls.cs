using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace ReqCheck
{
    public static class Draw
    {
        public static GraphicsPath Round(Rectangle r, int radius)
        {
            var p = new GraphicsPath();
            if (radius <= 0)
            {
                p.AddRectangle(r);
                return p;
            }
            int d = radius * 2;
            if (d > r.Width) d = r.Width;
            if (d > r.Height) d = r.Height;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void Text(Graphics g, string s, Font f, Rectangle r, Color c, TextFormatFlags flags)
        {
            TextRenderer.DrawText(g, s ?? "", f, r, c,
                flags | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
        }

        public static void Bullet(Graphics g, int x, int cy, Color c, int r)
        {
            using (var b = new SolidBrush(c))
                g.FillEllipse(b, x - r, cy - r, r * 2, r * 2);
        }

        public static void Glyph(Graphics g, int level, int cx, int cy, Color fg)
        {
            using (var pen = new Pen(fg, 2.4f))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;
                if (level == 1)
                {
                    g.DrawLine(pen, cx - 5, cy - 5, cx + 5, cy + 5);
                    g.DrawLine(pen, cx + 5, cy - 5, cx - 5, cy + 5);
                }
                else if (level == 2)
                {
                    g.DrawLine(pen, cx, cy - 7, cx, cy + 1);
                    using (var b = new SolidBrush(fg)) g.FillEllipse(b, cx - 1, cy + 5, 3, 3);
                }
                else if (level == 3 || level == 4)
                {
                    g.DrawLines(pen, new Point[] {
                        new Point(cx - 6, cy),
                        new Point(cx - 1, cy + 5),
                        new Point(cx + 7, cy - 6)
                    });
                }
                else
                {
                    TextRenderer.DrawText(g, "?", Fonts.Value,
                        new Rectangle(cx - 10, cy - 10, 20, 20), fg,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                }
            }
        }
    }

    public class HwCard : Control
    {
        public string Cap = "";
        public string Val = "";
        public string Sub = "";

        public HwCard()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = T.Bg;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var p = Draw.Round(r, 10))
            {
                using (var b = new SolidBrush(T.Card)) g.FillPath(b, p);
                using (var pen = new Pen(T.Line)) g.DrawPath(pen, p);
            }
            Draw.Text(g, Cap, Fonts.Tiny, new Rectangle(14, 9, Width - 28, 16), T.Muted, TextFormatFlags.EndEllipsis);
            Draw.Text(g, Val, Fonts.Value, new Rectangle(14, 25, Width - 28, 22), T.Text, TextFormatFlags.EndEllipsis);
            Draw.Text(g, Sub, Fonts.Tiny, new Rectangle(14, 49, Width - 28, 30), T.Muted,
                TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis);
        }
    }

    public class DetailsView : Control
    {
        public Game Game;
        public Hardware Hw;

        const int Pad = 24;
        const int RowH = 44;

        public DetailsView()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = T.Bg;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            var card = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var p = Draw.Round(card, 12))
            {
                using (var b = new SolidBrush(T.Card)) g.FillPath(b, p);
                using (var pen = new Pen(T.Line)) g.DrawPath(pen, p);
            }

            if (Game == null || Hw == null)
            {
                Draw.Text(g, "Выберите игру в списке слева",
                    Fonts.H2, new Rectangle(Pad, 40, Width - Pad * 2, 30), T.Muted,
                    TextFormatFlags.Left);
                Draw.Text(g, "Программа сравнивает характеристики этого компьютера с требованиями игры.",
                    Fonts.Small, new Rectangle(Pad, 74, Width - Pad * 2, 24), T.Muted, TextFormatFlags.Left);
                return;
            }

            var v = Logic.Eval(Game, Hw);
            var ac = Logic.LevelColor(v.Level);

            Draw.Text(g, Game.name, Fonts.Title, new Rectangle(Pad, 14, Width - Pad * 2, 32), T.Text,
                TextFormatFlags.EndEllipsis);
            string sub = (Game.year ?? "") + (string.IsNullOrEmpty(Game.genre) ? "" : "  ·  " + Game.genre)
                + (Game.user ? "  ·  своя игра" : "");
            Draw.Text(g, sub, Fonts.Small, new Rectangle(Pad, 50, Width - Pad * 2, 18), T.Muted,
                TextFormatFlags.EndEllipsis);

            int bannerY = 78;
            int bannerH = 70;
            var br = new Rectangle(Pad, bannerY, Width - Pad * 2, bannerH);
            using (var p = Draw.Round(br, 10))
            {
                using (var b = new SolidBrush(Color.FromArgb(30, ac))) g.FillPath(b, p);
                using (var pen = new Pen(Color.FromArgb(90, ac))) g.DrawPath(pen, p);
            }
            using (var p = Draw.Round(new Rectangle(br.X + 1, br.Y + 12, 5, br.Height - 24), 3))
            using (var b = new SolidBrush(ac)) g.FillPath(b, p);

            int cx = br.X + 38, cy = br.Y + br.Height / 2;
            using (var b = new SolidBrush(ac)) g.FillEllipse(b, cx - 13, cy - 13, 26, 26);
            Draw.Glyph(g, v.Level == 0 ? 0 : v.Level, cx, cy, T.Bg);

            Draw.Text(g, v.Title, Fonts.Verdict, new Rectangle(br.X + 62, br.Y + 13, br.Width - 80, 26), ac,
                TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
            Draw.Text(g, v.Sub, Fonts.Small, new Rectangle(br.X + 62, br.Y + 39, br.Width - 80, 22), T.Muted,
                TextFormatFlags.Left | TextFormatFlags.EndEllipsis);

            int sectionY = bannerY + bannerH + 18;
            Draw.Text(g, "ТРЕБОВАНИЯ", Fonts.Tiny, new Rectangle(Pad, sectionY, 300, 16), T.Muted, TextFormatFlags.Left);

            int headY = sectionY + 22;
            int rowsY = headY + 24;

            int total = Width - Pad * 2;
            int c1 = (int)(total * 0.20);
            int c2 = (int)(total * 0.27);
            int c3 = (int)(total * 0.27);
            int x1 = Pad;
            int x2 = x1 + c1;
            int x3 = x2 + c2;
            int x4 = x3 + c3;

            Draw.Text(g, "КОМПОНЕНТ", Fonts.Tiny, new Rectangle(x1, headY, c1, 16), T.Muted, TextFormatFlags.Left);
            Draw.Text(g, "МИНИМУМ", Fonts.Tiny, new Rectangle(x2 + 13, headY, c2 - 13, 16), T.Muted, TextFormatFlags.Left);
            Draw.Text(g, "РЕКОМЕНДУЕТСЯ", Fonts.Tiny, new Rectangle(x3 + 13, headY, c3 - 13, 16), T.Muted, TextFormatFlags.Left);
            Draw.Text(g, "У ВАС", Fonts.Tiny, new Rectangle(x4, headY, Width - Pad - x4, 16), T.Muted, TextFormatFlags.Left);

            var rows = Logic.BuildRows(Game, Hw);
            using (var linePen = new Pen(T.Line))
            {
                for (int i = 0; i < rows.Count; i++)
                {
                    var r = rows[i];
                    int y = rowsY + i * RowH;
                    int cyMid = y + RowH / 2;

                    Draw.Text(g, r.Name, Fonts.BodyB, new Rectangle(x1, y + 4, c1 - 8, RowH - 8), T.Text,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

                    Draw.Bullet(g, x2 + 4, cyMid, Logic.StColor(r.MinSt), 3);
                    Color mc = r.MinSt == St.Fail ? T.Red : (r.MinSt == St.Warn ? T.Yellow : T.Text);
                    Draw.Text(g, r.MinText, Fonts.Body, new Rectangle(x2 + 14, y + 4, c2 - 20, RowH - 8), mc,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

                    Draw.Bullet(g, x3 + 4, cyMid, Logic.StColor(r.RecSt), 3);
                    Color rc2 = r.RecSt == St.Fail ? T.Yellow : (r.RecSt == St.Warn ? T.Yellow : T.Muted);
                    Draw.Text(g, r.RecText, Fonts.Body, new Rectangle(x3 + 14, y + 4, c3 - 20, RowH - 8), rc2,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

                    Color yc = r.MinSt == St.Fail ? T.Red : (r.MinSt == St.Warn ? T.Yellow : T.Text);
                    Draw.Text(g, r.YouText, Fonts.Body, new Rectangle(x4, y + 4, Width - Pad - x4, RowH - 8), yc,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

                    g.DrawLine(linePen, x1, y + RowH - 1, Width - Pad, y + RowH - 1);
                }
            }

            int noteY = rowsY + rows.Count * RowH + 12;
            if (Height - noteY > 24)
            {
                Draw.Text(g,
                    "Оценка приблизительная: сравниваются усреднённые баллы процессора и видеокарты, " +
                    "объём памяти и свободное место на диске. Реальный FPS зависит от разрешения, настроек и оптимизации игры.",
                    Fonts.Tiny, new Rectangle(Pad, noteY, Width - Pad * 2, Height - noteY - 10), T.Muted,
                    TextFormatFlags.WordBreak);
            }
        }
    }
}
