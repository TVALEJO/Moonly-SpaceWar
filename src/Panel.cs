// Panel de control del bot de Space Shooter (WinForms, dibujado a mano con estilo oscuro).
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

static class Theme {
  public static float K = 1f;   // escala por DPI
  public static int S(double v) { return (int)Math.Round(v * K); }
  public static Color Bg = Color.FromArgb(7, 7, 9), Content = Color.FromArgb(14, 13, 16), Card = Color.FromArgb(22, 21, 25),
    Card2 = Color.FromArgb(32, 30, 35), Border = Color.FromArgb(52, 47, 55), Text = Color.FromArgb(246, 243, 248),
    Sub = Color.FromArgb(160, 152, 166), Accent = Color.FromArgb(240, 80, 150), Purple = Color.FromArgb(150, 110, 255),
    Green = Color.FromArgb(70, 222, 92), Red = Color.FromArgb(242, 86, 86), Yellow = Color.FromArgb(245, 196, 66);

  // ---------- "Liquid glass": fondo negro con luces de color difuminadas detras del cristal ----------
  public static Form Root; static Bitmap scene;
  public static Image Logo;   // logo de la app (logo.png junto al exe o recurso incrustado)
  public static void BuildScene(int w, int h) {
    if (w < 2 || h < 2) return;
    var bmp = new Bitmap(w, h);
    using (var g = Graphics.FromImage(bmp)) {
      Hq(g);
      using (var b = new LinearGradientBrush(new Rectangle(0, 0, w, h), Color.FromArgb(10, 8, 12), Color.FromArgb(4, 4, 6), 90f)) g.FillRectangle(b, 0, 0, w, h);
      Blob(g, -0.10f * w, -0.25f * h, 0.55f * w, 0.95f * h, Color.FromArgb(150, 225, 40, 130));   // rosa (detras del menu)
      Blob(g, 0.55f * w, -0.35f * h, 0.60f * w, 0.80f * h, Color.FromArgb(95, 120, 70, 255));    // morado
      Blob(g, 0.62f * w, 0.55f * h, 0.55f * w, 0.75f * h, Color.FromArgb(70, 30, 110, 255));     // azul
      Blob(g, 0.05f * w, 0.70f * h, 0.45f * w, 0.55f * h, Color.FromArgb(80, 170, 30, 110));     // rosa oscuro
      Blob(g, 0.30f * w, 0.20f * h, 0.45f * w, 0.60f * h, Color.FromArgb(35, 255, 120, 200));    // brillo central suave
    }
    if (scene != null) scene.Dispose();
    scene = bmp;
  }
  static void Blob(Graphics g, float x, float y, float w, float h, Color c) {
    using (var p = new GraphicsPath()) {
      p.AddEllipse(x, y, w, h);
      using (var b = new PathGradientBrush(p)) {
        b.CenterColor = c; b.SurroundColors = new[] { Color.FromArgb(0, c) };
        var cb = new ColorBlend(3); cb.Colors = new[] { Color.FromArgb(0, c), Color.FromArgb(c.A / 3, c), c };
        cb.Positions = new[] { 0f, 0.55f, 1f }; b.InterpolationColors = cb;
        g.FillPath(b, p);
      }
    }
  }
  // Pinta, en el control c, el trozo del fondo que hay detras de el (para que el cristal "deje ver" las luces)
  public static void PaintScene(Graphics g, Control c) {
    if (scene == null || Root == null || !c.IsHandleCreated || !Root.IsHandleCreated) { using (var b = new SolidBrush(Bg)) g.FillRectangle(b, c.ClientRectangle); return; }
    Point p = Root.PointToClient(c.PointToScreen(Point.Empty));
    var oldI = g.InterpolationMode; g.InterpolationMode = InterpolationMode.NearestNeighbor;
    g.DrawImage(scene, new Rectangle(0, 0, c.Width, c.Height), new Rectangle(p.X, p.Y, c.Width, c.Height), GraphicsUnit.Pixel);
    g.InterpolationMode = oldI;
  }
  // Panel de cristal: relleno translucido, reflejo arriba y borde de luz (mas brillante arriba)
  public static void Glass(Graphics g, RectangleF r, float rad, Color tint, int alpha) {
    using (var p = RR(r, rad)) {
      using (var b = new SolidBrush(Color.FromArgb(alpha, tint))) g.FillPath(b, p);
      var top = new RectangleF(r.X, r.Y, r.Width, Math.Max(2, Math.Min(r.Height, S(90))));
      using (var b = new LinearGradientBrush(new RectangleF(top.X, top.Y - 1, top.Width, top.Height + 2), Color.FromArgb(26, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90f)) {
        var old = g.Clip; g.SetClip(p, CombineMode.Intersect); g.FillRectangle(b, top); g.Clip = old;
      }
      using (var b = new LinearGradientBrush(new RectangleF(r.X, r.Y - 1, r.Width, r.Height + 2), Color.FromArgb(110, 255, 255, 255), Color.FromArgb(16, 255, 255, 255), 90f))
      using (var pen = new Pen(b, 1f)) g.DrawPath(pen, p);
    }
  }
  public static GraphicsPath RR(RectangleF r, float rad) {
    var p = new GraphicsPath(); float d = rad * 2;
    if (d > r.Height) d = r.Height; if (d > r.Width) d = r.Width;
    if (d < 1) { p.AddRectangle(r); return p; }
    p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
    p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
    p.CloseFigure(); return p;
  }
  public static Font F(float pt, bool bold) { return new Font("Segoe UI", pt, bold ? FontStyle.Bold : FontStyle.Regular); }
  static string iconFont;
  public static Font Icon(float pt) {
    if (iconFont == null) {
      iconFont = "Segoe MDL2 Assets";
      foreach (var ff in FontFamily.Families) if (ff.Name == "Segoe Fluent Icons") iconFont = ff.Name;
    }
    return new Font(iconFont, pt);
  }
  public static void Hq(Graphics g) {
    g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
    g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
  }
  public static void Text_(Graphics g, string s, Font f, Color c, float x, float y) {
    using (var b = new SolidBrush(c)) g.DrawString(s, f, b, x, y);
  }
}

// ---------- Controles dibujados a mano ----------
class Base : Control {
  protected bool hover;
  public Base() {
    SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint |
             ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
    BackColor = Color.Transparent; ForeColor = Theme.Text;
  }
  protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
  protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
}

class Card : Panel {
  public Color Fill = Theme.Card, Line = Theme.Border; public int Radius = 16; public bool Outline = true;
  public Card() {
    SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
  }
  public int Alpha = 14;              // opacidad del cristal (0-255) sobre el fondo
  public Color Tint = Color.White;    // color del cristal
  protected override void OnPaintBackground(PaintEventArgs e) {
    var g = e.Graphics; Theme.Hq(g);
    Theme.PaintScene(g, this);
    // tarjeta dentro de otra tarjeta: repetir el cristal del padre para que se vea igual de "empañado"
    for (Control p = Parent; p != null; p = p.Parent) {
      var pc = p as Card; if (pc == null) continue;
      using (var b = new SolidBrush(Color.FromArgb(pc.Alpha, pc.Tint))) g.FillRectangle(b, ClientRectangle);
    }
    var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
    Theme.Glass(g, r, Theme.S(Radius), Tint, Alpha);
  }
  public override Color BackColor { get { return Fill; } set { } }
}

class Lbl : Base {
  public Font Fnt; public Color Col = Theme.Text; public bool Wrap;
  public Lbl(string t, float pt, bool bold, Color c) { Text = t; Fnt = Theme.F(pt, bold); Col = c; }
  protected override void OnPaint(PaintEventArgs e) {
    var g = e.Graphics; Theme.Hq(g);
    using (var b = new SolidBrush(Col)) {
      if (Wrap) g.DrawString(Text, Fnt, b, new RectangleF(0, 0, Width, Height));
      else g.DrawString(Text, Fnt, b, 0, 0);
    }
  }
  protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }
}

