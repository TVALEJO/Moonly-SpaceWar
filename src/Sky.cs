// Fondo vivo del panel: una nave que cruza la nebulosa (assets/orion.frag), dibujada con OpenGL.
// Se pinta en pequeño y a pocos fotogramas, y se para si la ventana no esta delante: no puede quitarle grafica al juego.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

class Sky : Control {
  const float Detail = 0.9f; const int MaxSide = 1500, FrameMs = 33;
  public Func<float> Mood = () => 0f;                 // 0 en calma, 1 combatiendo
  public Func<float[]> Flight = () => new[] { 0f, -0.1f, 0.13f, 0.18f };   // centro (x, y), tamaño de la nave, medio carril
  public Func<IEnumerable<Plate>> Plates = () => new Plate[0];            // paneles: el lienzo dibuja su borde suave
  public struct Plate { public Rectangle R; public float Radius; public Color Fill, Line; }

  IntPtr dc, rc; uint prog, copy, fbo, tex; int tw, th; bool ready, failed, still;
  float time = 40, mood; DateTime last = DateTime.MinValue; Timer timer; Form form;

  public Sky() {
    SetStyle(ControlStyles.Opaque | ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint, true);
    SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable, false);
    timer = new Timer(); timer.Interval = 15; timer.Tick += (o, e) => Frame();
  }
  protected override CreateParams CreateParams {
    get { var cp = base.CreateParams; cp.ClassStyle |= 0x20; cp.Style |= 0x02000000 | 0x04000000; return cp; }   // CS_OWNDC, sin pintar sobre los paneles
  }
  protected override void OnHandleCreated(EventArgs e) {
    base.OnHandleCreated(e);
    try { Start(); ready = true; } catch (Exception ex) { failed = true; Why = ex.Message; }
    int on = 1; if (SystemParametersInfo(0x1042, 0, ref on, 0)) still = on == 0;   // «Efectos de animación» de Windows
    form = FindForm(); if (form != null) { form.Activated += (o, a) => Invalidate(); form.Deactivate += (o, a) => Invalidate(); }
    timer.Start();
  }
  public string Why = "";   // por qué no hay fondo animado, para el registro
  protected override void OnHandleDestroyed(EventArgs e) {
    timer.Stop(); ready = false;
    if (rc != IntPtr.Zero) { wglMakeCurrent(IntPtr.Zero, IntPtr.Zero); wglDeleteContext(rc); rc = IntPtr.Zero; }
    base.OnHandleDestroyed(e);
  }
  protected override void OnResize(EventArgs e) { base.OnResize(e); Invalidate(); }
  protected override void OnPaint(PaintEventArgs e) {
    if (ready) { Draw(); return; }
    using (var b = new LinearGradientBrush(new Rectangle(0, 0, Math.Max(1, Width), Math.Max(1, Height)), Color.FromArgb(28, 24, 92), Color.FromArgb(5, 4, 12), 60f)) e.Graphics.FillRectangle(b, ClientRectangle);
    e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
    foreach (var p in Plates()) using (var path = Theme.RR(p.R, p.Radius)) using (var b = new SolidBrush(p.Fill)) e.Graphics.FillPath(b, path);
  }
  // Los bordes y la franja de arriba son de la ventana: asi se arrastra y se cambia de tamaño
  protected override void WndProc(ref Message m) {
    if (m.Msg == 0x84) { m.Result = (IntPtr)(-1); return; }   // HTTRANSPARENT
    base.WndProc(ref m);
  }

  void Frame() {
    if (!ready || !Visible || form == null || form.WindowState == FormWindowState.Minimized) return;
    float target = Mood();
    bool front = Form.ActiveForm == form;
    if (still) { if (mood != target) { mood = target; Draw(); } return; }
    double ms = (DateTime.Now - last).TotalMilliseconds;
    // Detras de otra ventana solo se mueve mientras cambia de estado
    if (ms < FrameMs || (!front && Math.Abs(mood - target) < 0.01f)) return;
    float dt = (float)Math.Min(0.1, ms / 1000); last = DateTime.Now;
    time += dt; mood += (target - mood) * Math.Min(1, dt * 1.6f);
    Draw();
  }

  void Draw() {
    if (!ready || Width < 2 || Height < 2 || !wglMakeCurrent(dc, rc)) return;
    float sc = Math.Min(Detail, MaxSide / (float)Math.Max(Width, Height));
    int w = Math.Max(1, (int)(Width * sc)), h = Math.Max(1, (int)(Height * sc));
    if (w != tw || h != th) {
      tw = w; th = h; glBindTexture(TEX, tex);
      glTexImage2D(TEX, 0, 0x8058, w, h, 0, 0x1908, 0x1401, IntPtr.Zero);
    }
    BindFramebuffer(0x8D40, fbo); glViewport(0, 0, w, h); UseProgram(prog);
    Uniform2f(At(prog, "uRes"), w, h); Uniform1f(At(prog, "uTime"), time); Uniform1f(At(prog, "uMood"), mood);
    var f = Flight(); Uniform3f(At(prog, "uFocus"), f[0], f[1], f[2]); Uniform1f(At(prog, "uSize"), f[3]);
    Quad();
    BindFramebuffer(0x8D40, 0); glViewport(0, 0, Width, Height); UseProgram(copy);
    glBindTexture(TEX, tex); Uniform1i(At(copy, "uSky"), 0); Uniform2f(At(copy, "uRes"), Width, Height);
    int n = 0;
    foreach (var p in Plates()) {
      if (n == 12) break;
      Uniform4f(At(copy, "uBox[" + n + "]"), p.R.X + p.R.Width / 2f, Height - p.R.Y - p.R.Height / 2f, p.R.Width / 2f, p.R.Height / 2f);
      Uniform4f(At(copy, "uFill[" + n + "]"), p.Fill.R / 255f, p.Fill.G / 255f, p.Fill.B / 255f, p.Radius);
      Uniform3f(At(copy, "uLine[" + n + "]"), p.Line.R / 255f, p.Line.G / 255f, p.Line.B / 255f); n++;
    }
    Uniform1i(At(copy, "uCount"), n); Quad(); SwapBuffers(dc);
  }
  static void Quad() { glBegin(4); glVertex2f(-1, -1); glVertex2f(3, -1); glVertex2f(-1, 3); glEnd(); }
  readonly Dictionary<string, int> places = new Dictionary<string, int>();
  int At(uint p, string n) { int l; string k = p + n; if (!places.TryGetValue(k, out l)) { l = GetUniformLocation(p, n); places[k] = l; } return l; }

  const string Vertex = "#version 120\nvoid main(){gl_Position=vec4(gl_Vertex.xy,0.,1.);}";
  const string Head = @"#version 120
