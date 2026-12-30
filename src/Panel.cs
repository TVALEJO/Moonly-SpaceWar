// Panel de control del bot de Space Shooter (WinForms dibujado a mano; el fondo vivo esta en Sky.cs).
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
  // Un color, un significado: lavanda = elegido, azul = accion, carmesi = combate o peligro
  public static Color Bg = Color.FromArgb(5, 4, 12), Panel = Color.FromArgb(12, 11, 25), Card = Color.FromArgb(20, 18, 38), Card2 = Color.FromArgb(30, 27, 56),
    Border = Color.FromArgb(42, 38, 76), Text = Color.FromArgb(240, 238, 252), Sub = Color.FromArgb(166, 162, 196),
    Accent = Color.FromArgb(78, 92, 246), Accent2 = Color.FromArgb(98, 112, 255), Picked = Color.FromArgb(224, 221, 255), OnPicked = Color.FromArgb(18, 15, 44),
    Purple = Color.FromArgb(140, 98, 255), Green = Color.FromArgb(88, 220, 150), Red = Color.FromArgb(255, 92, 116), Yellow = Color.FromArgb(246, 196, 84);
  // Azulejos de los mini logos
  public static Color TBlue = Color.FromArgb(62, 82, 224), TRed = Color.FromArgb(206, 40, 74), TViolet = Color.FromArgb(120, 66, 214), TAmber = Color.FromArgb(186, 104, 20), TTeal = Color.FromArgb(14, 122, 136), TPink = Color.FromArgb(188, 48, 128);
  public const string AppVersion = "2.4.0";
  public static Image Logo;   // logo de la app (logo.png junto al exe o recurso incrustado)
  public static GraphicsPath RR(RectangleF r, float rad) {
    var p = new GraphicsPath(); float d = rad * 2;
    if (d > r.Height) d = r.Height; if (d > r.Width) d = r.Width;
    if (d < 1) { p.AddRectangle(r); return p; }
    p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
    p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
    p.CloseFigure(); return p;
  }
  public static Font F(float pt, bool bold) { return new Font("Segoe UI", pt, bold ? FontStyle.Bold : FontStyle.Regular); }
  static string iconFont, headFont;
  static bool Has(string name) { foreach (var ff in FontFamily.Families) if (ff.Name == name) return true; return false; }
  // Titulos y cifras: Bahnschrift, la letra de rotulo tecnico que trae Windows 10 y 11
  public static Font Head(float pt) {
    if (headFont == null) headFont = Has("Bahnschrift SemiBold") ? "Bahnschrift SemiBold" : Has("Bahnschrift") ? "Bahnschrift" : "Segoe UI Semibold";
    return new Font(headFont, pt);
  }
  public static Font Icon(float pt) {
    if (iconFont == null) iconFont = Has("Segoe Fluent Icons") ? "Segoe Fluent Icons" : "Segoe MDL2 Assets";
    return new Font(iconFont, pt);
  }
  public static void Hq(Graphics g) {
    g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
    g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
  }
  public static void Text_(Graphics g, string s, Font f, Color c, float x, float y) {
    using (var b = new SolidBrush(c)) g.DrawString(s, f, b, x, y);
  }
  public static void Center(Graphics g, string s, Font f, Color c, RectangleF r) {
    using (var sf = new StringFormat()) using (var b = new SolidBrush(c)) { sf.Alignment = sf.LineAlignment = StringAlignment.Center; g.DrawString(s, f, b, r, sf); }
  }
  public static void Fill(Graphics g, RectangleF r, float rad, Color c) { using (var p = RR(r, rad)) using (var b = new SolidBrush(c)) g.FillPath(b, p); }
  // Mini logo: azulejo de color con su icono
  public static void Tile(Graphics g, RectangleF r, string glyph, Color c) {
    Fill(g, r, r.Width * 0.29f, c);
    using (var f = Icon(r.Width / K * 0.36f)) Center(g, glyph, f, Color.White, new RectangleF(r.X, r.Y + S(1), r.Width, r.Height));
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

// Tarjeta lisa dentro de una consola
class Card : Panel {
  public Color Fill = Theme.Card, Line = Theme.Border; public int Radius = 14; public bool Outline = false;
  public Card() {
    SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
  }
  protected override void OnPaintBackground(PaintEventArgs e) {
    var g = e.Graphics; Theme.Hq(g);
    using (var b = new SolidBrush(Theme.Panel)) g.FillRectangle(b, -1, -1, Width + 2, Height + 2);
    Theme.Fill(g, new RectangleF(0, 0, Width, Height), Theme.S(Radius), Fill);
  }
  public override Color BackColor { get { return Fill; } set { } }
}

// Consola: panel suelto sobre el espacio. La esquina y la linea las dibuja el lienzo de detras, asi salen suaves
class Deck : Panel {
  public int Radius = 22;
  public Deck() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true); }
  public override Color BackColor { get { return Theme.Panel; } set { } }
  protected override void OnPaintBackground(PaintEventArgs e) { using (var b = new SolidBrush(Theme.Panel)) e.Graphics.FillRectangle(b, ClientRectangle); }
  protected override void OnResize(EventArgs e) {
    base.OnResize(e);
    var old = Region; using (var p = Theme.RR(new RectangleF(0, 0, Width, Height), Theme.S(Radius))) Region = new Region(p); if (old != null) old.Dispose();
  }
  public Sky.Plate Plate() {
    var r = Bounds; r.Inflate(2, 2);
    return new Sky.Plate { R = r, Radius = Theme.S(Radius) + 2, Fill = Theme.Panel, Line = Theme.Border };
  }
}

class Lbl : Base {
  public Font Fnt; public Color Col = Theme.Text; public bool Wrap, Centered;
  public Lbl(string t, float pt, bool bold, Color c) { Text = t; Fnt = Theme.F(pt, bold); Col = c; }
  protected override void OnPaint(PaintEventArgs e) {
    var g = e.Graphics; Theme.Hq(g);
    if (Centered) Theme.Center(g, Text, Fnt, Col, new RectangleF(0, 0, Width, Height));
    else using (var b = new SolidBrush(Col)) {
      if (Wrap) g.DrawString(Text, Fnt, b, new RectangleF(0, 0, Width, Height));
      else g.DrawString(Text, Fnt, b, 0, 0);
    }
  }
  protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }
}