class Toggle : Base {
  public bool On; public event EventHandler Changed; bool big;
  public Toggle(bool big) { this.big = big; Cursor = Cursors.Hand; Size = big ? new Size(Theme.S(64), Theme.S(36)) : new Size(Theme.S(50), Theme.S(28)); }
  public void Set(bool v) { if (On != v) { On = v; Invalidate(); } }
  protected override void OnClick(EventArgs e) { On = !On; Invalidate(); if (Changed != null) Changed(this, e); base.OnClick(e); }
  protected override void OnPaint(PaintEventArgs e) {
    var g = e.Graphics; Theme.Hq(g);
    var r = new RectangleF(1, 1, Width - 3, Height - 3);
    using (var p = Theme.RR(r, r.Height / 2)) {
      Color fill = On ? Color.FromArgb(245, 243, 246) : (hover ? Color.FromArgb(70, 64, 74) : Color.FromArgb(56, 51, 59));
      using (var b = new SolidBrush(fill)) g.FillPath(b, p);
    }
    float pad = Theme.S(4), d = r.Height - pad * 2;
    float x = On ? r.Right - pad - d : r.X + pad;
    using (var b = new SolidBrush(On ? Color.FromArgb(18, 16, 19) : Color.FromArgb(200, 194, 203))) g.FillEllipse(b, x, r.Y + pad, d, d);
  }
}

class Seg : Base {
  public string[] Opts; public Color[] Dots; public int Index; public event EventHandler Changed;
  public Seg(string[] o, Color[] d) { Opts = o; Dots = d; Cursor = Cursors.Hand; }
  public void Set(int i) { Index = i; Invalidate(); }
  protected override void OnMouseClick(MouseEventArgs e) {
    int i = e.X < Width / 2 ? 0 : 1;
    if (i != Index) { Index = i; Invalidate(); if (Changed != null) Changed(this, e); }
    base.OnMouseClick(e);
  }
  protected override void OnPaint(PaintEventArgs e) {
    var g = e.Graphics; Theme.Hq(g);
    var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
    using (var p = Theme.RR(r, Theme.S(14))) {
      using (var b = new SolidBrush(Color.FromArgb(60, 0, 0, 0))) g.FillPath(b, p);
      using (var pen = new Pen(Color.FromArgb(70, 255, 255, 255))) g.DrawPath(pen, p);
    }
    float w = (Width - Theme.S(12)) / 2f;
    for (int i = 0; i < 2; i++) {
      var cell = new RectangleF(Theme.S(6) + i * w, Theme.S(6), w, Height - Theme.S(12));
      if (i == Index) using (var p = Theme.RR(cell, Theme.S(11))) {
        using (var b = new LinearGradientBrush(cell, Color.FromArgb(170, 235, 75, 150), Color.FromArgb(120, 150, 40, 110), 90f)) g.FillPath(b, p);
        Theme.Glass(g, cell, Theme.S(11), Color.White, 8);
      }
      using (var f = Theme.F(10.5f, i == Index)) {
        var sz = g.MeasureString(Opts[i], f);
        float dot = Theme.S(9), total = dot + Theme.S(8) + sz.Width;
        float x = cell.X + (cell.Width - total) / 2, cy = cell.Y + cell.Height / 2;
        using (var b = new SolidBrush(Dots[i])) g.FillEllipse(b, x, cy - dot / 2, dot, dot);
        Theme.Text_(g, Opts[i], f, i == Index ? Theme.Text : Color.FromArgb(200, 190, 200), x + dot + Theme.S(8), cy - sz.Height / 2);
      }
    }
  }
}

class NavItem : Base {
  public string Glyph, Badge = ""; public bool Selected;
  public NavItem(string text, string glyph) { Text = text; Glyph = glyph; Cursor = Cursors.Hand; }
  protected override void OnPaint(PaintEventArgs e) {
    var g = e.Graphics; Theme.Hq(g);
    var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
    if (Selected || hover) using (var p = Theme.RR(r, Theme.S(14))) {
      if (Selected) {
        using (var b = new LinearGradientBrush(r, Color.FromArgb(150, 235, 70, 150), Color.FromArgb(90, 150, 40, 110), 0f)) g.FillPath(b, p);
        Theme.Glass(g, r, Theme.S(14), Color.White, 10);
      } else using (var b = new SolidBrush(Color.FromArgb(22, 255, 255, 255))) g.FillPath(b, p);
    }
    Color c = Selected ? Theme.Text : Color.FromArgb(205, 192, 205);
    float cy = Height / 2f;
    using (var fi = Theme.Icon(13)) { var s = g.MeasureString(Glyph, fi); Theme.Text_(g, Glyph, fi, c, Theme.S(18), cy - s.Height / 2 + 1); }
    using (var f = Theme.F(11.5f, false)) { var s = g.MeasureString(Text, f); Theme.Text_(g, Text, f, c, Theme.S(54), cy - s.Height / 2); }
    if (Badge.Length > 0) using (var f = Theme.F(10.5f, false)) {
      var s = g.MeasureString(Badge, f); Theme.Text_(g, Badge, f, Selected ? Theme.Text : Theme.Sub, Width - Theme.S(18) - s.Width, cy - s.Height / 2);
    }
  }
}

class Pill : Base {
  public string Glyph; public bool Primary;
  public Pill(string text, string glyph, bool primary) { Text = text; Glyph = glyph; Primary = primary; Cursor = Cursors.Hand; }
  protected override void OnPaint(PaintEventArgs e) {
    var g = e.Graphics; Theme.Hq(g);
    var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
    if (Primary) using (var p = Theme.RR(r, r.Height / 2)) {
      Color fill = hover ? Color.White : Color.FromArgb(240, 236, 241);
      using (var b = new SolidBrush(fill)) g.FillPath(b, p);
    } else Theme.Glass(g, r, r.Height / 2, Color.White, hover ? 34 : 18);   // boton de cristal
    Color c = Primary ? Color.FromArgb(20, 18, 21) : Theme.Text;
    using (var f = Theme.F(10.5f, true)) using (var fi = Theme.Icon(11)) {
      var st = g.MeasureString(Text, f); var si = Glyph != null ? g.MeasureString(Glyph, fi) : SizeF.Empty;
      float gap = Glyph != null ? Theme.S(8) : 0, total = si.Width + gap + st.Width, x = (Width - total) / 2, cy = Height / 2f;
      if (Glyph != null) Theme.Text_(g, Glyph, fi, c, x, cy - si.Height / 2 + 1);
      Theme.Text_(g, Text, f, c, x + si.Width + gap, cy - st.Height / 2);
    }
  }
}

