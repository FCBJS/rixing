// 日省 · 原生绘制基础：配色、字体、圆角卡片、文本排版（含轻量富文本）、矢量图标
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Windows.Forms;

class Palette
{
    public bool Dark;
    public Color Fg, Fg2, Fg3, Card, Card2, Stroke, Accent, Accent2, AccentSoft, Field, CardSolid, Warn, Danger;
}

class RRun
{
    public string Text;
    public Font Font;
    public Color Color;
}

class RLine
{
    public List<RRun> Runs = new List<RRun>();
    public float Width;
    public float FontHeight;
}

static class Ui
{
    public static float S = 1f;

    public static readonly Color Warn = Color.FromArgb(224, 144, 76);
    public static readonly Color Danger = Color.FromArgb(224, 85, 76);
    public static readonly Color OkGreen = Color.FromArgb(63, 163, 116);

    public static Palette MakePalette(bool dark)
    {
        Palette p = new Palette();
        p.Dark = dark;
        if (!dark)
        {
            p.Fg = Color.FromArgb(21, 22, 26);
            p.Fg2 = Color.FromArgb(92, 96, 106);
            p.Fg3 = Color.FromArgb(150, 153, 162);
            p.Card = Color.FromArgb(218, 255, 255, 255);
            p.Card2 = Color.FromArgb(140, 255, 255, 255);
            p.Stroke = Color.FromArgb(25, 15, 20, 30);
            p.Accent = Color.FromArgb(59, 108, 246);
            p.Accent2 = Color.FromArgb(138, 92, 246);
            p.AccentSoft = Color.FromArgb(34, 59, 108, 246);
            p.Field = Color.FromArgb(241, 244, 250);
            p.CardSolid = Color.FromArgb(250, 251, 253);
            p.Warn = Color.FromArgb(224, 144, 76);
            p.Danger = Color.FromArgb(224, 85, 76);
        }
        else
        {
            p.Fg = Color.FromArgb(244, 246, 250);
            p.Fg2 = Color.FromArgb(196, 201, 211);
            p.Fg3 = Color.FromArgb(140, 145, 157);
            p.Card = Color.FromArgb(196, 24, 26, 32);
            p.Card2 = Color.FromArgb(140, 24, 26, 32);
            p.Stroke = Color.FromArgb(38, 255, 255, 255);
            p.Accent = Color.FromArgb(138, 171, 255);
            p.Accent2 = Color.FromArgb(178, 145, 255);
            p.AccentSoft = Color.FromArgb(52, 138, 171, 255);
            p.Field = Color.FromArgb(45, 48, 58);
            p.CardSolid = Color.FromArgb(28, 31, 39);
            p.Warn = Color.FromArgb(230, 160, 92);
            p.Danger = Color.FromArgb(232, 104, 94);
        }
        return p;
    }

    public static Color Hex(string hex, int alpha)
    {
        if (string.IsNullOrEmpty(hex)) return Color.Gray;
        string h = hex.TrimStart('#');
        if (h.Length < 6) return Color.Gray;
        int r = Convert.ToInt32(h.Substring(0, 2), 16);
        int g = Convert.ToInt32(h.Substring(2, 2), 16);
        int b = Convert.ToInt32(h.Substring(4, 2), 16);
        return Color.FromArgb(alpha, r, g, b);
    }
    public static Color Hex(string hex) { return Hex(hex, 255); }
    public static Color Alpha(int alpha, Color c) { return Color.FromArgb(Math.Max(0, Math.Min(255, alpha)), c.R, c.G, c.B); }
    public static Color Mix(Color a, Color b, double tb)
    {
        return Color.FromArgb((int)(a.R + (b.R - a.R) * tb), (int)(a.G + (b.G - a.G) * tb), (int)(a.B + (b.B - a.B) * tb));
    }

    // ---------- 字体 ----------
    static readonly Dictionary<string, Font> FontCache = new Dictionary<string, Font>();

    static string FamilyName(bool serif, bool emoji)
    {
        if (emoji) return "Segoe UI Emoji";
        if (serif) return "SimSun";
        return "Microsoft YaHei UI";
    }

    /// <summary>逻辑像素字号（随画布缩放）。</summary>
    public static Font Font(float px, bool bold, bool serif)
    {
        return FontEx(px, bold ? FontStyle.Bold : FontStyle.Regular, serif, false, 1f);
    }