class Tile : Base {
  public string Glyph; public Color C;
  public Tile(string glyph, Color c) { Glyph = glyph; C = c; }
  protected override void OnPaint(PaintEventArgs e) { Theme.Hq(e.Graphics); Theme.Tile(e.Graphics, new RectangleF(0, 0, Width, Height), Glyph, C); }
}

// Marca centrada: logo, nombre y version
class Brand : Base {
  protected override void OnPaint(PaintEventArgs e) {
    var g = e.Graphics; Theme.Hq(g);
    float d = Theme.S(66), x = (Width - d) / 2, y = Theme.S(16);
    if (Theme.Logo != null) g.DrawImage(Theme.Logo, x, y, d, d);
    else Theme.Tile(g, new RectangleF(x, y, d, d), "\uE7FC", Theme.Accent);
    using (var f = Theme.Head(16.5f)) Theme.Center(g, "Moonly SpaceWar", f, Theme.Text, new RectangleF(0, y + d + Theme.S(6), Width, Theme.S(30)));
    using (var f = Theme.F(9.5f, false)) Theme.Center(g, "Versión " + Theme.AppVersion, f, Theme.Sub, new RectangleF(0, y + d + Theme.S(35), Width, Theme.S(20)));
  }
}

class Toggle : Base {
  public bool On; public event EventHandler Changed;
  public Toggle() { Cursor = Cursors.Hand; Size = new Size(Theme.S(50), Theme.S(28)); }
  public void Set(bool v) { if (On != v) { On = v; Invalidate(); } }
  protected override void OnClick(EventArgs e) { On = !On; Invalidate(); if (Changed != null) Changed(this, e); base.OnClick(e); }
  protected override void OnPaint(PaintEventArgs e) {
    var g = e.Graphics; Theme.Hq(g);
    var r = new RectangleF(1, 1, Width - 2, Height - 2);
    Theme.Fill(g, r, r.Height / 2, On ? Theme.Accent : (hover ? Color.FromArgb(74, 68, 120) : Color.FromArgb(56, 51, 96)));
    float pad = Theme.S(4), d = r.Height - pad * 2;
    using (var b = new SolidBrush(On ? Color.White : Color.FromArgb(200, 197, 224))) g.FillEllipse(b, On ? r.Right - pad - d : r.X + pad, r.Y + pad, d, d);
  }
}

// El mando principal: enciende o apaga el bot
class Power : Toggle {
  protected override void OnPaint(PaintEventArgs e) {
    var g = e.Graphics; Theme.Hq(g);
    var r = new RectangleF(0, 0, Width, Height);
    Color c = On ? (hover ? Color.FromArgb(222, 52, 88) : Theme.TRed) : (hover ? Theme.Accent2 : Theme.Accent);
    Theme.Fill(g, r, Theme.S(18), c);
    string t = On ? "Apagar el bot" : "Encender el bot", gl = On ? "\uE71A" : "\uE768";
    using (var f = Theme.Head(14f)) using (var fi = Theme.Icon(13f)) {
      var st = g.MeasureString(t, f); var si = g.MeasureString(gl, fi); float x = (Width - st.Width - si.Width - Theme.S(8)) / 2;
      Theme.Text_(g, gl, fi, Color.White, x, (Height - si.Height) / 2 + 1); Theme.Text_(g, t, f, Color.White, x + si.Width + Theme.S(8), (Height - st.Height) / 2 + 1);
    }
  }
}

// Selector de 2 o 3 opciones
class Seg : Base {
  public string[] Opts; public Color[] Dots; public int Index; public event EventHandler Changed;
  public Seg(string[] o, Color[] d) { Opts = o; Dots = d; Cursor = Cursors.Hand; }
  public void Set(int i) { Index = i; Invalidate(); }
  protected override void OnMouseClick(MouseEventArgs e) {
    int i = Math.Max(0, Math.Min(Opts.Length - 1, e.X * Opts.Length / Math.Max(1, Width)));
    if (i != Index) { Index = i; Invalidate(); if (Changed != null) Changed(this, e); }
    base.OnMouseClick(e);
  }
  protected override void OnPaint(PaintEventArgs e) {
    var g = e.Graphics; Theme.Hq(g);
    Theme.Fill(g, new RectangleF(0, 0, Width, Height), Theme.S(13), Theme.Card2);
    int n = Opts.Length; float pad = Theme.S(4), w = (Width - pad * 2) / n;
    for (int i = 0; i < n; i++) {
      var cell = new RectangleF(pad + i * w, pad, w, Height - pad * 2); bool sel = i == Index;
      if (sel) Theme.Fill(g, cell, Theme.S(10), Theme.Picked);
      using (var f = Theme.F(10f, sel)) {
        var sz = g.MeasureString(Opts[i], f); bool has = Dots != null && i < Dots.Length;
        float dot = has ? Theme.S(8) : 0, gap = has ? Theme.S(6) : 0, x = cell.X + (cell.Width - dot - gap - sz.Width) / 2, cy = cell.Y + cell.Height / 2;
        if (has) using (var b = new SolidBrush(Dots[i])) g.FillEllipse(b, x, cy - dot / 2, dot, dot);
        Theme.Text_(g, Opts[i], f, sel ? Theme.OnPicked : Theme.Sub, x + dot + gap, cy - sz.Height / 2);
      }
    }
  }
}

// Pestaña con su azulejo
class Tab : Base {
  public string Glyph, Badge = ""; public Color C; public bool Selected;
  public Tab(string text, string glyph, Color c) { Text = text; Glyph = glyph; C = c; Cursor = Cursors.Hand; }
  protected override void OnPaint(PaintEventArgs e) {
    var g = e.Graphics; Theme.Hq(g);
    if (Selected || hover) Theme.Fill(g, new RectangleF(0, 0, Width, Height), Theme.S(16), Selected ? Theme.Picked : Theme.Card2);
    float d = Theme.S(28);
    using (var f = Theme.F(10f, true)) {
      float tw = g.MeasureString(Text, f).Width, x = (Width - d - Theme.S(6) - tw) / 2;
      Theme.Tile(g, new RectangleF(x, (Height - d) / 2, d, d), Glyph, C);
      var s = g.MeasureString(Text, f); Theme.Text_(g, Text, f, Selected ? Theme.OnPicked : Theme.Text, x + d + Theme.S(6), (Height - s.Height) / 2);
    }
  }
}