class IconBtn : Base {
  public string Glyph, Tip;
  public IconBtn(string glyph, string tip) { Glyph = glyph; Tip = tip; Cursor = Cursors.Hand; }
  protected override void OnPaint(PaintEventArgs e) {
    var g = e.Graphics; Theme.Hq(g);
    if (hover) using (var p = Theme.RR(new RectangleF(0, 0, Width - 1, Height - 1), Theme.S(10)))
      using (var b = new SolidBrush(Color.FromArgb(30, 255, 255, 255))) g.FillPath(b, p);
    using (var fi = Theme.Icon(14)) { var s = g.MeasureString(Glyph, fi); Theme.Text_(g, Glyph, fi, Color.FromArgb(215, 205, 215), (Width - s.Width) / 2, (Height - s.Height) / 2 + 1); }
  }
}

class Bar : Base {
  public double Value; public bool Ticks;
  protected override void OnPaint(PaintEventArgs e) {
    var g = e.Graphics; Theme.Hq(g);
    float h = Theme.S(5), y = (Height - h) / 2;
    using (var p = Theme.RR(new RectangleF(0, y, Width - 1, h), h / 2)) using (var b = new SolidBrush(Color.FromArgb(45, 255, 255, 255))) g.FillPath(b, p);
    float w = (float)(Math.Max(0, Math.Min(1, Value)) * (Width - 1));
    if (w > 1) using (var p = Theme.RR(new RectangleF(0, y, w, h), h / 2)) using (var b = new SolidBrush(Color.FromArgb(245, 243, 246))) g.FillPath(b, p);
  }
}

class Slider : Base {
  public double Min, Max, Value, Step; public event EventHandler Changed; bool drag;
  public Slider(double min, double max, double step) { Min = min; Max = max; Step = step; Cursor = Cursors.Hand; }
  void SetFromX(int x) {
    float pad = Theme.S(10);
    double t = Math.Max(0, Math.Min(1, (x - pad) / (Width - pad * 2)));
    double v = Math.Round((Min + t * (Max - Min)) / Step) * Step;
    if (v != Value) { Value = v; Invalidate(); if (Changed != null) Changed(this, EventArgs.Empty); }
  }
  protected override void OnMouseDown(MouseEventArgs e) { drag = true; SetFromX(e.X); base.OnMouseDown(e); }
  protected override void OnMouseMove(MouseEventArgs e) { if (drag) SetFromX(e.X); base.OnMouseMove(e); }
  protected override void OnMouseUp(MouseEventArgs e) { drag = false; base.OnMouseUp(e); }
  protected override void OnPaint(PaintEventArgs e) {
    var g = e.Graphics; Theme.Hq(g);
    float pad = Theme.S(10), h = Theme.S(5), y = (Height - h) / 2, w = Width - pad * 2;
    using (var p = Theme.RR(new RectangleF(pad, y, w, h), h / 2)) using (var b = new SolidBrush(Color.FromArgb(45, 255, 255, 255))) g.FillPath(b, p);
    float t = (float)((Value - Min) / (Max - Min)), fx = pad + t * w;
    using (var p = Theme.RR(new RectangleF(pad, y, Math.Max(h, fx - pad), h), h / 2)) using (var b = new SolidBrush(Color.FromArgb(245, 243, 246))) g.FillPath(b, p);
    for (int i = 1; i < 4; i++) using (var pen = new Pen(Color.FromArgb(70, 255, 255, 255), Theme.S(2))) { float tx = pad + w * i / 4f; g.DrawLine(pen, tx, y - Theme.S(4), tx, y + h + Theme.S(4)); }
    float kd = Theme.S(18);
    using (var b = new SolidBrush(Color.White)) g.FillEllipse(b, fx - kd / 2, Height / 2f - kd / 2, kd, kd);
    using (var pen = new Pen(Color.FromArgb(18, 16, 19), Theme.S(2))) g.DrawLine(pen, fx, Height / 2f - kd / 4, fx, Height / 2f + kd / 4);
  }
}

class StatCard : Card {
  public string Caption, Value, Sub = ""; public Color ValueCol = Theme.Text;
  public StatCard(string cap) { Caption = cap; Value = "-"; Radius = 16; }
  protected override void OnPaint(PaintEventArgs e) {
    var g = e.Graphics; Theme.Hq(g);
    using (var f = Theme.F(10.5f, false)) Theme.Text_(g, Caption, f, Theme.Sub, Theme.S(18), Theme.S(14));
    using (var f = Theme.F(16f, true)) Theme.Text_(g, Value, f, ValueCol, Theme.S(16), Theme.S(36));
    using (var f = Theme.F(9.5f, false)) Theme.Text_(g, Sub, f, Theme.Sub, Theme.S(18), Theme.S(70));
  }
}

class PreviewBox : Card {
  public Image Img;
  public PreviewBox() { Fill = Color.FromArgb(10, 9, 11); Tint = Color.Black; Alpha = 150; }
  protected override void OnPaint(PaintEventArgs e) {
    var g = e.Graphics; Theme.Hq(g);
    var inner = new RectangleF(Theme.S(8), Theme.S(8), Width - Theme.S(16), Height - Theme.S(16));
    if (Img == null) {
      using (var fi = Theme.Icon(26)) { var s = g.MeasureString("", fi); Theme.Text_(g, "", fi, Theme.Sub, (Width - s.Width) / 2, Height / 2f - s.Height); }
      using (var f = Theme.F(10.5f, false)) {
        string t = "La vista en vivo aparece\ncuando el bot está en marcha";
        var s = g.MeasureString(t, f); var sf = new StringFormat(); sf.Alignment = StringAlignment.Center;
        using (var b = new SolidBrush(Theme.Sub)) g.DrawString(t, f, b, new RectangleF(0, Height / 2f + Theme.S(6), Width, s.Height + 4), sf);
      }
      return;
    }
    float sc = Math.Min(inner.Width / Img.Width, inner.Height / Img.Height);
    float w = Img.Width * sc, h = Img.Height * sc;
    var dst = new RectangleF(inner.X + (inner.Width - w) / 2, inner.Y + (inner.Height - h) / 2, w, h);
    using (var p = Theme.RR(dst, Theme.S(10))) { g.SetClip(p); g.DrawImage(Img, dst); g.ResetClip(); }
  }
}