    public static Font FontEx(float px, FontStyle style, bool serif, bool emoji, float scale)
    {
        string fam = FamilyName(serif, emoji);
        float size = px * scale;
        string key = fam + "|" + size.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + "|" + (int)style;
        Font f;
        if (FontCache.TryGetValue(key, out f)) return f;
        try { f = new Font(fam, size, style, GraphicsUnit.Pixel); }
        catch
        {
            try { f = new Font(FontFamily.GenericSansSerif, size, style, GraphicsUnit.Pixel); }
            catch { f = SystemFonts.DefaultFont; }
        }
        FontCache[key] = f;
        return f;
    }

    public static Font FontScaled(float px, bool bold, bool serif, float scale)
    {
        return FontEx(px, bold ? FontStyle.Bold : FontStyle.Regular, serif, false, scale);
    }

    // ---------- 圆角 / 阴影 ----------
    public static GraphicsPath RoundRect(RectangleF r, float rad)
    {
        GraphicsPath path = new GraphicsPath();
        if (r.Width <= 0 || r.Height <= 0) { path.AddRectangle(r); return path; }
        float d = Math.Min(rad * 2f, Math.Min(r.Width, r.Height));
        if (d <= 0.5f) { path.AddRectangle(r); return path; }
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    public static void FillRound(Graphics g, Color c, RectangleF r, float rad)
    {
        if (r.Width <= 0 || r.Height <= 0 || c.A == 0) return;
        using (GraphicsPath p = RoundRect(r, rad))
        using (SolidBrush b = new SolidBrush(c))
            g.FillPath(b, p);
    }

    public static void FillRound(Graphics g, Brush b, RectangleF r, float rad)
    {
        if (r.Width <= 0 || r.Height <= 0) return;
        using (GraphicsPath p = RoundRect(r, rad)) g.FillPath(b, p);
    }

    public static void StrokeRound(Graphics g, Color c, RectangleF r, float rad, float width)
    {
        if (r.Width <= 0 || r.Height <= 0 || c.A == 0) return;
        using (GraphicsPath p = RoundRect(r, rad))
        using (Pen pen = new Pen(c, width))
        {
            pen.LineJoin = LineJoin.Round;
            g.DrawPath(pen, p);
        }
    }

    public static void StrokeRoundDashed(Graphics g, Color c, RectangleF r, float rad, float width, float dash)
    {
        if (r.Width <= 0 || r.Height <= 0 || c.A == 0) return;
        using (GraphicsPath p = RoundRect(r, rad))
        using (Pen pen = new Pen(c, width))
        {
            pen.DashStyle = DashStyle.Custom;
            pen.DashPattern = new float[] { dash, dash * 0.8f };
            pen.LineJoin = LineJoin.Round;
            g.DrawPath(pen, p);
        }
    }

    public static void Shadow(Graphics g, RectangleF r, float rad, bool dark)
    {
        if (dark) return;
        for (int i = 5; i >= 1; i--)
        {
            RectangleF rr = RectangleF.Inflate(r, i * 1.2f, i * 1.2f);
            rr.Offset(0, i * 1.6f);
            FillRound(g, Color.FromArgb(7, 10, 15, 30), rr, rad + i * 1.2f);
        }
    }

    /// <summary>标准卡片：柔和阴影 + 半透明底 + 细描边。</summary>
    public static void Card(Graphics g, Palette pal, RectangleF r, float rad, bool shadow)
    {
        if (shadow) Shadow(g, r, rad, pal.Dark);
        FillRound(g, pal.Card, r, rad);
        StrokeRound(g, pal.Stroke, r, rad, 1f);
    }

    public static void Line(Graphics g, Color c, float x1, float y1, float x2, float y2, float w)
    {
        using (Pen pen = new Pen(c, w)) g.DrawLine(pen, x1, y1, x2, y2);
    }

    public static void Circle(Graphics g, Color fill, float cx, float cy, float r)
    {
        using (SolidBrush b = new SolidBrush(fill)) g.FillEllipse(b, cx - r, cy - r, r * 2, r * 2);
    }

    public static void Ring(Graphics g, Color stroke, float cx, float cy, float r, float w)
    {
        using (Pen pen = new Pen(stroke, w)) g.DrawEllipse(pen, cx - r, cy - r, r * 2, r * 2);
    }

    // ---------- 文本排版 ----------
    static readonly StringFormat Typo = CreateTypo();
    static StringFormat CreateTypo()
    {
        StringFormat sf = new StringFormat(StringFormat.GenericTypographic);
        sf.FormatFlags = StringFormatFlags.MeasureTrailingSpaces | StringFormatFlags.NoWrap | StringFormatFlags.NoClip;
        sf.Trimming = StringTrimming.None;
        return sf;
    }
    static readonly StringFormat AlignCenter = CreateAlign(StringAlignment.Center);
    static readonly StringFormat AlignRight = CreateAlign(StringAlignment.Far);
    static StringFormat CreateAlign(StringAlignment a)
    {
        StringFormat sf = new StringFormat(StringFormat.GenericTypographic);
        sf.FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.NoClip;
        sf.Alignment = a;
        return sf;
    }

    public static float Measure(Graphics g, string text, Font f)
    {
        if (string.IsNullOrEmpty(text)) return 0f;
        return g.MeasureString(text, f, PointF.Empty, Typo).Width;
    }

    static bool IsCjk(char c)
    {
        return c >= 0x2E80;
    }

    static List<RRun> ParseRuns(string s, Font normal, Font bold, Color baseC, Color boldC, bool markup, bool serif)
    {
        List<RRun> runs = new List<RRun>();
        if (string.IsNullOrEmpty(s)) return runs;
        if (!markup)
        {
            runs.Add(MakeRun(s, normal, baseC, serif));
            return runs;
        }
        bool b = false;
        int i = 0;
        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        while (i < s.Length)
        {
            if (s[i] == '<')
            {
                if (string.CompareOrdinal(s, i, "<b>", 0, 3) == 0) { Flush(runs, sb, b ? bold : normal, b ? boldC : baseC, serif); b = true; i += 3; continue; }
                if (string.CompareOrdinal(s, i, "</b>", 0, 4) == 0) { Flush(runs, sb, b ? bold : normal, b ? boldC : baseC, serif); b = false; i += 4; continue; }
                if (string.CompareOrdinal(s, i, "<br>", 0, 4) == 0) { Flush(runs, sb, b ? bold : normal, b ? boldC : baseC, serif); runs.Add(new RRun { Text = "\n", Font = b ? bold : normal, Color = b ? boldC : baseC }); i += 4; continue; }
                if (string.CompareOrdinal(s, i, "<br/>", 0, 5) == 0) { Flush(runs, sb, b ? bold : normal, b ? boldC : baseC, serif); runs.Add(new RRun { Text = "\n", Font = b ? bold : normal, Color = b ? boldC : baseC }); i += 5; continue; }
                if (string.CompareOrdinal(s, i, "&amp;", 0, 5) == 0) { sb.Append('&'); i += 5; continue; }
                if (string.CompareOrdinal(s, i, "&lt;", 0, 4) == 0) { sb.Append('<'); i += 4; continue; }
                if (string.CompareOrdinal(s, i, "&gt;", 0, 4) == 0) { sb.Append('>'); i += 4; continue; }
                if (string.CompareOrdinal(s, i, "&quot;", 0, 6) == 0) { sb.Append('"'); i += 6; continue; }
                if (string.CompareOrdinal(s, i, "&#39;", 0, 5) == 0) { sb.Append('\''); i += 5; continue; }
            }
            sb.Append(s[i]);
            i++;
        }
        Flush(runs, sb, b ? bold : normal, b ? boldC : baseC, serif);
        return runs;
    }

    static void Flush(List<RRun> runs, System.Text.StringBuilder sb, Font f, Color c, bool serif)
    {
        if (sb.Length == 0) return;
        runs.Add(MakeRun(sb.ToString(), f, c, serif));
        sb.Length = 0;
    }

    static RRun MakeRun(string text, Font f, Color c, bool serif)
    {
        return new RRun { Text = text, Font = f, Color = c };
    }

    /// <summary>按宽度折行（中文按字、英文按词）。</summary>
    public static List<RLine> WrapRuns(Graphics g, List<RRun> runs, float maxW)
    {
        List<RLine> lines = new List<RLine>();
        RLine cur = NewLine(lines);
        foreach (RRun run in runs)
        {
            string text = run.Text ?? "";
            int i = 0;
            while (i < text.Length)
            {
                char c = text[i];
                if (c == '\n') { cur = NewLine(lines); i++; continue; }
                string tok;
                bool space = false;
                if (c == ' ' || c == '\t')
                {
                    int j = i; while (j < text.Length && (text[j] == ' ' || text[j] == '\t')) j++;
                    tok = text.Substring(i, j - i);
                    space = true;
                    i = j;
                }
                else if (c < 128 && !IsCjk(c))
                {
                    int j = i;
                    while (j < text.Length && text[j] < 128 && text[j] != ' ' && text[j] != '\t' && text[j] != '\n') j++;
                    tok = text.Substring(i, j - i);
                    i = j;
                }
                else
                {
                    int len = 1;
                    if (char.IsHighSurrogate(c) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1])) len = 2;
                    // 跳过变体选择符 / ZWJ 组合，避免把一个 emoji 拆散
                    if (len == 2)
                    {
                        int j = i + 2;
                        while (j < text.Length)
                        {
                            char n1 = text[j];
                            if (n1 == '\uFE0F' || n1 == '\uFE0E') { j++; continue; }
                            if (n1 == '\u200D' && j + 1 < text.Length) { j += 2; if (j < text.Length && char.IsLowSurrogate(text[j])) j++; continue; }
                            break;
                        }
                        len = j - i;
                    }
                    tok = text.Substring(i, len);
                    i += len;
                }
                // 全角空格也算空白
                if (tok.Length == 1 && tok[0] == '\u3000') { cur = NewLine(lines); continue; }

                float tw = Measure(g, tok, run.Font);
                if (space)
                {
                    if (cur.Width <= 0) continue;
                    if (cur.Width + tw > maxW) { cur = NewLine(lines); continue; }
                    Append(cur, run, tok, tw);
                    if (cur.FontHeight < run.Font.GetHeight(g)) cur.FontHeight = run.Font.GetHeight(g);
                    continue;
                }
                if (cur.Width + tw > maxW && cur.Width > 0) cur = NewLine(lines);
                if (tw > maxW && tok.Length > 1)
                {
                    // 超长单词：逐字断开
                    for (int k = 0; k < tok.Length; k++)
                    {
                        string ch = tok.Substring(k, 1);
                        float cw = Measure(g, ch, run.Font);
                        if (cur.Width + cw > maxW && cur.Width > 0) cur = NewLine(lines);
                        Append(cur, run, ch, cw);
                    }
                }
                else
                {
                    Append(cur, run, tok, tw);
                }
                if (cur.FontHeight < run.Font.GetHeight(g)) cur.FontHeight = run.Font.GetHeight(g);
            }
        }
        return lines;
    }

    static RLine NewLine(List<RLine> lines)
    {
        RLine l = new RLine();
        lines.Add(l);
        return l;
    }

    static void Append(RLine line, RRun style, string text, float w)
    {
        if (line.Runs.Count > 0)
        {
            RRun last = line.Runs[line.Runs.Count - 1];
            if (ReferenceEquals(last.Font, style.Font) && last.Color == style.Color)
            {
                last.Text += text;
                line.Width += w;
                return;
            }
        }
        line.Runs.Add(new RRun { Text = text, Font = style.Font, Color = style.Color });
        line.Width += w;
    }

    /// <summary>绘制折行后的行；返回总高度。</summary>
    public static float DrawLines(Graphics g, List<RLine> lines, float x, float y, float lineH)
    {
        float cy = y;
        for (int li = 0; li < lines.Count; li++)
        {
            RLine line = lines[li];
            float h = lineH > 0 ? lineH : Math.Max(line.FontHeight, 1f);
            if (line.Runs.Count > 0)
            {
                float cx = x;
                for (int ri = 0; ri < line.Runs.Count; ri++)
                {
                    RRun run = line.Runs[ri];
                    float fh = run.Font.GetHeight(g);
                    using (SolidBrush br = new SolidBrush(run.Color))
                        g.DrawString(run.Text, run.Font, br, cx, cy + (h - fh) * 0.5f + 0.5f, Typo);
                    cx += Measure(g, run.Text, run.Font);
                }
            }
            cy += h;
        }
        return cy - y;
    }

    /// <summary>按行绘制并支持对齐（单行/多行）。</summary>
    public static float DrawLinesAligned(Graphics g, List<RLine> lines, float x, float y, float lineH, StringAlignment align, float boxWidth)
    {
        float cy = y;
        for (int li = 0; li < lines.Count; li++)
        {
            RLine line = lines[li];
            float h = lineH > 0 ? lineH : Math.Max(line.FontHeight, 1f);
            float lx = x;
            if (align == StringAlignment.Center) lx = x + (boxWidth - line.Width) / 2f;
            else if (align == StringAlignment.Far) lx = x + boxWidth - line.Width;
            if (line.Runs.Count > 0)
            {
                float cx = lx;
                for (int ri = 0; ri < line.Runs.Count; ri++)
                {
                    RRun run = line.Runs[ri];
                    float fh = run.Font.GetHeight(g);
                    using (SolidBrush br = new SolidBrush(run.Color))
                        g.DrawString(run.Text, run.Font, br, cx, cy + (h - fh) * 0.5f + 0.5f, Typo);
                    cx += Measure(g, run.Text, run.Font);
                }
            }
            cy += h;
        }
        return cy - y;
    }

    public static List<RLine> Layout(Graphics g, string text, float px, bool bold, Color color, float maxW, bool serif, bool markup, Color? boldColor, bool boldBase)
    {
        Font normal = Font(px, boldBase || bold, serif);
        Font boldF = Font(px, true, serif);
        Color bc = boldColor.HasValue ? boldColor.Value : (markup ? color : color);
        List<RRun> runs = ParseRuns(text ?? "", normal, boldF, color, bc, markup, serif);
        return WrapRuns(g, runs, maxW);
    }

    /// <summary>绘制一段文本（可含 <b>/<br> 标记），返回占用高度。</summary>
    public static float Text(Graphics g, string text, float px, bool bold, Color color, float x, float y, float maxW, float lineH, bool serif)
    {
        return Text(g, text, px, bold, color, x, y, maxW, lineH, serif, false, (Color?)null, false);
    }

    public static float Text(Graphics g, string text, float px, bool bold, Color color, float x, float y, float maxW, float lineH, bool serif, bool markup, Color? boldColor, bool boldBase)
    {
        if (string.IsNullOrEmpty(text)) return 0f;
        List<RLine> lines = Layout(g, text, px, bold, color, maxW, serif, markup, boldColor, boldBase);
        return DrawLines(g, lines, x, y, lineH > 0 ? lineH : px * 1.5f);
    }

    public static float TextH(Graphics g, string text, float px, bool bold, float maxW, float lineH, bool serif, bool markup)
    {
        if (string.IsNullOrEmpty(text)) return 0f;
        List<RLine> lines = Layout(g, text, px, bold, Color.Black, maxW, serif, markup, null, false);
        return lines.Count * (lineH > 0 ? lineH : px * 1.5f);
    }

    /// <summary>单行文本，自动按 align 对齐在 [x, x+boxW] 内。</summary>
    public static void Line1(Graphics g, string text, float px, bool bold, Color color, float x, float y, float boxW, float boxH, StringAlignment align, bool serif)
    {
        if (string.IsNullOrEmpty(text)) return;
        Font f = Font(px, bold, serif);
        float tw = Measure(g, text, f);
        float tx = x;
        if (align == StringAlignment.Center) tx = x + (boxW - tw) / 2f;
        else if (align == StringAlignment.Far) tx = x + boxW - tw;
        float fh = f.GetHeight(g);
        using (SolidBrush br = new SolidBrush(color))
            g.DrawString(text, f, br, tx, y + (boxH - fh) * 0.5f + 0.5f, Typo);
    }

    /// <summary>单行截断（带省略号）。</summary>
    public static string Ellipsis(Graphics g, string text, float px, bool bold, float maxW, bool serif)
    {
        if (string.IsNullOrEmpty(text)) return "";
        Font f = Font(px, bold, serif);
        if (Measure(g, text, f) <= maxW) return text;
        string s = text;
        while (s.Length > 0)
        {
            s = s.Substring(0, s.Length - 1);
            if (Measure(g, s + "…", f) <= maxW) return s + "…";
        }
        return "";
    }

    /// <summary>把宽度限制内的文本按词折行后取前 n 行（超出省略）。</summary>
    public static List<RLine> ClampLines(Graphics g, string text, float px, bool bold, Color color, float maxW, int maxLines, bool serif)
    {
        List<RLine> all = Layout(g, text, px, bold, color, maxW, serif, false, null, false);
        if (all.Count <= maxLines) return all;
        List<RLine> cut = all.GetRange(0, maxLines);
        RLine last = cut[cut.Count - 1];
        // 末尾加省略号：去掉超出宽度的部分
        Font f = Font(px, bold, serif);
        float ellW = Measure(g, "…", f);
        while (last.Runs.Count > 0 && last.Width + ellW > maxW)
        {
            RRun r = last.Runs[last.Runs.Count - 1];
            if (r.Text.Length == 0) { last.Runs.RemoveAt(last.Runs.Count - 1); continue; }
            string nt = r.Text.Substring(0, r.Text.Length - 1);
            last.Width -= Measure(g, r.Text, r.Font) - Measure(g, nt, r.Font);
            r.Text = nt;
            if (r.Text.Length == 0) last.Runs.RemoveAt(last.Runs.Count - 1);
        }
        RRun er = new RRun();
        er.Font = f;
        er.Color = color;
        er.Text = "…";
        last.Runs.Add(er);
        last.Width += ellW;
        return cut;
    }
}