uniform vec2 uRes;uniform float uTime;uniform vec3 uFocus;uniform float uSize;uniform float uMood;
const vec3 uBase=vec3(.020,.016,.047),uAcc=vec3(.290,.361,1.),uTint=vec3(1.,.247,.369),uLit=vec3(.902,.894,1.);
float hash(vec2 p){p=fract(p*vec2(123.34,456.21));p+=dot(p,p+45.32);return fract(p.x*p.y);}
float noise(vec2 p){vec2 i=floor(p),f=fract(p);vec2 u=f*f*(3.-2.*f);
  return mix(mix(hash(i),hash(i+vec2(1.,0.)),u.x),mix(hash(i+vec2(0.,1.)),hash(i+vec2(1.,1.)),u.x),u.y);}
float fbm(vec2 p){float v=0.,a=.5;for(int i=0;i<5;i++){v+=a*noise(p);p*=2.02;a*=.5;}return v;}
";
  const string Tail = "\nvoid main(){vec2 uv=(gl_FragCoord.xy-.5*uRes)/uRes.y;gl_FragColor=vec4(max(wall(uv,vec2(0.),0.,uTime),0.),1.);}";
  // Amplia el cielo, añade un tramado minimo contra las bandas y dibuja los paneles con el borde suave
  const string Copy = @"#version 120