class Sidebar : Panel {
  public Sidebar() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true); }
  public override Color BackColor { get { return Color.FromArgb(60, 16, 40); } set { } }
  protected override void OnPaintBackground(PaintEventArgs e) {
    var g = e.Graphics; Theme.Hq(g);
    Theme.PaintScene(g, this);
    var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
    // cristal tintado de rosa, mas intenso arriba
    using (var p = Theme.RR(r, Theme.S(24)))
    using (var b = new LinearGradientBrush(r, Color.FromArgb(70, 200, 40, 120), Color.FromArgb(28, 60, 10, 40), 75f)) g.FillPath(b, p);
    Theme.Glass(g, r, Theme.S(24), Color.White, 6);
    // logo
    float d = Theme.S(40), lx = Theme.S(22), ly = Theme.S(24);
    if (Theme.Logo != null) {
      using (var p = new GraphicsPath()) { p.AddEllipse(lx, ly, d, d); var old = g.Clip; g.SetClip(p, CombineMode.Intersect); g.DrawImage(Theme.Logo, lx, ly, d, d); g.Clip = old; }
    } else {
      using (var b = new SolidBrush(Color.FromArgb(20, 8, 14))) g.FillEllipse(b, lx - 2, ly - 2, d + 4, d + 4);
      using (var b = new LinearGradientBrush(new RectangleF(lx, ly, d, d), Color.FromArgb(255, 90, 160), Color.FromArgb(200, 20, 80), 45f)) g.FillEllipse(b, lx, ly, d, d);
      using (var fi = Theme.Icon(15)) { string gl = ""; var s = g.MeasureString(gl, fi); Theme.Text_(g, gl, fi, Color.White, lx + (d - s.Width) / 2, ly + (d - s.Height) / 2 + 1); }
    }
    using (var pen = new Pen(Color.FromArgb(120, 255, 255, 255), 1.2f)) g.DrawEllipse(pen, lx - 1, ly - 1, d + 2, d + 2);
    using (var f = Theme.F(16f, true)) Theme.Text_(g, "Moonly", f, Theme.Text, lx + d + Theme.S(12), ly + Theme.S(2));
    using (var f = Theme.F(9.5f, true)) {
      Theme.Text_(g, "B O T", f, Color.FromArgb(180, 160, 175), Theme.S(28), Theme.S(156));
      Theme.Text_(g, "A Y U D A", f, Color.FromArgb(180, 160, 175), Theme.S(28), Theme.S(410));
    }
    using (var pen = new Pen(Color.FromArgb(50, 255, 255, 255))) g.DrawLine(pen, Theme.S(28), Theme.S(392), Width - Theme.S(28), Theme.S(392));
    // caja inferior
    var box = new RectangleF(Theme.S(16), Height - Theme.S(112), Width - Theme.S(32), Theme.S(60));
    using (var p = Theme.RR(box, Theme.S(18))) using (var b = new SolidBrush(Color.FromArgb(70, 0, 0, 0))) g.FillPath(b, p);
    Theme.Glass(g, box, Theme.S(18), Color.White, 6);
    using (var f = new Font("Consolas", 9.5f)) Theme.Text_(g, "v2.0.0", f, Color.FromArgb(150, 135, 148), Theme.S(28), Height - Theme.S(38));
  }
}

// ---------- Ventana principal ----------
class MainForm : Form {
  [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int v, int size);

  Sidebar side; Card content; Seg mode; NavItem navPanel, navLog, navSet, navHelp; List<NavItem> navs = new List<NavItem>();
  Panel pgPanel, pgLog, pgSet, pgHelp; Lbl hTitle, hSub; Bar hBar; Toggle power;
  StatCard stState, stFps, stGames, stTime; PreviewBox preview; Pill pause; TextBox log;
  Toggle tOne, tShots, tPrev, tTop; Slider sAggr, sMargin, sLimit; Lbl vAggr, vMargin, vLimit;
  System.Windows.Forms.Timer ui; ConcurrentQueue<string> logQ = new ConcurrentQueue<string>(); int logLines;
  Thread botThread; DateTime botStart; string shotsDir = ""; bool gameFound; DateTime lastGameCheck = DateTime.MinValue;
  string baseDir = AppDomain.CurrentDomain.BaseDirectory;
  string iniPath;