// ---------- 矢量图标 ----------
static class Ico
{
    public static void Phone(Graphics g, Color c, float cx, float cy, float s)
    {
        using (Pen p = new Pen(c, 1.6f * s))
        {
            p.LineJoin = LineJoin.Round;
            p.StartCap = LineCap.Round; p.EndCap = LineCap.Round;
            float w = 11 * s, h = 15 * s, x = cx - w / 2, y = cy - h / 2;
            using (GraphicsPath rp = Ui.RoundRect(new RectangleF(x, y, w, h), 3f * s)) g.DrawPath(p, rp);
            g.DrawLine(p, cx - 2.5f * s, y + 4f * s, cx + 2.5f * s, y + 4f * s);
            g.DrawLine(p, cx - 2.5f * s, y + 7f * s, cx + 2.5f * s, y + 7f * s);
            g.DrawLine(p, cx - 2.5f * s, y + 10f * s, cx + 0.8f * s, y + 10f * s);
        }
    }

    public static void Lines(Graphics g, Color c, float cx, float cy, float s)
    {
        using (Pen p = new Pen(c, 2f * s))
        {
            p.StartCap = LineCap.Round; p.EndCap = LineCap.Round;
            g.DrawLine(p, cx - 7 * s, cy - 5 * s, cx + 7 * s, cy - 5 * s);
            g.DrawLine(p, cx - 7 * s, cy, cx + 7 * s, cy);
            g.DrawLine(p, cx - 7 * s, cy + 5 * s, cx + 7 * s, cy + 5 * s);
        }
    }