// Accion con el azulejo encima del texto
class Act : Base {
  public string Glyph; public Color C;
  public Act(string text, string glyph, Color c) { Text = text; Glyph = glyph; C = c; Cursor = Cursors.Hand; }
  protected override void OnPaint(PaintEventArgs e) {
    var g = e.Graphics; Theme.Hq(g);
    Theme.Fill(g, new RectangleF(0, 0, Width, Height), Theme.S(15), hover ? Theme.Card2 : Theme.Card);
    float d = Theme.S(28); Theme.Tile(g, new RectangleF((Width - d) / 2, Theme.S(11), d, d), Glyph, C);
    using (var f = Theme.F(9.5f, false)) Theme.Center(g, Text, f, Theme.Text, new RectangleF(-Theme.S(4), Theme.S(43), Width + Theme.S(8), Theme.S(22)));
  }
}

class Pill : Base {
  public string Glyph;
  public Pill(string text, string glyph) { Text = text; Glyph = glyph; Cursor = Cursors.Hand; }
  protected override void OnPaint(PaintEventArgs e) {
    var g = e.Graphics; Theme.Hq(g);
    Theme.Fill(g, new RectangleF(0, 0, Width, Height), Height / 2f, hover ? Theme.Border : Theme.Card2);
    using (var f = Theme.F(10f, true)) using (var fi = Theme.Icon(10.5f)) {
      var st = g.MeasureString(Text, f); var si = g.MeasureString(Glyph, fi); float x = (Width - si.Width - Theme.S(5) - st.Width) / 2;
      Theme.Text_(g, Glyph, fi, Theme.Text, x, (Height - si.Height) / 2 + 1); Theme.Text_(g, Text, f, Theme.Text, x + si.Width + Theme.S(5), (Height - st.Height) / 2);
    }
  }
}

class Bar : Base {
  public double Value;
  protected override void OnPaint(PaintEventArgs e) {
    var g = e.Graphics; Theme.Hq(g); float h = Theme.S(5), y = (Height - h) / 2;
    Theme.Fill(g, new RectangleF(0, y, Width, h), h / 2, Theme.Card2);
    float w = (float)(Math.Max(0, Math.Min(1, Value)) * Width);
    if (w > 1) Theme.Fill(g, new RectangleF(0, y, Math.Max(h, w), h), h / 2, Theme.TRed);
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
    float pad = Theme.S(10), h = Theme.S(6), y = (Height - h) / 2, w = Width - pad * 2;
    Theme.Fill(g, new RectangleF(pad, y, w, h), h / 2, Theme.Card2);
    float t = (float)((Value - Min) / (Max - Min)), fx = pad + t * w, kd = Theme.S(18);
    Theme.Fill(g, new RectangleF(pad, y, Math.Max(h, fx - pad), h), h / 2, Theme.Accent);
    using (var b = new SolidBrush(Color.White)) g.FillEllipse(b, fx - kd / 2, Height / 2f - kd / 2, kd, kd);
  }
}

// Dato en vivo: azulejo, nombre y cifra a la derecha
class Stat : Base {
  public string Glyph, Value = "-", Sub = ""; public Color C, ValueCol = Theme.Text;
  public Stat(string cap, string glyph, Color c) { Text = cap; Glyph = glyph; C = c; }
  public void Put(string v, string sub, Color c) { if (v == Value && sub == Sub && c == ValueCol) return; Value = v; Sub = sub; ValueCol = c; Invalidate(); }
  protected override void OnPaint(PaintEventArgs e) {
    var g = e.Graphics; Theme.Hq(g); float d = Theme.S(30);
    Theme.Tile(g, new RectangleF(0, (Height - d) / 2, d, d), Glyph, C);
    using (var f = Theme.F(10f, true)) Theme.Text_(g, Text, f, Theme.Text, d + Theme.S(9), Theme.S(4));
    using (var f = Theme.F(9f, false)) Theme.Text_(g, Sub, f, Theme.Sub, d + Theme.S(9), Theme.S(23));
    using (var f = Theme.Head(15f)) { var s = g.MeasureString(Value, f); Theme.Text_(g, Value, f, ValueCol, Width - s.Width + Theme.S(3), (Height - s.Height) / 2); }
  }
}

class PreviewBox : Card {
  public Image Img;
  public PreviewBox() { Fill = Color.FromArgb(6, 5, 14); Radius = 18; }
  protected override void OnPaint(PaintEventArgs e) {
    var g = e.Graphics; Theme.Hq(g);
    if (Img == null) {
      float d = Theme.S(44); Theme.Tile(g, new RectangleF((Width - d) / 2, Height / 2f - d - Theme.S(8), d, d), "\uE7F4", Theme.TBlue);
      using (var f = Theme.F(10.5f, false)) Theme.Center(g, "Aquí verás lo que ve el bot\ncuando esté en marcha", f, Theme.Sub, new RectangleF(Theme.S(10), Height / 2f, Width - Theme.S(20), Theme.S(60)));
      return;
    }
    var inner = new RectangleF(Theme.S(8), Theme.S(8), Width - Theme.S(16), Height - Theme.S(16));
    float sc = Math.Min(inner.Width / Img.Width, inner.Height / Img.Height), w = Img.Width * sc, h = Img.Height * sc;
    var dst = new RectangleF(inner.X + (inner.Width - w) / 2, inner.Y + (inner.Height - h) / 2, w, h);
    using (var p = Theme.RR(dst, Theme.S(12))) { g.SetClip(p); g.DrawImage(Img, dst); g.ResetClip(); }
  }
}

// Pagina de la consola derecha
class Page : Panel {
  [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] static extern int SetWindowTheme(IntPtr h, string app, string id);
  public static void DarkBars(Control c) { EventHandler set = (o, e) => { try { SetWindowTheme(c.Handle, "DarkMode_Explorer", null); } catch { } }; if (c.IsHandleCreated) set(null, null); else c.HandleCreated += set; }
  public Page() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true); DarkBars(this); }
  public override Color BackColor { get { return Theme.Panel; } set { } }
  protected override void OnPaintBackground(PaintEventArgs e) { using (var b = new SolidBrush(Theme.Panel)) e.Graphics.FillRectangle(b, ClientRectangle); }
  protected override void OnScroll(ScrollEventArgs se) { base.OnScroll(se); Invalidate(true); }
}
// Botones de ventana (minimizar, maximizar, cerrar)
class WinBtn : Base {
  public string Glyph; bool danger;
  public WinBtn(string glyph, bool isClose) { Glyph = glyph; danger = isClose; }
  protected override void OnPaint(PaintEventArgs e) {
    var g = e.Graphics; Theme.Hq(g); var r = new RectangleF(0, 0, Width, Height);
    if (hover) Theme.Fill(g, r, Theme.S(10), danger ? Theme.TRed : Theme.Card2);
    using (var fi = Theme.Icon(9f)) Theme.Center(g, Glyph, fi, hover ? Color.White : Theme.Sub, new RectangleF(0, 1, Width, Height));
  }
}
class Dot : Base {
  public Color C;
  public Dot(Color c) { C = c; }
  protected override void OnPaint(PaintEventArgs e) { var g = e.Graphics; Theme.Hq(g); using (var b = new SolidBrush(C)) g.FillEllipse(b, 0, 0, Width - 1, Height - 1); }
}