  [DllImport("user32.dll")] static extern bool ReleaseCapture();
  [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
  [StructLayout(LayoutKind.Sequential)] struct MARGINS { public int L, R, T, B; }
  [DllImport("dwmapi.dll")] static extern int DwmExtendFrameIntoClientArea(IntPtr h, ref MARGINS m);
  const int TitleH = 40;   // franja superior integrada (arrastrar + botones de ventana)
  WinBtn bMin, bMax, bClose;

  public MainForm() {
    using (var g = CreateGraphics()) Theme.K = g.DpiX / 96f;
    Theme.Root = this;
    iniPath = Path.Combine(baseDir, "ajustes.ini");
    Text = "Moonly SpaceWar"; BackColor = Theme.Bg; ForeColor = Theme.Text;
    FormBorderStyle = FormBorderStyle.None;   // sin barra de Windows: la barra va integrada en el diseño
    StartPosition = FormStartPosition.CenterScreen; Font = Theme.F(10f, false);
    ClientSize = new Size(Theme.S(1180), Theme.S(770) + Theme.S(TitleH)); MinimumSize = new Size(Theme.S(1000), Theme.S(740));
    DoubleBuffered = true;
    SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    try { Icon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
    LoadLogo();
    Theme.BuildScene(ClientSize.Width, ClientSize.Height);
    Build();
    BuildTitleBar();
    LoadSettings();
    SpaceBot.Logger = s => logQ.Enqueue(s);
    ui = new System.Windows.Forms.Timer(); ui.Interval = 150; ui.Tick += (o, e) => Tick(); ui.Start();
    AddLog("Panel listo. Abre el juego y pulsa el interruptor de arriba a la derecha para empezar.");
  }

  protected override void OnHandleCreated(EventArgs e) {
    base.OnHandleCreated(e);
    try {
      int on = 1; DwmSetWindowAttribute(Handle, 20, ref on, 4);          // modo oscuro
      int round = 2; DwmSetWindowAttribute(Handle, 33, ref round, 4);    // esquinas redondeadas (Windows 11)
      var m = new MARGINS { L = 0, R = 0, T = 1, B = 0 }; DwmExtendFrameIntoClientArea(Handle, ref m);   // sombra
    } catch { }
  }
  protected override CreateParams CreateParams {
    get { var cp = base.CreateParams; cp.Style |= 0x00020000 | 0x00080000; return cp; }   // WS_MINIMIZEBOX | WS_SYSMENU (minimizar desde la barra de tareas)
  }

  // Logo: logo.png junto al exe (o incrustado en el exe como recurso "logo.png")
  void LoadLogo() {
    try {
      string f = Path.Combine(baseDir, "logo.png");
      if (File.Exists(f)) { using (var tmp = Image.FromFile(f)) Theme.Logo = new Bitmap(tmp); return; }
      f = Path.Combine(baseDir, "assets", "logo.png");
      if (File.Exists(f)) { using (var tmp = Image.FromFile(f)) Theme.Logo = new Bitmap(tmp); return; }
      var s = typeof(MainForm).Assembly.GetManifestResourceStream("logo.png");
      if (s != null) Theme.Logo = Image.FromStream(s);
    } catch { }
  }

  // Fondo de la ventana: el "escenario" con las luces; todo el cristal se pinta encima
  protected override void OnPaintBackground(PaintEventArgs e) { Theme.PaintScene(e.Graphics, this); }
  protected override void OnResize(EventArgs e) {
    Theme.BuildScene(ClientSize.Width, ClientSize.Height);
    base.OnResize(e);
    if (bMax != null) { bMax.Glyph = WindowState == FormWindowState.Maximized ? "" : ""; bMax.Invalidate(); }
    Invalidate(true);
  }

  // Barra superior integrada: se arrastra desde cualquier parte libre y tiene sus propios botones
  void BuildTitleBar() {
    int bw = 46, bh = 32, y = 6;
    bClose = new WinBtn("", true); bMax = new WinBtn("", false); bMin = new WinBtn("", false);
    int x = ClientSize.Width - Theme.S(12) - Theme.S(bw);
    foreach (var b in new[] { bClose, bMax, bMin }) {
      b.Bounds = new Rectangle(x, Theme.S(y), Theme.S(bw), Theme.S(bh)); b.Anchor = AnchorStyles.Top | AnchorStyles.Right;
      Controls.Add(b); b.BringToFront(); x -= Theme.S(bw) + Theme.S(4);
    }
    bClose.Click += (o, e) => Close();
    bMin.Click += (o, e) => WindowState = FormWindowState.Minimized;
    bMax.Click += (o, e) => ToggleMax();
    var tips = new ToolTip(); tips.SetToolTip(bClose, "Cerrar"); tips.SetToolTip(bMax, "Maximizar"); tips.SetToolTip(bMin, "Minimizar");
  }
  void ToggleMax() {
    if (WindowState == FormWindowState.Maximized) WindowState = FormWindowState.Normal;
    else { MaximizedBounds = Screen.FromHandle(Handle).WorkingArea; WindowState = FormWindowState.Maximized; }
  }
  protected override void OnMouseDown(MouseEventArgs e) {
    base.OnMouseDown(e);
    if (e.Button == MouseButtons.Left && e.Y < Theme.S(TitleH)) {
      if (e.Clicks == 2) { ToggleMax(); return; }
      ReleaseCapture(); SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero);   // arrastrar la ventana
    }
  }
  protected override void OnPaint(PaintEventArgs e) {
    base.OnPaint(e);
    var g = e.Graphics; Theme.Hq(g);
    using (var f = Theme.F(9.5f, true)) Theme.Text_(g, "MOONLY SPACEWAR", f, Color.FromArgb(150, 255, 255, 255), Theme.S(26), Theme.S(13));
  }
  // Redimensionar desde los bordes (la ventana no tiene marco de Windows)
  protected override void WndProc(ref Message m) {
    if (m.Msg == 0x84 && WindowState == FormWindowState.Normal) {   // WM_NCHITTEST
      base.WndProc(ref m);
      var p = PointToClient(new Point((short)(m.LParam.ToInt64() & 0xFFFF), (short)((m.LParam.ToInt64() >> 16) & 0xFFFF)));
      int bd = Theme.S(8); bool l = p.X < bd, r = p.X >= ClientSize.Width - bd, t = p.Y < bd, b = p.Y >= ClientSize.Height - bd;
      if (t && l) m.Result = (IntPtr)13; else if (t && r) m.Result = (IntPtr)14; else if (b && l) m.Result = (IntPtr)16; else if (b && r) m.Result = (IntPtr)17;
      else if (l) m.Result = (IntPtr)10; else if (r) m.Result = (IntPtr)11; else if (t) m.Result = (IntPtr)12; else if (b) m.Result = (IntPtr)15;
      return;
    }
    base.WndProc(ref m);
  }

  T Add<T>(Control parent, T c, int x, int y, int w, int h) where T : Control {
    c.Bounds = new Rectangle(Theme.S(x), Theme.S(y), Theme.S(w), Theme.S(h)); parent.Controls.Add(c); return c;
  }

  void Build() {
    SuspendLayout();
    int top = Theme.S(TitleH);
    side = new Sidebar(); side.Bounds = new Rectangle(Theme.S(12), top, Theme.S(270), ClientSize.Height - top - Theme.S(12));
    side.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Bottom; Controls.Add(side);
    mode = Add(side, new Seg(new[] { "Automático", "Solo jugar" }, new[] { Theme.Purple, Theme.Green }), 16, 84, 238, 52);
    mode.Changed += (o, e) => { SaveSettings(); AddLog(mode.Index == 0 ? "Modo automático: juega Ranked solo y cierra anuncios. Nunca pulsa ¡PLAY!." : "Modo solo jugar: el bot solo mueve la nave; los menús los manejas tú."); };
    navPanel = Nav("Panel", "", 176); navLog = Nav("Registro", "", 236); navSet = Nav("Ajustes del bot", "", 296);
    navHelp = Nav("Cómo usarlo", "", 432);
    var bOpen = Add(side, new IconBtn("", "Abrir carpeta de capturas"), 40, 0, 52, 44);
    var bReset = Add(side, new IconBtn("", "Reiniciar estadísticas"), 109, 0, 52, 44);
    var bSet = Add(side, new IconBtn("", "Ajustes"), 178, 0, 52, 44);
    foreach (var b in new Control[] { bOpen, bReset, bSet }) { b.Top = side.Height - Theme.S(104); b.Anchor = AnchorStyles.Left | AnchorStyles.Bottom; }
    var tips = new ToolTip(); tips.SetToolTip(bOpen, "Abrir carpeta de capturas"); tips.SetToolTip(bReset, "Reiniciar estadísticas"); tips.SetToolTip(bSet, "Ajustes del bot");
    bOpen.Click += (o, e) => OpenShots(); bReset.Click += (o, e) => { SpaceBot.Games = 0; AddLog("Estadísticas reiniciadas."); };
    bSet.Click += (o, e) => Show(pgSet, navSet);

    content = new Card(); content.Fill = Theme.Content; content.Radius = 24; content.Alpha = 8;
    content.Bounds = new Rectangle(Theme.S(294), top, ClientSize.Width - Theme.S(306), ClientSize.Height - top - Theme.S(12));
    content.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Bottom | AnchorStyles.Right; Controls.Add(content);

    // Cabecera
    var logo = Add(content, new GameTile(), 24, 22, 58, 58);
    hTitle = Add(content, new Lbl("Moonly SpaceWar", 15f, true, Theme.Text), 100, 18, 520, 32);
    hSub = Add(content, new Lbl("", 11f, false, Theme.Sub), 100, 50, 600, 26);
    hBar = Add(content, new Bar(), 100, 80, 440, 10);
    power = new Toggle(true); power.Location = new Point(content.Width - Theme.S(24) - power.Width, Theme.S(32));
    power.Anchor = AnchorStyles.Top | AnchorStyles.Right; content.Controls.Add(power);
    power.Changed += (o, e) => { if (power.On) StartBot(); else StopBot(); };
    var sep = Add(content, new Line(), 0, 108, 10, 1); sep.Width = content.Width; sep.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;

    pgPanel = Page(); pgLog = Page(); pgSet = Page(); pgHelp = Page();
    BuildPanel(); BuildLog(); BuildSettings(); BuildHelp();
    navPanel.Click += (o, e) => Show(pgPanel, navPanel); navLog.Click += (o, e) => Show(pgLog, navLog);
    navSet.Click += (o, e) => Show(pgSet, navSet); navHelp.Click += (o, e) => Show(pgHelp, navHelp);
    Show(pgPanel, navPanel);
    ResumeLayout();
  }

  NavItem Nav(string t, string g, int y) { var n = Add(side, new NavItem(t, g), 16, y, 238, 50); navs.Add(n); return n; }
  Panel Page() {
    var p = new GlassPage();   // transparente: deja ver el cristal de la tarjeta de contenido
    p.Bounds = new Rectangle(Theme.S(2), Theme.S(110), content.Width - Theme.S(4), content.Height - Theme.S(122));
    p.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Bottom | AnchorStyles.Right; p.Visible = false; content.Controls.Add(p); return p;
  }
  void Show(Panel p, NavItem n) {
    foreach (var x in new[] { pgPanel, pgLog, pgSet, pgHelp }) x.Visible = x == p;
    foreach (var x in navs) { x.Selected = x == n; x.Invalidate(); }
  }

  Card InfoBox(Panel parent, int y, int h, string text) {
    var c = Add(parent, new Card(), 22, y, 836, h); c.Fill = Theme.Content; c.Radius = 16;
    c.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
    var ic = Add(c, new Lbl("", 13f, false, Theme.Sub), 18, 0, 30, 30); ic.Fnt = Theme.Icon(13); ic.Top = Theme.S(16);
    var l = Add(c, new Lbl(text, 10.5f, false, Color.FromArgb(215, 208, 216)), 54, 12, 760, h - 18); l.Wrap = true;
    l.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
    return c;
  }

  void BuildPanel() {
    var p = pgPanel;
    Add(p, new Lbl("Panel", 17f, true, Theme.Text), 22, 16, 300, 40);
    InfoBox(p, 64, 66, "F8 pausa y F9 para el bot. Funciona en segundo plano sin usar tu ratón ni tu teclado (no minimices el juego). En Automático juega solo Ranked; nunca pulsa ¡PLAY!.");
    preview = Add(p, new PreviewBox(), 22, 148, 300, 468);
    preview.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Bottom;
    Add(p, new Lbl("En vivo", 12f, true, Theme.Text), 342, 148, 200, 28);
    stState = Add(p, new StatCard("Estado"), 342, 182, 254, 100);
    stFps = Add(p, new StatCard("Velocidad"), 606, 182, 254, 100);
    stGames = Add(p, new StatCard("Partidas"), 342, 292, 254, 100);
    stTime = Add(p, new StatCard("Tiempo activo"), 606, 292, 254, 100);
    pause = Add(p, new Pill("Pausar (F8)", "", true), 342, 410, 166, 46);
    pause.Click += (o, e) => { if (SpaceBot.Running) SpaceBot.PauseReq = !SpaceBot.PauseReq; else AddLog("El bot no está en marcha."); };
    var shot = Add(p, new Pill("Captura", "", false), 518, 410, 160, 46);
    shot.Click += (o, e) => SavePreview();
    var folder = Add(p, new Pill("Carpeta", "", false), 688, 410, 172, 46);
    folder.Click += (o, e) => OpenShots();
    var leg = Add(p, new Card(), 342, 470, 518, 146); leg.Radius = 16;
    Add(leg, new Lbl("Qué ves en la vista en vivo", 11f, true, Theme.Text), 18, 12, 400, 26);
    LegendRow(leg, 42, Theme.Green, "Tu nave (cuadro verde)");
    LegendRow(leg, 66, Theme.Red, "Hacia dónde se mueve el bot (línea roja)");
    LegendRow(leg, 90, Color.Cyan, "Balas y enemigos peligrosos, con su dirección");
    LegendRow(leg, 114, Theme.Yellow, "Enemigo al que está apuntando");
  }
  void LegendRow(Control parent, int y, Color c, string t) {
    var d = Add(parent, new Dot(c), 20, y + 6, 12, 12);
    Add(parent, new Lbl(t, 10.5f, false, Theme.Sub), 42, y, 450, 24);
  }

  void BuildLog() {
    var p = pgLog;
    Add(p, new Lbl("Registro", 17f, true, Theme.Text), 22, 16, 300, 40);
    var clear = Add(p, new Pill("Limpiar", "", false), 730, 16, 128, 40);
    clear.Anchor = AnchorStyles.Top | AnchorStyles.Right;
    clear.Click += (o, e) => { log.Clear(); logLines = 0; navLog.Badge = ""; navLog.Invalidate(); };
    var c = Add(p, new Card(), 22, 70, 836, 556); c.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Bottom | AnchorStyles.Right;
    c.Tint = Color.FromArgb(8, 7, 10); c.Alpha = 235;   // cristal oscuro casi opaco: el texto se lee bien
    log = new TextBox(); log.Multiline = true; log.ReadOnly = true; log.BorderStyle = BorderStyle.None; log.ScrollBars = ScrollBars.Vertical;
    log.BackColor = Color.FromArgb(15, 14, 18); log.ForeColor = Color.FromArgb(220, 212, 222); log.Font = new Font("Consolas", 10f);
    log.Bounds = new Rectangle(Theme.S(18), Theme.S(16), c.Width - Theme.S(30), c.Height - Theme.S(30));
    log.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Bottom | AnchorStyles.Right; c.Controls.Add(log);
  }

  Toggle ToggleRow(Panel p, int y, string title, string desc) {
    var c = Add(p, new Card(), 22, y, 836, 74); c.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
    Add(c, new Lbl(title, 11.5f, true, Theme.Text), 20, 12, 640, 26);
    Add(c, new Lbl(desc, 10f, false, Theme.Sub), 20, 40, 700, 24);
    var t = new Toggle(false); t.Location = new Point(c.Width - Theme.S(22) - t.Width, (c.Height - t.Height) / 2);
    t.Anchor = AnchorStyles.Top | AnchorStyles.Right; c.Controls.Add(t);
    t.Changed += (o, e) => { ApplySettings(); SaveSettings(); };
    return t;
  }
  Slider SliderRow(Panel p, int y, string title, string desc, double min, double max, double step, out Lbl val) {
    var c = Add(p, new Card(), 22, y, 836, 96); c.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
    Add(c, new Lbl(title, 11.5f, true, Theme.Text), 20, 12, 400, 26);
    Add(c, new Lbl(desc, 10f, false, Theme.Sub), 20, 40, 420, 44).Wrap = true;
    val = Add(c, new Lbl("", 11f, true, Theme.Text), 700, 12, 120, 26); val.Anchor = AnchorStyles.Top | AnchorStyles.Right;
    var s = Add(c, new Slider(min, max, step), 452, 40, 366, 36); s.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
    s.Changed += (o, e) => { ApplySettings(); SaveSettings(); };
    return s;
  }

  void BuildSettings() {
    var p = pgSet; p.AutoScroll = true;
    Add(p, new Lbl("Ajustes del bot", 17f, true, Theme.Text), 22, 16, 400, 40);
    var reset = Add(p, new Pill("Valores por defecto", "", false), 660, 16, 198, 40);
    reset.Anchor = AnchorStyles.Top | AnchorStyles.Right; reset.Click += (o, e) => { Defaults(); ApplySettings(); SaveSettings(); AddLog("Ajustes restablecidos."); };
    tOne = ToggleRow(p, 70, "Parar al terminar la partida", "Se detiene en la pantalla de resultados o al acabar una fase de Ranked.");
    tShots = ToggleRow(p, 152, "Guardar capturas de depuración", "Guarda una foto cada 4 s y los últimos segundos antes de morir en la carpeta \"capturas\".");
    tPrev = ToggleRow(p, 234, "Vista en vivo", "Muestra en el panel lo que ve el bot. Desactivala si notas que va lento.");
    tTop = ToggleRow(p, 316, "Panel siempre encima", "Mantiene esta ventana por encima de las demás, incluido el juego.");
    sAggr = SliderRow(p, 398, "Agresividad", "Cuánto persigue a los enemigos. Más alto = más puntos, pero se arriesga más.", 0, 1.5, 0.1, out vAggr);
    sMargin = SliderRow(p, 502, "Margen de seguridad", "Distancia que deja a balas y enemigos al esquivar. Más alto = más prudente.", 18, 48, 2, out vMargin);
    sLimit = SliderRow(p, 606, "Límite de tiempo", "El bot se para solo al pasar este tiempo. 0 = sin límite.", 0, 120, 5, out vLimit);
    Add(p, new Lbl("", 1, false, Theme.Sub), 22, 712, 10, 10);   // margen inferior al hacer scroll
  }

  void BuildHelp() {
    var p = pgHelp; p.AutoScroll = true;
    Add(p, new Lbl("Cómo usarlo", 17f, true, Theme.Text), 22, 16, 400, 40);
    string[,] steps = {
      { "1", "Abre el juego", "Abre Space Shooter en Google Play Games. No cambies el tamaño de la ventana: el bot está ajustado a su tamaño normal." },
      { "2", "Elige el modo", "Automático: juega Ranked de principio a fin y cierra anuncios (nunca ¡PLAY!). Solo jugar: solo mueve la nave; los menús los manejas tú." },
      { "3", "Enciende el bot", "Pulsa el interruptor de arriba a la derecha. Puedes seguir usando el PC: el juego puede quedar detrás de otras ventanas, pero no minimizado." },
      { "4", "Ranked", "En Automático el bot juega solo Ranked: pulsa RANKEDS, juega cada oleada, pasa a la siguiente fase y al terminar vuelve al menú. Si no queda energía, espera." },
      { "5", "Controla", "F8 pausa o reanuda, F9 para el bot. Si va mal, sube el margen de seguridad en Ajustes; si mata poco, sube la agresividad." },
    };
    for (int i = 0; i < steps.GetLength(0); i++) {
      var c = Add(p, new Card(), 22, 70 + i * 100, 836, 88); c.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
      var n = Add(c, new Dot(Theme.Accent), 20, 24, 40, 40); n.Label = steps[i, 0];
      Add(c, new Lbl(steps[i, 1], 11.5f, true, Theme.Text), 78, 12, 700, 26);
      var d = Add(c, new Lbl(steps[i, 2], 10f, false, Theme.Sub), 78, 40, 740, 44); d.Wrap = true; d.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
    }
  }

  // ---------- Bot ----------
  void StartBot() {
    if (SpaceBot.Running) return;
    if (!SpaceBot.GameWindowExists()) {
      AddLog("No encuentro la ventana del juego. Abre Space Shooter en Google Play Games y vuelve a intentarlo.");
      power.Set(false); return;
    }
    ApplySettings();
    shotsDir = tShots.On ? Path.Combine(baseDir, "capturas", DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss")) : "";
    bool auto = mode.Index == 0, one = tOne.On; int secs = (int)(sLimit.Value * 60);
    SpaceBot.StopReq = false; SpaceBot.PauseReq = false; SpaceBot.Running = true; botStart = DateTime.Now;
    botThread = new Thread(() => {
      try { SpaceBot.Run(secs, shotsDir, auto, one); }
      catch (Exception ex) { logQ.Enqueue("ERROR: " + ex.Message); }
      finally { SpaceBot.Running = false; }
    });
    botThread.IsBackground = true; botThread.Start();
    AddLog("Bot en marcha (" + (auto ? "automático" : "solo jugar") + "). Funciona en segundo plano.");
  }
  void StopBot() {
    if (!SpaceBot.Running) return;
    SpaceBot.StopReq = true;
  }

  void ApplySettings() {
    SpaceBot.ChaseW = sAggr.Value; SpaceBot.Margin = sMargin.Value; SpaceBot.WantPreview = tPrev.On;
    TopMost = tTop.On;
    string[] lv = { "Muy baja", "Baja", "Media", "Alta", "Máxima" };
    double a = sAggr.Value; int li = a < 0.25 ? 0 : a < 0.45 ? 1 : a < 0.85 ? 2 : a < 1.2 ? 3 : 4;
    vAggr.Text = lv[li] + " (" + a.ToString("0.0") + ")";
    vMargin.Text = sMargin.Value.ToString("0") + " px";
    vLimit.Text = sLimit.Value == 0 ? "Sin límite" : sLimit.Value.ToString("0") + " min";
    foreach (var l in new[] { vAggr, vMargin, vLimit }) {
      using (var g = l.CreateGraphics()) { var w = (int)g.MeasureString(l.Text, l.Fnt).Width + 4; l.Left = l.Parent.Width - Theme.S(22) - w; l.Width = w; }
    }
    if (!tPrev.On) { preview.Img = null; preview.Invalidate(); }
  }
  void Defaults() {
    mode.Set(0); tOne.Set(false); tShots.Set(false); tPrev.Set(true); tTop.Set(false);
    sAggr.Value = 0.6; sMargin.Value = 28; sLimit.Value = 0;
    foreach (var s in new[] { sAggr, sMargin, sLimit }) s.Invalidate();
  }
  void LoadSettings() {
    Defaults();
    try {
      if (File.Exists(iniPath)) foreach (var line in File.ReadAllLines(iniPath)) {
        int i = line.IndexOf('='); if (i < 0) continue;
        string k = line.Substring(0, i).Trim(), v = line.Substring(i + 1).Trim();
        double d; double.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out d);
        switch (k) {
          case "modo": mode.Set(v == "1" ? 1 : 0); break;
          case "parar": tOne.Set(v == "1"); break;
          case "capturas": tShots.Set(v == "1"); break;
          case "vista": tPrev.Set(v == "1"); break;
          case "encima": tTop.Set(v == "1"); break;
          case "agresividad": sAggr.Value = Math.Max(0, Math.Min(1.5, d)); break;
          case "margen": sMargin.Value = Math.Max(18, Math.Min(48, d)); break;
          case "límite": sLimit.Value = Math.Max(0, Math.Min(120, d)); break;
        }
      }
    } catch { }
    ApplySettings();
  }
  void SaveSettings() {
    var ci = System.Globalization.CultureInfo.InvariantCulture;
    try {
      File.WriteAllLines(iniPath, new[] {
        "modo=" + mode.Index, "parar=" + (tOne.On ? 1 : 0), "capturas=" + (tShots.On ? 1 : 0), "vista=" + (tPrev.On ? 1 : 0),
        "encima=" + (tTop.On ? 1 : 0), "agresividad=" + sAggr.Value.ToString(ci), "margen=" + sMargin.Value.ToString(ci), "límite=" + sLimit.Value.ToString(ci) });
    } catch { }
  }

  void OpenShots() {
    string d = Path.Combine(baseDir, "capturas"); Directory.CreateDirectory(d);
    Process.Start("explorer.exe", "\"" + d + "\"");
  }
  void SavePreview() {
    Bitmap copy = null;
    lock (SpaceBot.PrevLock) { if (SpaceBot.Preview != null) copy = new Bitmap(SpaceBot.Preview); }
    if (copy == null) { AddLog("No hay vista en vivo que guardar (enciende el bot y la vista en vivo)."); return; }
    string d = Path.Combine(baseDir, "capturas"); Directory.CreateDirectory(d);
    string f = Path.Combine(d, "vista_" + DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss") + ".png");
    copy.Save(f, System.Drawing.Imaging.ImageFormat.Png); copy.Dispose();
    AddLog("Captura guardada: " + f);
  }

  void AddLog(string s) { logQ.Enqueue(DateTime.Now.ToString("HH:mm:ss") + "  " + s); }

  static string Dur(TimeSpan t) { return t.TotalHours >= 1 ? ((int)t.TotalHours).ToString() + ":" + t.ToString("mm\\:ss") : t.ToString("mm\\:ss"); }

  void Tick() {
    string s; bool any = false;
    while (logQ.TryDequeue(out s)) {
      if (logLines > 2000) { log.Clear(); logLines = 0; }
      log.AppendText(s + Environment.NewLine); logLines++; any = true;
      stState.Sub = s.Length > 10 ? s.Substring(10) : s; if (stState.Sub.Length > 38) stState.Sub = stState.Sub.Substring(0, 38) + "...";
    }
    if (any) { navLog.Badge = logLines.ToString(); navLog.Invalidate(); }

    bool run = SpaceBot.Running;
    if (power.On != run && !(power.On && botThread != null && botThread.IsAlive)) power.Set(run);
    if (!run && (DateTime.Now - lastGameCheck).TotalSeconds > 1.5) { lastGameCheck = DateTime.Now; gameFound = SpaceBot.GameWindowExists(); }

    string st = run ? SpaceBot.Status : "Detenido";
    Color dot = run ? (SpaceBot.PauseReq ? Theme.Yellow : Theme.Green) : (gameFound ? Theme.Sub : Theme.Red);
    var el = run ? DateTime.Now - botStart : TimeSpan.Zero;
    hSub.Text = run ? (st + "  ·  " + SpaceBot.Fps.ToString("0") + " fps  ·  " + SpaceBot.Games + " partidas  ·  " + Dur(el))
                    : (gameFound ? "Juego detectado  ·  listo para empezar" : "No encuentro el juego  ·  abre Space Shooter en Google Play Games");
    hSub.Col = run ? Theme.Sub : (gameFound ? Theme.Sub : Theme.Red);
    double lim = sLimit.Value * 60;
    hBar.Value = run ? (lim > 0 ? el.TotalSeconds / lim : 1.0) : 0; hBar.Invalidate();

    stState.Value = st; stState.ValueCol = dot == Theme.Sub ? Theme.Text : dot; stState.Invalidate();
    stFps.Value = run ? SpaceBot.Fps.ToString("0") + " fps" : "-"; stFps.Sub = "Más fps = reacciona antes"; stFps.Invalidate();
    stGames.Value = SpaceBot.Games.ToString(); stGames.Sub = "Partidas terminadas"; stGames.Invalidate();
    stTime.Value = run ? Dur(el) : "-"; stTime.Sub = lim > 0 ? "Límite: " + sLimit.Value.ToString("0") + " min" : "Sin límite de tiempo"; stTime.Invalidate();
    pause.Text = SpaceBot.PauseReq && run ? "Reanudar (F8)" : "Pausar (F8)"; pause.Glyph = SpaceBot.PauseReq && run ? "" : ""; pause.Invalidate();

    if (run && tPrev.On && pgPanel.Visible) {
      Bitmap copy = null;
      lock (SpaceBot.PrevLock) { if (SpaceBot.Preview != null) copy = new Bitmap(SpaceBot.Preview); }
      if (copy != null) { var old = preview.Img; preview.Img = copy; preview.Invalidate(); if (old != null) old.Dispose(); }
    }
  }

  protected override void OnFormClosing(FormClosingEventArgs e) {
    SpaceBot.StopReq = true;
    if (botThread != null) botThread.Join(2000);
    SaveSettings();
    base.OnFormClosing(e);
  }
}

class GameTile : Base {
  protected override void OnPaint(PaintEventArgs e) {
    var g = e.Graphics; Theme.Hq(g);
    var r = new RectangleF(0, 0, Width - 1, Height - 1);
    if (Theme.Logo != null) { g.DrawImage(Theme.Logo, r); return; }
    using (var p = Theme.RR(r, Theme.S(12))) {
      using (var b = new LinearGradientBrush(r, Color.FromArgb(240, 150, 60), Color.FromArgb(40, 120, 255), 60f)) {
        var cb = new ColorBlend(3); cb.Colors = new[] { Color.FromArgb(240, 150, 70), Color.FromArgb(60, 170, 255), Color.FromArgb(30, 90, 255) };
        cb.Positions = new[] { 0f, 0.55f, 1f }; b.InterpolationColors = cb; g.FillPath(b, p);
      }
    }
    using (var f = Theme.F(13f, true)) Theme.Text_(g, "SS", f, Color.White, Theme.S(8), Height - Theme.S(30));
  }
}
// Pagina transparente dentro de la tarjeta de contenido (pinta el mismo fondo de cristal)
class GlassPage : Panel {
  public GlassPage() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true); }
  protected override void OnPaintBackground(PaintEventArgs e) {
    Theme.PaintScene(e.Graphics, this);
    var c = Parent as Card;
    if (c != null) using (var b = new SolidBrush(Color.FromArgb(c.Alpha, c.Tint))) e.Graphics.FillRectangle(b, ClientRectangle);
  }
  protected override void OnScroll(ScrollEventArgs se) { base.OnScroll(se); Invalidate(true); }
}
// Botones de ventana integrados (minimizar, maximizar, cerrar)
class WinBtn : Base {
  public string Glyph; bool danger;
  public WinBtn(string glyph, bool isClose) { Glyph = glyph; danger = isClose; }
  protected override void OnPaintBackground(PaintEventArgs e) { Theme.PaintScene(e.Graphics, this); }
  protected override void OnPaint(PaintEventArgs e) {
    var g = e.Graphics; Theme.Hq(g);
    var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
    if (hover) {
      if (danger) using (var p = Theme.RR(r, Theme.S(10))) using (var b = new SolidBrush(Color.FromArgb(220, 232, 60, 80))) g.FillPath(b, p);
      else Theme.Glass(g, r, Theme.S(10), Color.White, 26);
    }
    using (var fi = Theme.Icon(9.5f)) { var s = g.MeasureString(Glyph, fi); Theme.Text_(g, Glyph, fi, hover ? Color.White : Color.FromArgb(200, 255, 255, 255), (Width - s.Width) / 2, (Height - s.Height) / 2 + 1); }
  }
}
class Line : Base {
  protected override void OnPaint(PaintEventArgs e) { using (var b = new SolidBrush(Color.FromArgb(30, 255, 255, 255))) e.Graphics.FillRectangle(b, ClientRectangle); }
}
class Dot : Base {
  public Color C; public string Label;
  public Dot(Color c) { C = c; }
  protected override void OnPaint(PaintEventArgs e) {
    var g = e.Graphics; Theme.Hq(g);
    if (Label == null) { using (var b = new SolidBrush(C)) g.FillEllipse(b, 0, 0, Width - 1, Height - 1); return; }
    using (var p = Theme.RR(new RectangleF(0, 0, Width - 1, Height - 1), Theme.S(12)))
    using (var b = new LinearGradientBrush(ClientRectangle, Color.FromArgb(190, 70, 120), Color.FromArgb(120, 36, 78), 90f)) g.FillPath(b, p);
    using (var f = Theme.F(13f, true)) { var s = g.MeasureString(Label, f); Theme.Text_(g, Label, f, Color.White, (Width - s.Width) / 2, (Height - s.Height) / 2); }
  }
}

static class Program {
  [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
  [STAThread] static void Main() {
    SetProcessDPIAware();
    Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
    Application.Run(new MainForm());
  }
}