    public static void Bar(Graphics g, Color c, float cx, float cy, float s)
    {
        using (Pen p = new Pen(c, 1.6f * s))
        {
            p.LineJoin = LineJoin.Round;
            g.DrawRectangle(p, cx - 8 * s, cy - 7 * s, 16 * s, 14 * s);
            g.DrawLine(p, cx + 1.5f * s, cy - 7 * s, cx + 1.5f * s, cy + 7 * s);
            g.DrawLine(p, cx + 4.5f * s, cy - 3.2f * s, cx + 5.6f * s, cy - 3.2f * s);
            g.DrawLine(p, cx + 4.5f * s, cy, cx + 5.6f * s, cy);
            g.DrawLine(p, cx + 4.5f * s, cy + 3.2f * s, cx + 5.6f * s, cy + 3.2f * s);
        }
    }

    public static void Gear(Graphics g, Color c, float cx, float cy, float s)
    {
        using (Pen p = new Pen(c, 1.6f * s))
        {
            p.StartCap = LineCap.Round; p.EndCap = LineCap.Round;
            g.DrawEllipse(p, cx - 3.4f * s, cy - 3.4f * s, 6.8f * s, 6.8f * s);
        }
        for (int i = 0; i < 8; i++)
        {
            double a = i * Math.PI / 4;
            float r1 = 6.2f * s, r2 = 8.4f * s;
            Ui.Line(g, c, cx + (float)Math.Cos(a) * r1, cy + (float)Math.Sin(a) * r1,
                cx + (float)Math.Cos(a) * r2, cy + (float)Math.Sin(a) * r2, 1.9f * s);
        }
    }