// ---------- Ventana principal ----------
class MainForm : Form {
  [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int v, int size);

  Sky sky; Deck dBrand, dCtl, dLane, dWin, dTabs, dPage; List<Deck> decks = new List<Deck>();
  Seg mode; Tab navPanel, navLog, navSet, navHelp; List<Tab> navs = new List<Tab>();
  Page pgPanel, pgLog, pgSet, pgHelp; Lbl hState, hLast, hSub; Dot hDot, laneDot; Bar hBar; Power power;
  Stat stHits, stGames, stTime, stFps; PreviewBox preview; Act pause; TextBox log;
  Toggle tOne, tShots, tPrev, tTop, tRec, tUpd; Seg sGame, sStrat; Slider sAggr, sMargin, sLimit; Lbl vAggr, vMargin, vLimit;
  System.Windows.Forms.Timer ui; ConcurrentQueue<string> logQ = new ConcurrentQueue<string>(); int logLines;
  bool autoStart;   // --iniciar: el panel arranca con el bot encendido
  bool justUpdated; System.Windows.Forms.Timer updTimer; bool updBusy;   // actualizacion automatica desde GitHub
  Thread botThread; DateTime botStart; string shotsDir = ""; bool gameFound; DateTime lastGameCheck = DateTime.MinValue;
  string baseDir = AppDomain.CurrentDomain.BaseDirectory;
  string iniPath;