uniform sampler2D uSky;uniform vec2 uRes;uniform vec4 uBox[12];uniform vec4 uFill[12];uniform vec3 uLine[12];uniform int uCount;
void main(){
  vec2 p=gl_FragCoord.xy;vec3 c=texture2D(uSky,p/uRes).rgb;
  c+=(fract(52.9829*fract(dot(p,vec2(.06711,.00583))))-.5)/255.;
  for(int i=0;i<12;i++){
    if(i>=uCount)break;
    float r=min(uFill[i].a,min(uBox[i].z,uBox[i].w));vec2 q=abs(p-uBox[i].xy)-uBox[i].zw+r;
    float d=length(max(q,0.))+min(max(q.x,q.y),0.)-r;
    c*=1.-.45*exp(-max(d,0.)*.09)*step(0.,d);
    c=mix(c,mix(uFill[i].rgb,uLine[i],clamp(d+2.,0.,1.)),clamp(.5-d,0.,1.));
  }
  gl_FragColor=vec4(c,1.);
}";
  static string Resource(string name) {
    using (var s = typeof(Sky).Assembly.GetManifestResourceStream(name)) {
      if (s == null) throw new Exception("falta " + name);
      using (var r = new StreamReader(s, Encoding.UTF8)) return r.ReadToEnd();
    }
  }
  // Los controladores antiguos no admiten acentos ni en los comentarios
  static string Ascii(string s) { var b = new StringBuilder(); foreach (char c in s) if (c < 128) b.Append(c); return b.ToString(); }

  void Start() {
    dc = GetDC(Handle);
    var pf = new PFD { Size = 40, Version = 1, Flags = 0x25, ColorBits = 32 };   // ventana, OpenGL, doble bufer
    int id = ChoosePixelFormat(dc, ref pf);
    if (id == 0 || !SetPixelFormat(dc, id, ref pf)) throw new Exception("sin formato de imagen");
    rc = wglCreateContext(dc);
    if (rc == IntPtr.Zero || !wglMakeCurrent(dc, rc)) throw new Exception("sin OpenGL");
    Load(out CreateShader, "glCreateShader"); Load(out ShaderSource, "glShaderSource"); Load(out CompileShader, "glCompileShader");
    Load(out GetShaderiv, "glGetShaderiv"); Load(out GetShaderInfoLog, "glGetShaderInfoLog"); Load(out CreateProgram, "glCreateProgram");
    Load(out AttachShader, "glAttachShader"); Load(out LinkProgram, "glLinkProgram"); Load(out GetProgramiv, "glGetProgramiv"); Load(out UseProgram, "glUseProgram");
    Load(out GetUniformLocation, "glGetUniformLocation"); Load(out Uniform1f, "glUniform1f"); Load(out Uniform2f, "glUniform2f");
    Load(out Uniform3f, "glUniform3f"); Load(out Uniform4f, "glUniform4f"); Load(out Uniform1i, "glUniform1i");
    Load(out GenFramebuffers, "glGenFramebuffers"); Load(out BindFramebuffer, "glBindFramebuffer"); Load(out FramebufferTexture2D, "glFramebufferTexture2D");
    var swap = Proc("wglSwapIntervalEXT"); if (swap != IntPtr.Zero) ((SwapFn)Marshal.GetDelegateForFunctionPointer(swap, typeof(SwapFn)))(0);
    prog = Program_(Head + Resource("orion.frag") + Tail); copy = Program_(Copy);
    glGenTextures(1, out tex); glBindTexture(TEX, tex);
    foreach (int k in new[] { 0x2800, 0x2801 }) glTexParameteri(TEX, k, 0x2601);   // lineal
    foreach (int k in new[] { 0x2802, 0x2803 }) glTexParameteri(TEX, k, 0x812F);   // sin repetir
    glTexImage2D(TEX, 0, 0x8058, 4, 4, 0, 0x1908, 0x1401, IntPtr.Zero); tw = th = 4;
    GenFramebuffers(1, out fbo); BindFramebuffer(0x8D40, fbo); FramebufferTexture2D(0x8D40, 0x8CE0, TEX, tex, 0);
    BindFramebuffer(0x8D40, 0);
  }
  uint Program_(string fragment) {
    uint p = CreateProgram();
    foreach (var k in new[] { new KeyValuePair<uint, string>(0x8B31, Vertex), new KeyValuePair<uint, string>(0x8B30, fragment) }) {
      uint s = CreateShader(k.Key); ShaderSource(s, 1, new[] { Ascii(k.Value) }, IntPtr.Zero); CompileShader(s);
      int ok; GetShaderiv(s, 0x8B81, out ok);
      if (ok == 0) { var log = new StringBuilder(600); int len; GetShaderInfoLog(s, 600, out len, log); throw new Exception(log.ToString()); }
      AttachShader(p, s);
    }
    LinkProgram(p); int linked; GetProgramiv(p, 0x8B82, out linked); if (linked == 0) throw new Exception("no enlaza");
    return p;
  }

  // ---------- OpenGL ----------
  const uint TEX = 0x0DE1;
  static IntPtr Proc(string n) { var p = wglGetProcAddress(n); long v = p.ToInt64(); return v >= -1 && v <= 3 ? IntPtr.Zero : p; }
  static void Load<T>(out T fn, string name) where T : class {
    var p = Proc(name); if (p == IntPtr.Zero) throw new Exception("falta " + name);
    fn = Marshal.GetDelegateForFunctionPointer(p, typeof(T)) as T;
  }
  delegate uint UintUint(uint a); delegate uint UintVoid(); delegate void VoidUint(uint a); delegate void VoidUint2(uint a, uint b);
  delegate void SourceFn(uint s, int n, [MarshalAs(UnmanagedType.LPArray, ArraySubType = UnmanagedType.LPStr)] string[] src, IntPtr len);
  delegate void GetIv(uint s, uint k, out int v); delegate void LogFn(uint s, int max, out int len, StringBuilder log);
  delegate int UniLoc(uint p, [MarshalAs(UnmanagedType.LPStr)] string n);
  delegate void U1f(int l, float a); delegate void U2f(int l, float a, float b); delegate void U3f(int l, float a, float b, float c);
  delegate void U4f(int l, float a, float b, float c, float d); delegate void U1i(int l, int a);
  delegate void GenFn(int n, out uint id); delegate void FbTex(uint t, uint at, uint tt, uint tex, int level); delegate bool SwapFn(int n);
  UintUint CreateShader; UintVoid CreateProgram; SourceFn ShaderSource; VoidUint CompileShader, LinkProgram, UseProgram; VoidUint2 AttachShader, BindFramebuffer;
  GetIv GetShaderiv, GetProgramiv; LogFn GetShaderInfoLog; UniLoc GetUniformLocation; U1f Uniform1f; U2f Uniform2f; U3f Uniform3f; U4f Uniform4f; U1i Uniform1i;
  GenFn GenFramebuffers; FbTex FramebufferTexture2D;

  [StructLayout(LayoutKind.Sequential)] struct PFD {
    public ushort Size, Version; public uint Flags; public byte PixelType, ColorBits, R, RS, G, GS, B, BS, A, AS, Accum, AR, AG, AB, AA, Depth, Stencil, Aux, Layer, Reserved;
    public uint LayerMask, VisibleMask, DamageMask;
  }
  [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
  [DllImport("user32.dll")] static extern bool SystemParametersInfo(int a, int b, ref int v, int c);
  [DllImport("gdi32.dll")] static extern int ChoosePixelFormat(IntPtr dc, ref PFD p);
  [DllImport("gdi32.dll")] static extern bool SetPixelFormat(IntPtr dc, int f, ref PFD p);
  [DllImport("gdi32.dll")] static extern bool SwapBuffers(IntPtr dc);
  [DllImport("opengl32.dll")] static extern IntPtr wglCreateContext(IntPtr dc);
  [DllImport("opengl32.dll")] static extern bool wglMakeCurrent(IntPtr dc, IntPtr rc);
  [DllImport("opengl32.dll")] static extern bool wglDeleteContext(IntPtr rc);
  [DllImport("opengl32.dll")] static extern IntPtr wglGetProcAddress(string n);
  [DllImport("opengl32.dll")] static extern void glViewport(int x, int y, int w, int h);
  [DllImport("opengl32.dll")] static extern void glBegin(uint m);
  [DllImport("opengl32.dll")] static extern void glEnd();
  [DllImport("opengl32.dll")] static extern void glVertex2f(float x, float y);
  [DllImport("opengl32.dll")] static extern void glGenTextures(int n, out uint id);
  [DllImport("opengl32.dll")] static extern void glBindTexture(uint t, uint id);
  [DllImport("opengl32.dll")] static extern void glTexParameteri(uint t, int k, int v);
  [DllImport("opengl32.dll")] static extern void glTexImage2D(uint t, int l, int inner, int w, int h, int b, uint f, uint type, IntPtr data);
}