    public static void Back(Graphics g, Color c, float cx, float cy, float s)
    {
        using (Pen p = new Pen(c, 2.1f * s))
        {
            p.StartCap = LineCap.Round; p.EndCap = LineCap.Round; p.LineJoin = LineJoin.Round;
            g.DrawLines(p, new PointF[] { new PointF(cx + 3 * s, cy - 6 * s), new PointF(cx - 3.5f * s, cy), new PointF(cx + 3 * s, cy + 6 * s) });
        }
    }

    public static void Chev(Graphics g, Color c, float cx, float cy, float s, bool left)
    {
        using (Pen p = new Pen(c, 2f * s))
        {
            p.StartCap = LineCap.Round; p.EndCap = LineCap.Round; p.LineJoin = LineJoin.Round;
            float d = left ? -1 : 1;
            g.DrawLines(p, new PointF[] { new PointF(cx - 2.5f * s * d, cy - 5.5f * s), new PointF(cx + 2.5f * s * d, cy), new PointF(cx - 2.5f * s * d, cy + 5.5f * s) });
        }
    }

    public static void Close(Graphics g, Color c, float cx, float cy, float s)
    {
        using (Pen p = new Pen(c, 2f * s))
        {
            p.StartCap = LineCap.Round; p.EndCap = LineCap.Round;
            g.DrawLine(p, cx - 5 * s, cy - 5 * s, cx + 5 * s, cy + 5 * s);
            g.DrawLine(p, cx + 5 * s, cy - 5 * s, cx - 5 * s, cy + 5 * s);
        }
    }