  [DllImport("user32.dll")] static extern bool ReleaseCapture();
  [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
  [StructLayout(LayoutKind.Sequential)] struct MARGINS { public int L, R, T, B; }
  [DllImport("dwmapi.dll")] static extern int DwmExtendFrameIntoClientArea(IntPtr h, ref MARGINS m);
  WinBtn bMin, bMax, bClose;

  public MainForm() {
    using (var g = CreateGraphics()) Theme.K = g.DpiX / 96f;
    iniPath = Path.Combine(baseDir, "ajustes.ini");
    Text = "Moonly SpaceWar"; BackColor = Theme.Bg; ForeColor = Theme.Text;
    FormBorderStyle = FormBorderStyle.None;   // sin barra de Windows: la barra va integrada en el diseño
    StartPosition = FormStartPosition.CenterScreen; Font = Theme.F(10f, false);
    ClientSize = new Size(Theme.S(1240), Theme.S(820)); MinimumSize = new Size(Theme.S(1120), Theme.S(784));
    try { Icon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
    LoadLogo();
    Build();
    LoadSettings();
    SpaceBot.Logger = s => logQ.Enqueue(s);
    SpaceBot.LogFile = Path.Combine(baseDir, "registro.txt");
    ui = new System.Windows.Forms.Timer(); ui.Interval = 150; ui.Tick += (o, e) => Tick(); ui.Start();
    if (autoStart) Shown += (o, e) => { power.Set(true); StartBot(); };
    AddLog("Panel listo. Abre el juego y pulsa «Encender el bot» para empezar.");
    Shown += (o, e) => { if (sky.Why != "") AddLog("Fondo fijo: tu tarjeta gráfica no admite el animado (" + sky.Why.Split('\n')[0] + ")."); };
    if (justUpdated) AddLog("Actualizado a la versión " + Theme.AppVersion + " desde GitHub.");
    // Actualizacion automatica: a los 5 s de abrir y luego cada 30 min
    new Thread(() => Updater.CleanOld()) { IsBackground = true }.Start();
    updTimer = new System.Windows.Forms.Timer(); updTimer.Interval = 5000;
    updTimer.Tick += (o, e) => { updTimer.Interval = 30 * 60 * 1000; CheckUpdate(); };
    updTimer.Start();
  }

  // ---------- Actualizacion automatica ----------
  void CheckUpdate() {
    if (updBusy || !tUpd.On) return;
    updBusy = true;
    new Thread(() => {
      try {
        var info = Updater.Latest();
        if (info == null || Updater.Compare(info.Version, Theme.AppVersion) <= 0) { updBusy = false; return; }
        logQ.Enqueue(DateTime.Now.ToString("HH:mm:ss") + "  Nueva versión " + info.Version + " en GitHub: descargando…");
        string f = Updater.Download(info);
        BeginInvoke((Action)(() => ApplyUpdate(f, info.Version)));
      } catch (Exception ex) {
        logQ.Enqueue(DateTime.Now.ToString("HH:mm:ss") + "  No pude buscar actualizaciones (" + ex.Message + "). Lo intento más tarde.");
        updBusy = false;
      }
    }) { IsBackground = true }.Start();
  }
  void ApplyUpdate(string newExe, string version) {
    bool wasRunning = SpaceBot.Running;
    AddLog("Instalando la versión " + version + "…" + (wasRunning ? " El bot sigue jugando al reiniciar." : ""));
    StopBot();
    for (int i = 0; i < 40 && SpaceBot.Running; i++) Thread.Sleep(100);   // suelta teclas antes de cerrar
    SaveSettings();
    SpaceBot.ReleaseInput();
    try {
      Updater.Apply(newExe, wasRunning ? "--iniciar --actualizado" : "--actualizado");
      updTimer.Stop(); Application.Exit();
    } catch (Exception ex) {
      AddLog("No pude instalar la actualización (" + ex.Message + "). Sigo con la versión " + Theme.AppVersion + ".");
      updBusy = false;
      if (wasRunning) { power.Set(true); StartBot(); }
    }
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

  // El lienzo cubre toda la ventana y dibuja el fondo: aqui no se pinta nada
  protected override void OnPaintBackground(PaintEventArgs e) { }
  protected override void OnResize(EventArgs e) {
    base.OnResize(e);
    if (sky == null || WindowState == FormWindowState.Minimized) return;
    if (bMax != null) { bMax.Glyph = WindowState == FormWindowState.Maximized ? "\uE923" : "\uE922"; bMax.Invalidate(); }
    Arrange();
  }

  // Cabina: mandos a la izquierda, el carril de la nave en medio y las pantallas a la derecha
  void Arrange() {
    int W = ClientSize.Width, H = ClientSize.Height, m = Theme.S(16), left = Theme.S(292), right = Theme.S(552);
    sky.Bounds = new Rectangle(0, 0, W, H);
    dBrand.Bounds = new Rectangle(m, m, left, Theme.S(148));
    dCtl.Bounds = new Rectangle(m, dBrand.Bottom + Theme.S(12), left, H - m - dBrand.Bottom - Theme.S(12));
    dWin.Bounds = new Rectangle(W - m - Theme.S(150), m, Theme.S(150), Theme.S(40));
    dTabs.Bounds = new Rectangle(W - m - right, dWin.Bottom + Theme.S(12), right, Theme.S(64));
    dPage.Bounds = new Rectangle(W - m - right, dTabs.Bottom + Theme.S(12), right, H - m - dTabs.Bottom - Theme.S(12));
    int x0 = m + left, x1 = W - m - right, lw = Math.Min(Theme.S(300), x1 - x0 - Theme.S(36));
    dLane.Bounds = new Rectangle((x0 + x1 - lw) / 2, H - m - Theme.S(62), lw, Theme.S(62));
    lane = new RectangleF(x0, 0, x1 - x0, H);
    sky.Invalidate();
  }
  RectangleF lane;
  float[] Flight() {
    float H = Math.Max(1, ClientSize.Height), half = (lane.Width / 2 - Theme.S(12)) / H, ship = Math.Min(0.165f, half * 0.72f);
    return new[] { (lane.X + lane.Width / 2 - ClientSize.Width / 2f) / H, -0.17f, ship, Math.Min(half, 0.32f) };
  }

  T Attach<T>(T d) where T : Deck { decks.Add(d); sky.Controls.Add(d); return d; }

  void BuildTitleBar() {
    dWin = Attach(new Deck { Radius = 14 });
    bMin = new WinBtn("\uE921", false); bMax = new WinBtn("\uE922", false); bClose = new WinBtn("\uE8BB", true);
    int x = 4; foreach (var b in new[] { bMin, bMax, bClose }) { Add(dWin, b, x, 4, 46, 32); x += 48; }
    bClose.Click += (o, e) => Close();
    bMin.Click += (o, e) => WindowState = FormWindowState.Minimized;
    bMax.Click += (o, e) => ToggleMax();
    var tips = new ToolTip(); tips.SetToolTip(bClose, "Cerrar"); tips.SetToolTip(bMax, "Maximizar"); tips.SetToolTip(bMin, "Minimizar");
  }
  void ToggleMax() {
    if (WindowState == FormWindowState.Maximized) WindowState = FormWindowState.Normal;
    else { MaximizedBounds = Screen.FromHandle(Handle).WorkingArea; WindowState = FormWindowState.Maximized; }
  }
  // La ventana se arrastra desde cualquier hueco del espacio
  protected override void OnMouseDown(MouseEventArgs e) {
    base.OnMouseDown(e);
    if (e.Button == MouseButtons.Left) {
      if (e.Clicks == 2) { ToggleMax(); return; }
      ReleaseCapture(); SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero);
    }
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
    sky = new Sky(); sky.Bounds = ClientRectangle; Controls.Add(sky);
    sky.Mood = () => SpaceBot.Running && !SpaceBot.PauseReq ? 1f : 0f;
    sky.Flight = Flight;
    sky.Plates = () => { var l = new List<Sky.Plate>(); foreach (var d in decks) l.Add(d.Plate()); return l; };
    dBrand = Attach(new Deck()); dCtl = Attach(new Deck()); dLane = Attach(new Deck { Radius = 18 }); dTabs = Attach(new Deck()); dPage = Attach(new Deck());
    BuildTitleBar();
    var brand = new Brand(); brand.Dock = DockStyle.Fill; dBrand.Controls.Add(brand);
    brand.MouseDown += (o, e) => OnMouseDown(e);

    // Mandos
    var c = dCtl;
    hDot = Add(c, new Dot(Theme.Sub), 20, 23, 11, 11);
    hState = Add(c, new Lbl("Detenido", 18f, true, Theme.Text), 38, 14, 240, 36); hState.Fnt = Theme.Head(18f);
    hLast = Add(c, new Lbl("", 9.5f, false, Theme.Sub), 18, 52, 256, 38); hLast.Wrap = true;
    power = Add(c, new Power(), 18, 98, 256, 56);
    power.Changed += (o, e) => { if (power.On) StartBot(); else StopBot(); };
    pause = Add(c, new Act("Pausar F8", "\uE769", Theme.TAmber), 18, 164, 80, 72);
    pause.Click += (o, e) => { if (SpaceBot.Running) SpaceBot.PauseReq = !SpaceBot.PauseReq; else AddLog("El bot no está en marcha."); };
    var shot = Add(c, new Act("Captura", "\uE722", Theme.TTeal), 106, 164, 80, 72); shot.Click += (o, e) => SavePreview();
    var folder = Add(c, new Act("Carpeta", "\uE8B7", Theme.TViolet), 194, 164, 80, 72); folder.Click += (o, e) => OpenShots();
    mode = Add(c, new Seg(new[] { "Automático", "Solo jugar" }, new[] { Theme.Purple, Color.FromArgb(24, 160, 96) }), 18, 250, 256, 44);
    mode.Changed += (o, e) => { SaveSettings(); AddLog(mode.Index == 0 ? "Modo automático: juega Ranked solo y cierra anuncios. Nunca pulsa ¡PLAY!." : "Modo solo jugar: el bot solo mueve la nave; los menús los manejas tú."); };
    stHits = Add(c, new Stat("Impactos", "\uE945", Theme.TRed), 18, 312, 256, 46);
    stGames = Add(c, new Stat("Partidas", "\uE7FC", Theme.TBlue), 18, 364, 256, 46);
    stTime = Add(c, new Stat("Tiempo", "\uE916", Theme.TAmber), 18, 416, 256, 46);
    stFps = Add(c, new Stat("Reflejos", "\uE9D9", Theme.TTeal), 18, 468, 256, 46);
    hBar = Add(c, new Bar(), 18, 520, 256, 10);
    var reset = Add(c, new Pill("Reiniciar partidas", "\uE777"), 18, 540, 256, 38);
    reset.Click += (o, e) => { SpaceBot.Games = 0; AddLog("Estadísticas reiniciadas."); };

    // Aviso bajo la nave
    laneDot = Add(dLane, new Dot(Theme.Sub), 16, 26, 10, 10);
    hSub = Add(dLane, new Lbl("", 10f, false, Theme.Text), 32, 6, 226, 50); hSub.Centered = true;
    hSub.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top; dLane.Resize += (o, e) => hSub.Width = dLane.Width - Theme.S(46);

    // Pantallas
    navPanel = Nav("En vivo", "\uE7F4", Theme.TBlue, 0); navSet = Nav("Ajustes", "\uE713", Theme.TViolet, 1);
    navLog = Nav("Registro", "\uE8FD", Theme.TTeal, 2); navHelp = Nav("Ayuda", "\uE897", Theme.TAmber, 3);
    dPage.Size = new Size(Theme.S(552), Theme.S(640));
    pgPanel = NewPage(); pgLog = NewPage(); pgSet = NewPage(); pgHelp = NewPage();
    BuildPanel(); BuildLog(); BuildSettings(); BuildHelp();
    navPanel.Click += (o, e) => Show(pgPanel, navPanel); navLog.Click += (o, e) => Show(pgLog, navLog);
    navSet.Click += (o, e) => Show(pgSet, navSet); navHelp.Click += (o, e) => Show(pgHelp, navHelp);
    Show(pgPanel, navPanel);
    foreach (var a in Environment.GetCommandLineArgs()) { if (a == "--ajustes") Show(pgSet, navSet); if (a == "--ayuda") Show(pgHelp, navHelp); if (a == "--iniciar") autoStart = true; if (a == "--actualizado") justUpdated = true; }
    Arrange();
    ResumeLayout();
  }

  Tab Nav(string t, string g, Color c, int i) { var n = Add(dTabs, new Tab(t, g, c), 8 + i * 134, 8, 134, 48); navs.Add(n); return n; }
  Page NewPage() {
    var p = new Page(); p.Bounds = new Rectangle(Theme.S(6), Theme.S(12), dPage.Width - Theme.S(12), dPage.Height - Theme.S(24));
    p.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Bottom | AnchorStyles.Right; p.Visible = false; dPage.Controls.Add(p); return p;
  }
  void Show(Page p, Tab n) {
    foreach (var x in new[] { pgPanel, pgLog, pgSet, pgHelp }) x.Visible = x == p;
    foreach (var x in navs) { x.Selected = x == n; x.Invalidate(); }
  }

  void BuildPanel() {
    var p = pgPanel;
    preview = Add(p, new PreviewBox(), 8, 2, 306, 608); preview.Height = p.Height - Theme.S(4);
    preview.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Bottom;
    var leg = Add(p, new Card(), 326, 2, 206, 262);
    Add(leg, new Lbl("Qué estás viendo", 12f, true, Theme.Text), 16, 14, 180, 26).Fnt = Theme.Head(12f);
    LegendRow(leg, 48, 24, Theme.Green, "Tu nave");
    LegendRow(leg, 84, 44, Theme.Red, "Hacia dónde se mueve el bot");
    LegendRow(leg, 138, 60, Color.Cyan, "Balas y enemigos peligrosos, con su dirección");
    LegendRow(leg, 210, 24, Theme.Yellow, "Enemigo al que apunta");
    var tip = Add(p, new Card(), 326, 276, 206, 210);
    Add(tip, new Tile("\uE7FC", Theme.TBlue), 16, 16, 32, 32);
    Add(tip, new Lbl("En segundo plano", 11f, true, Theme.Text), 56, 21, 146, 26).Fnt = Theme.Head(11f);
    Add(tip, new Lbl("No usa tu ratón ni tu teclado. El juego puede quedar detrás de otras ventanas, pero no minimizado.\n\nF8 pausa y F9 apaga el bot.", 9.75f, false, Theme.Sub), 14, 60, 180, 146).Wrap = true;
  }
  void LegendRow(Control parent, int y, int h, Color c, string t) {
    Add(parent, new Dot(c), 18, y + 5, 11, 11);
    Add(parent, new Lbl(t, 10f, false, Theme.Sub), 38, y, 160, h).Wrap = true;
  }

  void BuildLog() {
    var p = pgLog;
    Add(p, new Lbl("Todo lo que hace el bot, paso a paso", 10.5f, false, Theme.Sub), 12, 10, 340, 26);
    var clear = Add(p, new Pill("Limpiar", "\uE74D"), 418, 2, 114, 38);
    clear.Click += (o, e) => { log.Clear(); logLines = 0; };
    var c = Add(p, new Card(), 8, 50, 524, 560); c.Height = p.Height - Theme.S(52); c.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Bottom;
    c.Fill = Color.FromArgb(6, 5, 14);
    log = new TextBox(); log.Multiline = true; log.ReadOnly = true; log.BorderStyle = BorderStyle.None; log.ScrollBars = ScrollBars.Vertical; Page.DarkBars(log);
    log.BackColor = c.Fill; log.ForeColor = Color.FromArgb(214, 211, 236); log.Font = new Font("Consolas", 10f);
    log.Bounds = new Rectangle(Theme.S(16), Theme.S(14), c.Width - Theme.S(24), c.Height - Theme.S(28));
    log.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Bottom | AnchorStyles.Right; c.Controls.Add(log);
  }

  // ---------- Ajustes: cada fila con su mini logo ----------
  int rowY;
  Card Row(string glyph, Color col, string title, string desc, int h, int textW) {
    var c = Add(pgSet, new Card(), 8, rowY, 508, h); rowY += h + 10;
    Add(c, new Tile(glyph, col), 14, 16, 34, 34);
    Add(c, new Lbl(title, 11f, true, Theme.Text), 58, 11, textW, 24);
    Add(c, new Lbl(desc, 9.5f, false, Theme.Sub), 58, 34, textW, 38).Wrap = true;
    return c;
  }
  Seg SegRow(string glyph, Color col, string title, string desc, string[] opts) {
    var c = Row(glyph, col, title, desc, 126, 436); var s = Add(c, new Seg(opts, null), 14, 74, 480, 42);
    s.Changed += (o, e) => { ApplySettings(); SaveSettings(); };
    return s;
  }
  Toggle ToggleRow(string glyph, Color col, string title, string desc) {
    var c = Row(glyph, col, title, desc, 80, 370); var t = new Toggle(); t.Location = new Point(c.Width - Theme.S(16) - t.Width, (c.Height - t.Height) / 2); c.Controls.Add(t);
    t.Changed += (o, e) => { ApplySettings(); SaveSettings(); };
    return t;
  }
  Slider SliderRow(string glyph, Color col, string title, string desc, double min, double max, double step, out Lbl val) {
    var c = Row(glyph, col, title, desc, 118, 436); val = Add(c, new Lbl("", 10.5f, true, Theme.Picked), 380, 12, 114, 24); val.BringToFront();
    var s = Add(c, new Slider(min, max, step), 8, 74, 492, 36);
    s.Changed += (o, e) => { ApplySettings(); SaveSettings(); };
    return s;
  }

  void BuildSettings() {
    var p = pgSet; p.AutoScroll = true; rowY = 2;
    sGame = SegRow("\uE7FC", Theme.TBlue, "Modo de juego", "Qué juega el Automático: Ranked (oleadas) o ¡PLAY! (partida con jefe).", new[] { "Ranked", "Play" });
    sStrat = SegRow("\uE945", Theme.TViolet, "Estrategia", "Automático usa el patrón grabado solo si las misiones se repiten.", new[] { "Por sí mismo", "Automático", "Patrón" });
    sAggr = SliderRow("\uE7C1", Theme.TRed, "Agresividad", "Cuánto persigue a los enemigos. Más alto = más puntos y más riesgo.", 0, 1.5, 0.1, out vAggr);
    sMargin = SliderRow("\uEA18", Theme.TTeal, "Margen de seguridad", "Distancia que deja a balas y enemigos al esquivar.", 18, 48, 2, out vMargin);
    sLimit = SliderRow("\uE916", Theme.TAmber, "Límite de tiempo", "El bot se para solo al pasar este tiempo. 0 = sin límite.", 0, 120, 5, out vLimit);
    tOne = ToggleRow("\uE71A", Theme.TRed, "Parar al terminar la partida", "Se detiene en los resultados o al acabar una fase de Ranked.");
    tShots = ToggleRow("\uE722", Theme.TTeal, "Capturas al recibir daño", "Guarda el segundo anterior a cada golpe en «capturas».");
    tRec = ToggleRow("\uE7C8", Theme.TPink, "Grabar partidas", "Guarda enemigos y balas en «partidas» para aprender el patrón de Ranked.");
    tPrev = ToggleRow("\uE7F4", Theme.TBlue, "Vista en vivo", "Muestra lo que ve el bot. Desactívala si notas que va lento.");
    tTop = ToggleRow("\uE718", Theme.TViolet, "Panel siempre encima", "Mantiene esta ventana por encima de las demás, incluido el juego.");
    tUpd = ToggleRow("\uE896", Theme.TTeal, "Actualizar automáticamente", "Al abrir y cada 30 min busca una versión nueva y la instala sola.");
    var reset = Add(p, new Pill("Valores por defecto", "\uE777"), 8, rowY, 508, 42);
    reset.Click += (o, e) => { Defaults(); ApplySettings(); SaveSettings(); AddLog("Ajustes restablecidos."); };
    Add(p, new Lbl("", 1, false, Theme.Sub), 8, rowY + 50, 10, 2);   // margen inferior al hacer scroll
  }

  void BuildHelp() {
    var p = pgHelp; p.AutoScroll = true;
    string[,] steps = {
      { "\uE7FC", "Abre el juego", "Abre Space Shooter en Google Play Games. No cambies el tamaño de la ventana: el bot está ajustado a su tamaño normal." },
      { "\uE8AB", "Elige el modo", "Automático: entra en la partida, juega, pasa de fase y cierra anuncios. Solo jugar: solo mueve la nave; los menús los manejas tú." },
      { "\uE768", "Enciende el bot", "Pulsa «Encender el bot». Puedes seguir usando el PC: el juego puede quedar detrás de otras ventanas, pero no minimizado." },
      { "\uE945", "Ranked o Play", "En Ajustes eliges qué juega el Automático: Ranked (todas las fases que pueda y vuelta al menú) o Play (el nivel más alto). Con Patrón se adelanta a las oleadas grabadas." },
      { "\uE769", "Controla", "F8 pausa o reanuda y F9 apaga el bot. Si va mal, sube el margen de seguridad en Ajustes; si mata poco, sube la agresividad." },
    };
    var cols = new[] { Theme.TBlue, Theme.TViolet, Theme.TRed, Theme.TPink, Theme.TAmber };
    for (int i = 0; i < steps.GetLength(0); i++) {
      var c = Add(p, new Card(), 8, 2 + i * 118, 508, 108);
      Add(c, new Tile(steps[i, 0], cols[i]), 16, 18, 40, 40);
      Add(c, new Lbl((i + 1) + ". " + steps[i, 1], 12f, true, Theme.Text), 70, 12, 420, 26).Fnt = Theme.Head(12f);
      Add(c, new Lbl(steps[i, 2], 10f, false, Theme.Sub), 70, 38, 424, 66).Wrap = true;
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
    SpaceBot.GameMode = sGame.Index; SpaceBot.Strategy = sStrat.Index;
    SpaceBot.RecordDir = (tRec.On || sStrat.Index > 0) ? Path.Combine(baseDir, "partidas") : "";
    SpaceBot.PatternDir = Path.Combine(baseDir, "partidas");
    SpaceBot.StopReq = false; SpaceBot.PauseReq = false; SpaceBot.Running = true; botStart = DateTime.Now;
    botThread = new Thread(() => {
      try { SpaceBot.Run(secs, shotsDir, auto, one); }
      catch (Exception ex) { logQ.Enqueue("ERROR: " + ex.Message); }
      finally { SpaceBot.Running = false; }
    });
    botThread.IsBackground = true; botThread.Start();
    AddLog("Bot en marcha (" + (auto ? "automático, " + (sGame.Index == 0 ? "Ranked" : "Play") : "solo jugar") + (sStrat.Index == 1 ? ", estrategia automática" : sStrat.Index == 2 ? ", patrón" : "") + "). Funciona en segundo plano.");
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
      using (var g = l.CreateGraphics()) { var w = (int)g.MeasureString(l.Text, l.Fnt).Width + 4; l.Left = l.Parent.Width - Theme.S(16) - w; l.Width = w; }
    }
    if (!tPrev.On) { preview.Img = null; preview.Invalidate(); }
  }
  void Defaults() {
    mode.Set(0); sGame.Set(0); sStrat.Set(1); tOne.Set(false); tShots.Set(false); tRec.Set(true); tPrev.Set(true); tTop.Set(false); tUpd.Set(true);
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
          case "juego": sGame.Set(v == "1" ? 1 : 0); break;
          case "estrategia": sStrat.Set(v == "2" ? 2 : v == "1" ? 1 : 0); break;
          case "grabar": tRec.Set(v == "1"); break;
          case "capturas": tShots.Set(v == "1"); break;
          case "vista": tPrev.Set(v == "1"); break;
          case "encima": tTop.Set(v == "1"); break;
          case "actualizar": tUpd.Set(v == "1"); break;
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
        "modo=" + mode.Index, "juego=" + sGame.Index, "estrategia=" + sStrat.Index, "grabar=" + (tRec.On ? 1 : 0), "parar=" + (tOne.On ? 1 : 0), "capturas=" + (tShots.On ? 1 : 0), "vista=" + (tPrev.On ? 1 : 0),
        "encima=" + (tTop.On ? 1 : 0), "actualizar=" + (tUpd.On ? 1 : 0), "agresividad=" + sAggr.Value.ToString(ci), "margen=" + sMargin.Value.ToString(ci), "límite=" + sLimit.Value.ToString(ci) });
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

  void AddLog(string s) { string l = DateTime.Now.ToString("HH:mm:ss") + "  " + s; logQ.Enqueue(l); SpaceBot.WriteLogFile(l); }

  static string Dur(TimeSpan t) { return t.TotalHours >= 1 ? ((int)t.TotalHours).ToString() + ":" + t.ToString("mm\\:ss") : t.ToString("mm\\:ss"); }

  // Con el bot parado tambien se vigila que el juego no se quede con el raton capturado
  // (con el bot en marcha lo vigila el propio bot cada segundo)
  DateTime mouseCheckT = DateTime.MinValue; volatile bool mouseChecking;
  void Tick() {
    if (!SpaceBot.Running && !mouseChecking && (DateTime.Now - mouseCheckT).TotalSeconds >= 2) {
      mouseCheckT = DateTime.Now; mouseChecking = true;
      ThreadPool.QueueUserWorkItem(_ => { try { SpaceBot.FixStuckMouse(); } finally { mouseChecking = false; } });
    }
    string s;
    while (logQ.TryDequeue(out s)) {
      if (logLines > 2000) { log.Clear(); logLines = 0; }
      log.AppendText(s + Environment.NewLine); logLines++;
      string t = s.Length > 10 ? s.Substring(10) : s; hLast.Text = t.Length > 72 ? t.Substring(0, 70).TrimEnd() + "…" : t;
    }

    bool run = SpaceBot.Running, paused = run && SpaceBot.PauseReq;
    if (power.On != run && !(power.On && botThread != null && botThread.IsAlive)) power.Set(run);
    if (!run && (DateTime.Now - lastGameCheck).TotalSeconds > 1.5) { lastGameCheck = DateTime.Now; gameFound = SpaceBot.GameWindowExists(); }

    Color dot = run ? (paused ? Theme.Yellow : Theme.Green) : (gameFound ? Theme.Picked : Theme.Red);
    var el = run ? DateTime.Now - botStart : TimeSpan.Zero; double lim = sLimit.Value * 60;
    hState.Text = !run ? "Detenido" : paused ? "En pausa" : "En combate"; hState.Col = Theme.Text;
    if (hDot.C != dot) { hDot.C = laneDot.C = dot; hDot.Invalidate(); laneDot.Invalidate(); }
    hSub.Text = run ? SpaceBot.Status : gameFound ? "Juego detectado. Listo para despegar." : "No encuentro el juego. Ábrelo en Google Play Games.";
    double part = run && lim > 0 ? el.TotalSeconds / lim : 0;
    if (Math.Abs(hBar.Value - part) > 0.002) { hBar.Value = part; hBar.Invalidate(); }

    stHits.Put(SpaceBot.Hits.ToString(), "Quitan 10 puntos cada uno", SpaceBot.Hits > 0 ? Theme.Red : Theme.Text);
    stGames.Put(SpaceBot.Games.ToString(), "Terminadas", Theme.Text);
    stTime.Put(run ? Dur(el) : "-", lim > 0 ? "Límite: " + sLimit.Value.ToString("0") + " min" : "Sin límite", Theme.Text);
    stFps.Put(run ? SpaceBot.Fps.ToString("0") : "-", "Imágenes por segundo", Theme.Text);
    string pt = paused ? "Seguir F8" : "Pausar F8"; if (pause.Text != pt) { pause.Text = pt; pause.Glyph = paused ? "\uE768" : "\uE769"; pause.Invalidate(); }

    if (run && tPrev.On && pgPanel.Visible) {
      Bitmap copy = null;
      lock (SpaceBot.PrevLock) { if (SpaceBot.Preview != null) copy = new Bitmap(SpaceBot.Preview); }
      if (copy != null) { var old = preview.Img; preview.Img = copy; preview.Invalidate(); if (old != null) old.Dispose(); }
    }
  }

  protected override void OnFormClosing(FormClosingEventArgs e) {
    SpaceBot.StopReq = true;
    if (botThread != null) botThread.Join(4000);
    SpaceBot.ReleaseInput();   // por si el bot no llego a terminar su toque: el juego no se queda con el raton
    SaveSettings();
    base.OnFormClosing(e);
  }
}

static class Program {
  [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
  [STAThread] static void Main() {
    SetProcessDPIAware();
    Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
    // Al salir por cualquier camino (cerrar, actualizar, error) se suelta el raton y las teclas del juego
    AppDomain.CurrentDomain.ProcessExit += (o, e) => SpaceBot.ReleaseInput();
    AppDomain.CurrentDomain.UnhandledException += (o, e) => SpaceBot.ReleaseInput();
    Application.Run(new MainForm());
  }
}