    public static void Plus(Graphics g, Color c, float cx, float cy, float s, float w)
    {
        using (Pen p = new Pen(c, w))
        {
            p.StartCap = LineCap.Round; p.EndCap = LineCap.Round;
            g.DrawLine(p, cx - s, cy, cx + s, cy);
            g.DrawLine(p, cx, cy - s, cx, cy + s);
        }
    }

    public static void Search(Graphics g, Color c, float cx, float cy, float s)
    {
        using (Pen p = new Pen(c, 1.9f * s))
        {
            p.StartCap = LineCap.Round; p.EndCap = LineCap.Round;
            g.DrawEllipse(p, cx - 7 * s, cy - 7 * s, 10 * s, 10 * s);
            g.DrawLine(p, cx + 1.8f * s, cy + 1.8f * s, cx + 6.5f * s, cy + 6.5f * s);
        }
    }

    public static void Chart(Graphics g, Color c, float cx, float cy, float s)
    {
        using (Pen p = new Pen(c, 2f * s))
        {
            p.StartCap = LineCap.Round; p.EndCap = LineCap.Round;
            g.DrawLine(p, cx - 7 * s, cy + 6 * s, cx - 7 * s, cy - 1 * s);
            g.DrawLine(p, cx - 2.3f * s, cy + 6 * s, cx - 2.3f * s, cy - 7 * s);
            g.DrawLine(p, cx + 2.4f * s, cy + 6 * s, cx + 2.4f * s, cy - 3 * s);
            g.DrawLine(p, cx - 9 * s, cy + 7.5f * s, cx + 9 * s, cy + 7.5f * s);
        }
    }

    public static void Calendar(Graphics g, Color c, float cx, float cy, float s)
    {
        using (Pen p = new Pen(c, 1.8f * s))
        {
            p.LineJoin = LineJoin.Round; p.StartCap = LineCap.Round; p.EndCap = LineCap.Round;
            using (GraphicsPath rp = Ui.RoundRect(new RectangleF(cx - 8 * s, cy - 6 * s, 16 * s, 14 * s), 3.5f * s)) g.DrawPath(p, rp);
            g.DrawLine(p, cx - 8 * s, cy - 2 * s, cx + 8 * s, cy - 2 * s);
            g.DrawLine(p, cx - 4 * s, cy - 9 * s, cx - 4 * s, cy - 5 * s);
            g.DrawLine(p, cx + 4 * s, cy - 9 * s, cx + 4 * s, cy - 5 * s);
        }
    }

    public static void Trash(Graphics g, Color c, float cx, float cy, float s)
    {
        using (Pen p = new Pen(c, 1.8f * s))
        {
            p.LineJoin = LineJoin.Round; p.StartCap = LineCap.Round; p.EndCap = LineCap.Round;
            g.DrawLine(p, cx - 7 * s, cy - 3.5f * s, cx + 7 * s, cy - 3.5f * s);
            g.DrawLine(p, cx - 3 * s, cy - 3.5f * s, cx - 3 * s, cy - 6 * s);
            g.DrawLine(p, cx - 3 * s, cy - 6 * s, cx + 3 * s, cy - 6 * s);
            g.DrawLine(p, cx + 3 * s, cy - 6 * s, cx + 3 * s, cy - 3.5f * s);
            g.DrawLines(p, new PointF[] { new PointF(cx - 5.2f * s, cy - 3.5f * s), new PointF(cx - 4.4f * s, cy + 7 * s), new PointF(cx + 4.4f * s, cy + 7 * s), new PointF(cx + 5.2f * s, cy - 3.5f * s) });
        }
    }

    /// <summary>栏目图标：0=今日完成(绿圆勾) 1=遇到的问题(琥珀三角) 2=明天计划(蓝靶心)</summary>
    public static void Field(Graphics g, int kind, float cx, float cy, float s)
    {
        if (kind == 0)
        {
            Ui.Circle(g, Ui.OkGreen, cx, cy, 7.2f * s);
            using (Pen p = new Pen(Color.White, 1.8f * s))
            {
                p.StartCap = LineCap.Round; p.EndCap = LineCap.Round; p.LineJoin = LineJoin.Round;
                g.DrawLines(p, new PointF[] { new PointF(cx - 3.2f * s, cy + 0.2f * s), new PointF(cx - 0.8f * s, cy + 2.8f * s), new PointF(cx + 3.6f * s, cy - 2.6f * s) });
            }
        }
        else if (kind == 1)
        {
            PointF[] tri = { new PointF(cx, cy - 7f * s), new PointF(cx + 7.6f * s, cy + 6.2f * s), new PointF(cx - 7.6f * s, cy + 6.2f * s) };
            using (SolidBrush b = new SolidBrush(Color.FromArgb(232, 164, 60)))
            using (Pen p = new Pen(Color.FromArgb(232, 164, 60), 1.2f * s) { LineJoin = LineJoin.Round })
            {
                g.FillPolygon(b, tri);
                g.DrawPolygon(p, tri);
            }
            using (Pen p = new Pen(Color.White, 1.7f * s) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                g.DrawLine(p, cx, cy - 2.6f * s, cx, cy + 1.8f * s);
                g.DrawLine(p, cx, cy + 3.9f * s, cx, cy + 4.1f * s);
            }
        }
        else
        {
            Ui.Ring(g, Color.FromArgb(59, 108, 246), cx, cy, 6.6f * s, 1.9f * s);
            Ui.Circle(g, Color.FromArgb(59, 108, 246), cx, cy, 2.5f * s);
        }
    }

    public static void Sparkle(Graphics g, Color c, float cx, float cy, float s)
    {
        using (SolidBrush b = new SolidBrush(c))
        {
            PointF[] pts = {
                new PointF(cx, cy - 7 * s), new PointF(cx + 1.8f * s, cy - 1.8f * s), new PointF(cx + 7 * s, cy),
                new PointF(cx + 1.8f * s, cy + 1.8f * s), new PointF(cx, cy + 7 * s), new PointF(cx - 1.8f * s, cy + 1.8f * s),
                new PointF(cx - 7 * s, cy), new PointF(cx - 1.8f * s, cy - 1.8f * s)
            };
            g.FillPolygon(b, pts);
        }
    }

    public static void Flame(Graphics g, Color c, float cx, float cy, float s)
    {
        using (GraphicsPath p = new GraphicsPath())
        using (SolidBrush b = new SolidBrush(c))
        {
            p.AddBezier(cx, cy - 7.5f * s, cx + 1.5f * s, cy - 3.5f * s, cx + 5.5f * s, cy - 2f * s, cx + 5f * s, cy + 2.5f * s);
            p.AddBezier(cx + 5f * s, cy + 2.5f * s, cx + 4.6f * s, cy + 6f * s, cx + 2f * s, cy + 7.5f * s, cx, cy + 7.5f * s);
            p.AddBezier(cx, cy + 7.5f * s, cx - 2f * s, cy + 7.5f * s, cx - 4.6f * s, cy + 6f * s, cx - 5f * s, cy + 2.5f * s);
            p.AddBezier(cx - 5f * s, cy + 2.5f * s, cx - 5.2f * s, cy - 0.5f * s, cx - 2.5f * s, cy - 2f * s, cx - 1f * s, cy - 4.5f * s);
            p.AddBezier(cx - 1f * s, cy - 4.5f * s, cx - 0.5f * s, cy - 3f * s, cx + 0.5f * s, cy - 3f * s, cx, cy - 7.5f * s);
            p.CloseFigure();
            g.FillPath(b, p);
        }
    }

    public static void Clock(Graphics g, Color c, float cx, float cy, float s)
    {
        using (Pen p = new Pen(c, 1.6f * s) { StartCap = LineCap.Round, EndCap = LineCap.Round })
        {
            g.DrawEllipse(p, cx - 6.5f * s, cy - 6.5f * s, 13 * s, 13 * s);
            g.DrawLine(p, cx, cy - 3.4f * s, cx, cy);
            g.DrawLine(p, cx, cy, cx + 2.6f * s, cy + 1.6f * s);
        }
    }

    public static void Pin(Graphics g, Color c, float cx, float cy, float s)
    {
        using (SolidBrush b = new SolidBrush(c))
        {
            g.FillEllipse(b, cx - 5f * s, cy - 8f * s, 10 * s, 10 * s);
            PointF[] pts = { new PointF(cx - 2.6f * s, cy + 1f * s), new PointF(cx + 2.6f * s, cy + 1f * s), new PointF(cx, cy + 8f * s) };
            g.FillPolygon(b, pts);
        }
    }
}
