using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading;

public static class SpaceBot {
  [StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; }
  [StructLayout(LayoutKind.Sequential)] struct KEYBDINPUT { public ushort wVk; public ushort wScan; public uint dwFlags; public uint time; public IntPtr extra; }
  // INPUT debe medir 40 bytes en x64 (la union incluye MOUSEINPUT), si no SendInput lo rechaza
  [StructLayout(LayoutKind.Explicit, Size = 40)] struct INPUT { [FieldOffset(0)] public uint type; [FieldOffset(8)] public KEYBDINPUT ki; }
  [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
  [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
  [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h, IntPtr hdc, uint f);
  [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
  [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);
  [DllImport("user32.dll", SetLastError = true)] static extern uint SendInput(uint n, INPUT[] inputs, int size);
  [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y);
  [DllImport("user32.dll")] static extern void mouse_event(uint f, int x, int y, uint d, IntPtr e);

  // ---- Control desde el panel ----
  public static volatile bool StopReq, PauseReq, Running;
  public static volatile string Status = "Detenido";
  public static volatile int Games, Hits;
  public static int GameMode = 0;        // 0 = Ranked, 1 = Play (partida normal con jefe)
  public static int Strategy = 0;        // 0 = juega por si mismo, 1 = usa el patron aprendido de Ranked
  public static string RecordDir = "";   // si no esta vacio, graba cada partida (para estudiar el patron)
  public static string PatternDir = "";  // carpeta con las partidas grabadas de las que se aprende el patron
  public static double Fps;
  public static bool WantPreview = true;
  public static double ChaseW = 0.6;     // agresividad: cuanto persigue al enemigo
  public static double Margin = 28;      // margen de seguridad al esquivar (px)
  public static readonly object PrevLock = new object();
  public static Bitmap Preview;
  public static Action<string> Logger;
  // Registro tambien en un archivo junto al .exe (registro.txt; al pasar de 2 MB se guarda como
  // registro-anterior.txt). Se queda en tu PC: sirve para ver despues que hizo el bot.
  public static string LogFile;
  static readonly object logLock = new object();
  static void Log(string s) {
    string line = DateTime.Now.ToString("HH:mm:ss") + "  " + s;
    if (Logger != null) Logger(line);
    WriteLogFile(line);
  }
  public static void WriteLogFile(string line) {
    if (string.IsNullOrEmpty(LogFile)) return;
    lock (logLock) {
      try {
        var fi = new System.IO.FileInfo(LogFile);
        if (fi.Exists && fi.Length > 2 * 1024 * 1024) {
          string old = System.IO.Path.Combine(fi.DirectoryName, "registro-anterior.txt");
          if (System.IO.File.Exists(old)) System.IO.File.Delete(old);
          System.IO.File.Move(LogFile, old);
        }
        System.IO.File.AppendAllText(LogFile, DateTime.Now.ToString("yyyy-MM-dd ") + line + Environment.NewLine);
      } catch { }
    }
  }
  public static bool GameWindowExists() { return FindGame() != IntPtr.Zero; }
  static IntPtr FindGame() {
    foreach (var p in System.Diagnostics.Process.GetProcessesByName("crosvm"))
      if (p.MainWindowTitle.StartsWith("Space Shooter")) return p.MainWindowHandle;
    return IntPtr.Zero;
  }

  // Copia reducida de la pantalla para la vista en vivo del panel (con marcas opcionales)
  static void MakePreview(Bitmap src, Action<Graphics> annotate) {
    Bitmap pv = new Bitmap(W / 2, H / 2);
    using (Graphics g = Graphics.FromImage(pv)) {
      g.DrawImage(src, 0, 0, W / 2, H / 2);
      if (annotate != null) { g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias; g.ScaleTransform(0.5f, 0.5f); annotate(g); }
    }
    lock (PrevLock) { if (Preview != null) Preview.Dispose(); Preview = pv; }
  }

  static IntPtr hwnd;
  // Entrada en SEGUNDO PLANO: mensajes directos a la ventana interna del emulador (CROSVM_1).
  // No mueve tu raton ni usa tu teclado, y el juego no necesita estar en primer plano.
  [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr p, IntPtr a, string c, string t);
  static IntPtr Target() {
    IntPtr c = FindWindowEx(hwnd, IntPtr.Zero, "CROSVM_1", null);
    return c != IntPtr.Zero ? c : hwnd;
  }
  static void Click(int wx, int wy) { Click(wx, wy, 70); }
  // holdMs: algunos botones del juego (RANKEDS) solo responden a un toque algo mas largo
  // Hay un banner de anuncio fijo arriba (fondo claro) o el marcador del juego (moneda amarilla)
  // => la franja superior es publicidad: NUNCA se pulsa ahi (abriria la pagina del anunciante)
  static bool TopBannerZone() {
    if (px == null) return true;
    int light = 0, n = 0;
    for (int x = PX0; x < PX1; x += 6) { n++; int r, g, b; Rgb(x, 60, out r, out g, out b); if (r + g + b > 450) light++; }
    int cr, cg, cb; Rgb(118, 133, out cr, out cg, out cb);
    bool coin = cr > 200 && cg > 140 && cb < 90;
    return light * 5 > n * 2 || coin;
  }
  // Banner que llega a la mitad izquierda de la franja superior (claro o de color, no el juego oscuro)
  static bool LeftBanner() {
    if (px == null) return true;
    int lit = 0, n = 0;
    // cuenta: gris/blanco no negro (banner gris como el de Bre-B) o cualquier color claro. El fondo del
    // juego es morado oscuro y un video negro tampoco cuenta
    for (int x = PX0; x < 340; x += 6) for (int y = 50; y <= 90; y += 20) {
      n++; int r, g, b; Rgb(x, y, out r, out g, out b);
      int mx = Math.Max(r, Math.Max(g, b)), mn = Math.Min(r, Math.Min(g, b)), lum = (r + g + b) / 3;
      if ((mx - mn < 25 && lum > 35) || lum > 120) lit++;
    }
    return lit * 4 > n;
  }
  // El juego se ve justo debajo de la franja superior (fondo espacial morado/azul, no un video negro)
  static bool GameBelow() {
    if (px == null) return true;
    int sp = 0, n = 0;
    for (int x = PX0; x < PX1; x += 6) for (int y = 135; y <= 175; y += 20) {
      n++; int r, g, b; Rgb(x, y, out r, out g, out b);
      if (b >= g + 12 && b >= r + 8) sp++;   // morado muy oscuro (7,2,24) tambien cuenta; el negro no
    }
    return sp * 5 > n * 2;
  }
  // Banner de verdad: tira de anuncio de ~70 px arriba con un borde horizontal recto de lado a lado
  // (y~100-116) donde empieza el juego. Un anuncio a pantalla completa no tiene ese corte.
  // Moneda amarilla del marcador del menu justo debajo del banner
  static bool CoinHud() {
    if (px == null) return false;
    int cr, cg, cb; Rgb(118, 133, out cr, out cg, out cb);
    return cr > 200 && cg > 140 && cb < 90;
  }
  // RANKEDS: rankedPressT = toque pendiente de resultado; rankedLeft = tras el toque se salio del menu (anuncio);
  // rankedAdT = cuando empezo ese anuncio; menuSinceT = desde cuando se ve el menu sin interrupcion
  static DateTime rankedPressT = DateTime.MinValue, rankedRestartT = DateTime.MinValue, rankedAdT = DateTime.MinValue, menuSinceT = DateTime.MinValue;
  static int rankedBounces = 0, rankedPt = 0, rankedNoResp = 0;
  static bool rankedLeft = false;
  // Anuncio que ha salido al pulsar RANKEDS y aun no ha dado la recompensa (no se cierra hasta que acabe)
  static bool RankedAdPending() { return rankedPressT != DateTime.MinValue && rankedLeft && (DateTime.Now - rankedAdT).TotalMinutes < 6; }
  static DateTime lowSpaceT = DateTime.MinValue; static bool spaceAdLogged = false;
  static bool BannerEdge() {
    if (px == null) return true;
    for (int y0 = 98; y0 <= 118; y0 += 2) {
      int edge = 0, n = 0;
      for (int x = PX0 + 4; x < PX1 - 4; x += 4) {
        n++; int r1, g1, b1, r2, g2, b2;
        Rgb(x, y0 - 4, out r1, out g1, out b1); Rgb(x, y0 + 4, out r2, out g2, out b2);
        if (Math.Abs(r1 - r2) + Math.Abs(g1 - g2) + Math.Abs(b1 - b2) > 50) edge++;
      }
      if (edge * 10 > n * 7) return true;
    }
    return false;
  }
  static void Click(int wx, int wy, int holdMs) { Click(wx, wy, holdMs, false); }
  static void Click(int wx, int wy, int holdMs, bool force) {
    if (!force && wy < 120 && TopBannerZone()) { Log(string.Format("Clic en ({0},{1}) bloqueado: ahí arriba hay un banner de anuncio", wx, wy)); return; }
    // Si tienes el boton del raton pulsado sobre el juego, el emulador mezclaria tu toque con el del bot
    // y se quedaria con un dedo "puesto": se espera a que sueltes (hasta 3 s)
    for (int i = 0; i < 100 && UserMouseOnGame(); i++) Thread.Sleep(30);
    if (UserMouseOnGame()) return;
    IntPtr t = Target(); RECT a, b; GetWindowRect(hwnd, out a); GetWindowRect(t, out b);
    int cx = a.L + wx - b.L, cy = a.T + wy - b.T;
    IntPtr lp = (IntPtr)((cy << 16) | (cx & 0xFFFF));
    inClick = true; lastLp = lp;
    try {
      PostMessage(t, 0x0200, IntPtr.Zero, lp);            // WM_MOUSEMOVE
      Thread.Sleep(30);
      PostMessage(t, 0x0201, (IntPtr)1, lp);              // WM_LBUTTONDOWN
      for (int i = 0; i < holdMs / 30; i++) { Thread.Sleep(30); PostMessage(t, 0x0200, (IntPtr)1, lp); }
    } finally {
      PostMessage(t, 0x0202, IntPtr.Zero, lp);            // WM_LBUTTONUP: siempre, pase lo que pase
      inClick = false;
    }
  }

  // ---------- Raton del juego que se queda "agarrado" ----------
  // Un WM_LBUTTONDOWN hace que el emulador capture el raton hasta su WM_LBUTTONUP. Si el UP se pierde
  // (bot cerrado o actualizado a mitad de un toque, o un toque tuyo mezclado con el del bot), el juego
  // se queda con el raton capturado y tus clics dejan de funcionar. Se vigila y se suelta.
  [StructLayout(LayoutKind.Sequential)] struct GUITHREADINFO {
    public int cbSize, flags; public IntPtr hwndActive, hwndFocus, hwndCapture, hwndMenuOwner, hwndMoveSize, hwndCaret; public RECT rcCaret;
  }
  [DllImport("user32.dll")] static extern bool GetGUIThreadInfo(uint tid, ref GUITHREADINFO g);
  [DllImport("user32.dll")] static extern bool IsChild(IntPtr parent, IntPtr h);
  [DllImport("user32.dll")] static extern bool IsWindow(IntPtr h);
  [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(POINT p);
  [DllImport("user32.dll")] static extern bool GetCursorPos(out POINT p);
  [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }
  static volatile bool inClick;
  static IntPtr lastLp = IntPtr.Zero;
  static int captureN = 0; static DateTime captureLogT = DateTime.MinValue;
  static IntPtr GameWindow() {
    if (hwnd != IntPtr.Zero && IsWindow(hwnd)) return hwnd;
    try { return FindGame(); } catch { return IntPtr.Zero; }
  }
  // Boton fisico izquierdo o derecho (si tienes los botones intercambiados, el "izquierdo" es el fisico derecho)
  static bool UserButtonDown() { return ((GetAsyncKeyState(0x01) | GetAsyncKeyState(0x02)) & 0x8000) != 0; }
  static bool IsGameWindow(IntPtr top, IntPtr h) { return h != IntPtr.Zero && (h == top || IsChild(top, h)); }
  // Tu boton izquierdo pulsado con el cursor encima del juego
  static bool UserMouseOnGame() {
    if (!UserButtonDown()) return false;
    POINT p; if (!GetCursorPos(out p)) return false;
    return IsGameWindow(hwnd, WindowFromPoint(p));
  }
  // Suelta todo lo que el bot pudo dejar pulsado: boton del raton, captura del raton y teclas
  public static void ReleaseInput() {
    try {
      IntPtr top = GameWindow(); if (top == IntPtr.Zero) return;
      IntPtr c = FindWindowEx(top, IntPtr.Zero, "CROSVM_1", null); if (c == IntPtr.Zero) c = top;
      PostMessage(c, 0x0202, IntPtr.Zero, lastLp);            // WM_LBUTTONUP
      PostMessage(c, 0x001F, IntPtr.Zero, IntPtr.Zero);       // WM_CANCELMODE: suelta la captura del raton
      if (c != top) PostMessage(top, 0x001F, IntPtr.Zero, IntPtr.Zero);
      foreach (ushort sc in new ushort[] { SC_W, SC_A, SC_S, SC_D, 0x01 }) {
        held[sc] = false;
        PostMessage(c, 0x0101u, (IntPtr)Vk(sc), (IntPtr)(1 | ((long)sc << 16) | (3L << 30)));   // WM_KEYUP
      }
    } catch { }
  }
  // Llamar ~1 vez por segundo. Si el juego tiene el raton capturado sin que nadie pulse (ni tu ni el bot)
  // en 2 comprobaciones seguidas, lo suelta. Devuelve true si lo ha soltado.
  public static bool FixStuckMouse() {
    try {
      IntPtr top = GameWindow(); if (top == IntPtr.Zero || inClick) { captureN = 0; return false; }
      uint pid; uint tid = GetWindowThreadProcessId(top, out pid); if (tid == 0) return false;
      var gi = new GUITHREADINFO(); gi.cbSize = Marshal.SizeOf(typeof(GUITHREADINFO));
      if (!GetGUIThreadInfo(tid, ref gi)) return false;
      bool stuck = IsGameWindow(top, gi.hwndCapture) && !UserButtonDown();
      if (!stuck) { captureN = 0; return false; }
      if (++captureN < 2) return false;
      captureN = 0;
      ReleaseInput();
      if ((DateTime.Now - captureLogT).TotalSeconds > 60) { captureLogT = DateTime.Now; Log("El juego se había quedado con el ratón capturado (tus clics no funcionaban): lo suelto."); }
      return true;
    } catch { return false; }
  }

  const ushort SC_W = 0x11, SC_A = 0x1E, SC_S = 0x1F, SC_D = 0x20;
  static bool[] held = new bool[256];
  static int Vk(ushort sc) { return sc == SC_W ? 0x57 : sc == SC_A ? 0x41 : sc == SC_S ? 0x53 : sc == SC_D ? 0x44 : sc == 0x01 ? 0x1B : 0; }

  static void Key(ushort sc, bool down) {
    if (held[sc] == down) return;
    held[sc] = down;
    long lp = 1 | ((long)sc << 16) | (down ? 0 : (3L << 30));
    PostMessage(Target(), down ? 0x0100u : 0x0101u, (IntPtr)Vk(sc), (IntPtr)lp);   // WM_KEYDOWN / WM_KEYUP
  }
  // Reenvia el estado de las 4 teclas: si un mensaje se perdio en segundo plano, el juego podria
  // creer que hay una tecla pulsada (o soltada) que no lo esta y la nave no responderia.
  static DateTime lastResend = DateTime.MinValue;
  static void ResendKeys() {
    if ((DateTime.Now - lastResend).TotalMilliseconds < 150) return;
    lastResend = DateTime.Now;
    IntPtr t = Target();
    foreach (ushort sc in new ushort[] { SC_W, SC_A, SC_S, SC_D }) {
      bool down = held[sc];
      long lp = 1 | ((long)sc << 16) | (down ? (1L << 30) : (3L << 30));
      PostMessage(t, down ? 0x0100u : 0x0101u, (IntPtr)Vk(sc), (IntPtr)lp);
    }
  }
  static void ReleaseAll() { Key(SC_W, false); Key(SC_A, false); Key(SC_S, false); Key(SC_D, false); }
  static DateTime lastCaptureCheck = DateTime.MinValue;

  // Zona de juego dentro de la ventana (coordenadas de ventana)
  const int PX0 = 66, PX1 = 618, PY0 = 40, PY1 = 1025;
  const int CELL = 10;
  const int SHIP_MIN_Y = 560, SHIP_MAX_Y = 985, HOME_Y = 890;
  static double ownBulletSpeed = 900;   // px/s de nuestras balas (se recalibra en partida)
  static System.Collections.Generic.List<double[]> banList = new System.Collections.Generic.List<double[]>();
  static double lockX = -1, lockY = -1, lockTime = 0;
  static int adSeenX = -100, adSeenY = -100;
  static System.Collections.Generic.List<double> rawV = new System.Collections.Generic.List<double>();
  static System.Collections.Generic.List<double> rawVy = new System.Collections.Generic.List<double>();
  static string RawVText() { return Pct(rawV) + " | vertical " + Pct(rawVy); }
  static string Pct(System.Collections.Generic.List<double> src) { var l = new System.Collections.Generic.List<double>(src); l.Sort(); if (l.Count == 0) return "-"; return string.Format("{0:0}/{1:0}/{2:0} (n={3})", l[l.Count / 4], l[l.Count / 2], l[l.Count * 3 / 4], l.Count); }
  static System.Collections.Generic.List<double> rawLat = new System.Collections.Generic.List<double>();
  static double latPos; static bool latWait;
  static string LatText() { var l = new System.Collections.Generic.List<double>(rawLat); l.Sort(); if (l.Count == 0) return "-"; return string.Format("{0:0.00}/{1:0.00}/{2:0.00}s (n={3})", l[l.Count / 4], l[l.Count / 2], l[l.Count * 3 / 4], l.Count); }
  static int prevDirX, prevDirY;
  // Grabador / impactos
  static bool phaseArmed; static int phaseNum; static double phaseStart, lastRecT, lastHitT = -9;
  static long hitSaveAt; static bool hitLast; static double hitPrevX, hitPrevY, hitQuietUntil; static System.IO.StreamWriter rec;
  // Patron: filas [fase, t, tipo(0 bala / 1 enemigo), x, y, vx, vy, r]
  static System.Collections.Generic.List<double[]> pattern;
  static void OpenRecording() {
    if (RecordDir == null || RecordDir.Length == 0) return;
    try {
      if (rec != null) { rec.Close(); rec = null; }
      System.IO.Directory.CreateDirectory(RecordDir);
      string rf = System.IO.Path.Combine(RecordDir, "partida_" + DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss") + ".csv");
      rec = new System.IO.StreamWriter(rf, false, System.Text.Encoding.UTF8); rec.AutoFlush = true;
      rec.WriteLine("fase,t,tipo,x,y,vx,vy,r");
      Log("Grabando en " + System.IO.Path.GetFileName(rf));
    } catch (Exception ex) { Log("No se pudo crear la grabación: " + ex.Message); rec = null; }
  }
  // Estrategia: 0 = por si mismo, 1 = automatica (usa el patron solo si las misiones grabadas se repiten),
  // 2 = patron siempre (usa lo que coincide entre misiones aunque el parecido sea bajo)
  static void LoadPattern() {
    pattern = null;
    if (Strategy == 0 || GameMode != 0) return;
    try {
      double sim; int n;
      Log("Analizando las misiones Ranked grabadas para ver si el patrón se repite...");
      var pat = PatternLearner.Learn(PatternDir, Strategy == 2, out sim, out n);
      if (n < 2) { Log("Patrón: hacen falta al menos 2 misiones grabadas (hay " + n + "). Juego por mí mismo mientras grabo."); return; }
      string pct = (sim * 100).ToString("0");
      if (pat == null) { Log("Patrón: las " + n + " misiones grabadas coinciden un " + pct + " % (hace falta " + (PatternLearner.MinSimilarity * 100).ToString("0") + " %). Ranked no repite las oleadas: juego por mí mismo."); return; }
      pattern = pat; Log("Patrón aprendido de " + n + " misiones (" + pct + " % de parecido): " + pat.Count + " puntos que se repiten en todas.");
    } catch (Exception ex) { Log("No se pudo analizar el patrón: " + ex.Message); }
  }
  static double prevTX = -9999, prevTY = -9999;
  static long lastVidSig = 0, rewSig = 0; static DateTime rewSince = DateTime.Now, skipT = DateTime.MinValue, rewProgSince = DateTime.Now; static int rewProg = -1;
  static System.Diagnostics.Stopwatch clk = System.Diagnostics.Stopwatch.StartNew();
  static System.Collections.Generic.List<string> traces = new System.Collections.Generic.List<string>();
  static System.Text.StringBuilder trSb = new System.Text.StringBuilder(); static double trPos0, trLast; static int trK;
  static int segKx, segKy; static double segX0 = -1, segY0 = -1, segTx0, segTy0, segPressX, segPressY;
  static void CalibAxis(ref int segK, ref double p0, ref double t0, ref double tPress, int k, double pos, double tn, bool ok, ref double vel, bool lat) {
    if (k != segK || !ok) {
      // cierra el tramo anterior
      if (segK != 0 && p0 >= 0 && tn - t0 >= 0.2) {
        double v = (pos - p0) * segK / (tn - t0);
        if (lat) { if (rawV.Count > 40) rawV.RemoveAt(0); rawV.Add(v); } else { if (rawVy.Count > 40) rawVy.RemoveAt(0); rawVy.Add(v); }
        if (v > 120 && v < 700) {
          // La nave va a ~215 px/s, o ~420 con algun premio: mediana de las ultimas 5 medidas (se adapta rapido)
          var rec = lat ? recX : recY; if (rec.Count >= 5) rec.RemoveAt(0); rec.Add(v);
          var srt = new System.Collections.Generic.List<double>(rec); srt.Sort();
          vel = Math.Max(195, Math.Min(235, srt[srt.Count / 2]));   // medido con trazas: ~210 px/s constante
        }
      }
      segK = ok ? k : 0; tPress = tn; p0 = -1;
      if (lat) { latPos = pos; latWait = segK != 0; }   // medir cuanto tarda en empezar a moverse
      return;
    }
    if (lat && latWait && k != 0 && (pos - latPos) * k >= 4) {
      latWait = false;
      if (rawLat.Count > 60) rawLat.RemoveAt(0); rawLat.Add(tn - tPress);
    }
    if (lat && latWait && tn - tPress > 0.6) latWait = false;
    if (lat && k != 0 && traces.Count < 6) { if (trK != k || tn - tPress < trLast) { if (trSb.Length > 0 && trLast > 0.45) traces.Add(trSb.ToString()); trSb.Length = 0; trPos0 = pos; trK = k; } trLast = tn - tPress; if (trSb.Length < 900) trSb.AppendFormat("{0:0.00}:{1:0} ", tn - tPress, (pos - trPos0) * k); }
    if (k != 0 && p0 < 0 && tn - tPress >= 0.1) { p0 = pos; t0 = tn; }   // empieza a medir tras la latencia
  }
  static bool wasBoss = false; static double bossOn = 0, bossOff = 0;
  static DateTime lastSeenT = DateTime.Now, shipFoundT = DateTime.MinValue;
  static System.Collections.Generic.List<double> recX = new System.Collections.Generic.List<double>(), recY = new System.Collections.Generic.List<double>();
  static double shipVx = 210, shipVy = 210, lastSx, lastSy; static int lastKx, lastKy;
  const double LATENCY = 0.10;   // medido: ~0,1 s de inercia al cambiar de direccion     // s entre ver la pantalla y que la nave empiece a moverse
  const double SHIP_SPEED = 115; // px/s de la nave con WASD (medido ~140; margen por la latencia)

  static int W, H, stride;
  static byte[] px;

  static void Rgb(int x, int y, out int r, out int g, out int b) {
    int i = y * stride + x * 4; b = px[i]; g = px[i + 1]; r = px[i + 2];
  }
  static bool IsPlayer(int r, int g, int b) { return b > 150 && g > 90 && b > r + 50; }
  static bool IsBullet(int r, int g, int b) {
    return (r > 200 && g > 120 && b < 110) || (r > 220 && g > 60 && b < 80);  // amarillas y bolas de fuego naranjas
  }
  static bool IsEnemy(int r, int g, int b) {
    int mx = Math.Max(r, Math.Max(g, b)), mn = Math.Min(r, Math.Min(g, b));
    if (mn > 235) return false;                          // blanco puro: destello / nucleo de explosion
    if (mn > 105 && mx - mn < 45) return true;          // enemigos grises/plateados (tambien los cazas pequenos, mas oscuros)
    // Fuego (amarillo palido, crema, naranja): explosiones e impactos, no naves.
    // Estricto para no confundir el gris tenido de rojo del fondo con fuego.
    if (r > 200 && g > 110 && r >= g && g > b + 45) return false;
    // Otros enemigos de color vivo (rojos, verdes...): brillantes y que no sean el morado del fondo
    return r + g + b > 360 && !(b > r && b > g + 40);
  }

  // Zonas que no son juego: textos del HUD y el banner de anuncio de arriba
  static int TopY = PY0;   // se recalcula cada fotograma segun haya banner o no
  static bool Hud(int x, int y) {
    if (y < TopY) return true;
    if (x > 270 && x < 415 && y > 125 && y < 175) return true;   // reloj "F1 01:58" (y el sol de detras)
    if (x > 295 && x < 395 && y > 200 && y < 240) return true;   // marcador
    if (x > 60 && x < 275 && y > 200 && y < 252) return true;    // "Puntaje: N" (practicas)
    if (x > 495 && x < 590 && y > 288 && y < 325) return true;   // caja "AUDIO: ON"
    return false;
  }
  static void DetectBanner() {
    // Banner de anuncio: franja clara que ocupa casi todo el ancho en la parte superior
    int light = 0, n = 0;
    for (int x = PX0; x < PX1; x += 6) {
      n++; int r, g, b; Rgb(x, 60, out r, out g, out b);
      if (r + g + b > 450) light++;
    }
    TopY = light * 2 > n ? 115 : PY0;
  }
  // Partida de verdad = fondo espacial morado oscuro. Medido en capturas reales: en partida siempre
  // >= 42 % (tambien con jefes y explosiones); en los anuncios que atascaban el juego <= 39 %
  // (video musical con su pantalla final, War Robots 13 %). Ver SpaceAd() en el bucle principal.
  static int SpaceScore() {
    int sp = 0, n = 0;
    for (int y = 150; y < Math.Min(1000, H - 4); y += 16) for (int x = 70; x < Math.Min(616, W - 4); x += 16) {
      int r, g, b; Rgb(x, y, out r, out g, out b); n++;
      int lum = (r + g + b) / 3;
      if ((b >= g + 20 && b >= r + 5 && lum < 120) || lum < 14) sp++;
    }
    return n > 0 ? sp * 100 / n : 100;
  }
  // Movimiento en pantalla: firma gruesa de luminosidad comparada con la de hace ~1 s.
  // Sirve para saber si un anuncio sigue en video (se mueve) o ya esta en su pantalla final (quieta).
  static int[] motionSig; static DateTime motionSigT = DateTime.MinValue, lastMotionT = DateTime.Now;
  static void TrackMotion() {
    if ((DateTime.Now - motionSigT).TotalMilliseconds < 700) return;
    var s = new System.Collections.Generic.List<int>();
    for (int y = 120; y < H - 30; y += 34) for (int x = PX0; x < PX1; x += 28) s.Add(Lum(x, y));
    if (motionSig != null && motionSig.Length == s.Count) {
      int diff = 0; for (int i = 0; i < s.Count; i++) if (Math.Abs(s[i] - motionSig[i]) > 18) diff++;
      if (diff * 100 > s.Count * 2) lastMotionT = DateTime.Now;
    }
    motionSig = s.ToArray(); motionSigT = DateTime.Now;
  }
  static double StillSeconds() { return (DateTime.Now - lastMotionT).TotalSeconds; }
  static bool White(int x, int y) { int r, g, b; Rgb(x, y, out r, out g, out b); return r > 210 && g > 210 && b > 210; }
  static bool Cyan(int x, int y) { int r, g, b; Rgb(x, y, out r, out g, out b); return r < 60 && g > 180 && b > 200; }
  static bool Black(int x, int y) { int r, g, b; Rgb(x, y, out r, out g, out b); return r < 40 && g < 40 && b < 40; }

  static bool GameOverPanel() {
    // Panel negro de SCORE con dos circulos cian arriba (sale con o sin el boton "Ver anuncio")
    return Cyan(237, 427) && Cyan(448, 427) && Black(250, 600) && Black(440, 600) && Black(250, 470);
  }

  // Panel de misión ("OPERACION RANKED", "FASE 1 COMPLETADA"...): recuadro oscuro con una linea
  // horizontal brillante (cian o dorada) en y~265 y borde lateral claro. El bot no pulsa nada aqui.
  static bool MissionPanel() {
    for (int x = 130; x <= 560; x += 43) {
      int r, g, b, r2, g2, b2;
      Rgb(x, 265, out r, out g, out b); Rgb(x, 267, out r2, out g2, out b2);
      if (Math.Max(r, Math.Max(g, b)) < 110 || r2 + g2 + b2 > 150) return false;
    }
    int rr, gg, bb; Rgb(106, 400, out rr, out gg, out bb);
    return Math.Max(rr, Math.Max(gg, bb)) > 80;
  }

  static bool Red(int x, int y) { int r, g, b; Rgb(x, y, out r, out g, out b); return r > 160 && g < 70 && b < 60; }
  static bool Orange(int x, int y) { int r, g, b; Rgb(x, y, out r, out g, out b); return r > 150 && r > g + 40 && r > b + 50; }
  static int panelSeenN = 0, panelTries = 0;
  // Boton rojo RANKEDS realmente visible (no tapado por un anuncio)
  static bool RankedsVisible() {
    int r, g, b;
    Rgb(255, 262, out r, out g, out b); if (!(r > 110 && g < 70 && b < 50)) return false;
    Rgb(300, 250, out r, out g, out b); if (!(r > 60 && g < 40 && b < 30)) return false;
    Rgb(345, 318, out r, out g, out b); if (!(r > 200 && g > 50 && g < 150 && b < 100)) return false;
    return true;
  }
  static bool BrightGreen(int x, int y) { int r, g, b; Rgb(x, y, out r, out g, out b); return g > 220 && r < 60 && b < 100; }
  // Menú principal: flechas verdes a los lados y boton PLAY rojo
  static bool MainMenu() { return BrightGreen(150, 480) && BrightGreen(540, 480) && Red(250, 833); }
  // Mapa de niveles (modo practica): lineas blancas que unen las casillas 1-2 y 2-3
  static bool Line(int x, int y) { int r, g, b; Rgb(x, y, out r, out g, out b); return r > 220 && g > 210 && b > 200; }
  // Mapa de niveles: lineas blancas entre casillas Y fondo azul (antes un video claro de anuncio pasaba por mapa)
  static bool BlueBg(int x, int y) { int r, g, b; Rgb(x, y, out r, out g, out b); return b > 90 && b > r + 70 && b > g + 50; }
  static bool LevelMap() { return Line(315, 267) && Line(440, 340) && BlueBg(90, 700) && BlueBg(150, 850); }
  // Casillas: centro y punto interior izquierdo (rojo = bloqueada, azul = desbloqueada)
  static readonly int[,] Tiles = { {193,265,128,265}, {438,265,373,265}, {438,418,373,418},
                                   {250,541,185,541}, {467,627,402,627}, {470,793,405,793} };
  // Casilla desbloqueada = tiene borde azul. Las bloqueadas son rojas (parpadean) o negras,
  // y entrar en una bloqueada abre un anuncio para desbloquearla.
  static bool BlueTile(int i) {
    int cx = Tiles[i, 0], cy = Tiles[i, 1], n = 0;
    for (int y = cy - 32; y <= cy + 32; y += 2) for (int x = cx - 72; x <= cx + 72; x += 3) {
      if (x < 0 || x >= W || y < 0 || y >= H) continue;
      int r, g, b; Rgb(x, y, out r, out g, out b);
      if (b > 150 && r < 60 && g < 90) n++;
    }
    return n >= 15;
  }
  static int BestLevel() {
    for (int i = Tiles.GetLength(0) - 1; i >= 0; i--) if (BlueTile(i)) return i;
    return 0;
  }

  static bool LightNeutral(int x, int y) {
    int r, g, b; Rgb(x, y, out r, out g, out b);
    return r > 185 && g > 185 && b > 185 && Math.Abs(r - g) < 15 && Math.Abs(g - b) < 15;
  }
  // Pastilla "▶|" de los anuncios jugables (arriba a la izquierda): simbolo blanco sobre gris oscuro
  static bool SkipPill() {
    int bright = 0, mid = 0;
    for (int y = 78; y <= 92; y++) for (int x = 96; x <= 112; x++) if (Lum(x, y) > 200) bright++;
    for (int x = 90; x <= 220; x += 4) { int l = Lum(x, 72); if (l > 25 && l < 140) mid++; }
    return bright >= 10 && bright <= 120 && mid >= 18;
  }
  // Circulo pequeno de "saltar" (▶| blanco sobre disco gris translucido) arriba a la izquierda, como en el
  // anuncio jugable de War Robots: tras pulsarlo sale la X. Devuelve el centro del icono.
  static bool SkipCircle(out int ox, out int oy) {
    ox = oy = 0;
    for (int cy = 58; cy <= 136; cy += 2) for (int cx = 78; cx <= 176; cx += 2) {
      if (Lum(cx, cy) < 215) continue;
      // icono blanco compacto (cabe en 18x18)
      int w = 0; long sx = 0, sy = 0;
      for (int y = cy - 9; y <= cy + 9; y++) for (int x = cx - 9; x <= cx + 9; x++)
        if (WhiteN(x, y)) { w++; sx += x; sy += y; }
      if (w < 18 || w > 130) continue;
      int mx = (int)(sx / w), my = (int)(sy / w);
      if (!PlayBarShape(mx, my)) continue;
      // En la esquina superior izquierda la forma ▶| basta: el circulo puede ser casi transparente y
      // quedar encima del logo del anuncio (Gossip Harbor), asi que no se exige un disco gris uniforme
      if (mx < 200 && my < 140) { ox = mx; oy = my; return true; }
      // anillo alrededor: sin blanco, gris neutro y uniforme (el disco)
      int ringW = 0, ringOk = 0, nr = 0, lmin = 999, lmax = 0;
      for (int a = 0; a < 24; a++) {
        double t = a * Math.PI / 12;
        foreach (int rad in new[] { 13, 16 }) {
          int x = mx + (int)Math.Round(rad * Math.Cos(t)), y = my + (int)Math.Round(rad * Math.Sin(t));
          if (x < 0 || y < 0 || x >= W || y >= H) continue;
          nr++; int r, g, b; Rgb(x, y, out r, out g, out b);
          int hi = Math.Max(r, Math.Max(g, b)), lo = Math.Min(r, Math.Min(g, b)), l = (r + g + b) / 3;
          if (l > 200) ringW++;
          if (hi - lo < 45 && l > 30 && l < 180) { ringOk++; lmin = Math.Min(lmin, l); lmax = Math.Max(lmax, l); }
        }
      }
      if (nr < 40 || ringW > 1 || ringOk * 10 < nr * 9 || lmax - lmin > 60) continue;
      // fuera del disco (radio 30) el fondo es distinto: no es una barra gris continua
      int same = 0, no = 0;
      for (int a = 0; a < 12; a++) {
        double t = a * Math.PI / 6;
        int x = mx + (int)Math.Round(30 * Math.Cos(t)), y = my + (int)Math.Round(30 * Math.Sin(t));
        if (x < 0 || y < 0 || x >= W || y >= H) continue;
        no++; int l = Lum(x, y); if (l >= lmin - 8 && l <= lmax + 8) same++;
      }
      if (no > 0 && same * 4 > no * 3) continue;
      ox = mx; oy = my; return true;
    }
    return false;
  }
  // Forma "▶|": por columnas, un triangulo (alto a la izquierda que se estrecha), un hueco y una barra alta.
  // Las letras ("Ad 1 of 2") no tienen ese dibujo.
  static bool PlayBarShape(int mx, int my) {
    int[] c = new int[25];
    for (int i = 0; i < 25; i++) for (int y = my - 11; y <= my + 11; y++) if (WhiteN(mx - 12 + i, y)) c[i]++;
    // nada blanco en los bordes de la caja (icono aislado)
    if (c[0] > 0 || c[24] > 0) return false;
    for (int x = mx - 12; x <= mx + 12; x++) if (WhiteN(x, my - 12) || WhiteN(x, my + 12)) return false;
    // tramos de columnas con blanco
    var segs = new System.Collections.Generic.List<int[]>();
    for (int i = 0; i < 25; i++) {
      if (c[i] == 0) continue;
      if (segs.Count > 0 && segs[segs.Count - 1][1] == i - 1) segs[segs.Count - 1][1] = i;
      else segs.Add(new[] { i, i });
    }
    // fuera ruido: tramos de una sola columna con 1 pixel (brillos del fondo o del logo)
    segs.RemoveAll(sg => sg[0] == sg[1] && c[sg[0]] <= 1);
    if (segs.Count != 2) return false;
    int t0 = segs[0][0], t1 = segs[0][1], b0 = segs[1][0], b1 = segs[1][1];
    int tw = t1 - t0 + 1, bw = b1 - b0 + 1, gap = b0 - t1 - 1;
    if (tw < 4 || tw > 13 || bw < 1 || bw > 5 || gap < 1 || gap > 5) return false;
    int baseH = Math.Max(c[t0], c[t0 + 1]);
    if (baseH < 6) return false;
    if (c[t1] * 2 > baseH) return false;                                   // punta estrecha
    for (int i = b0; i <= b1; i++) if (c[i] * 10 < baseH * 6) return false;   // barra alta
    return true;
  }
  static bool WhiteN(int x, int y) {
    if (x < 0 || y < 0 || x >= W || y >= H) return false;
    int r, g, b; Rgb(x, y, out r, out g, out b);
    return r > 205 && g > 205 && b > 205 && Math.Abs(r - b) < 30;
  }
  // ---- Seguridad en anuncios: nunca abrir el navegador ----
  // Un clic en un anuncio puede abrir la web del anunciante. Antes de cada clic en un anuncio se cuenta cuantos
  // procesos de navegador hay; si tras el clic aparecen mas (o el navegador pasa al frente), ese sitio queda
  // prohibido para siempre y se dejan de hacer clics en anuncios durante 10 min (solo Esc o reiniciar el juego).
  static readonly string[] Browsers = { "chrome", "msedge", "opera", "opera_gx", "brave", "firefox", "vivaldi", "launcher" };
  // Huella de las ventanas visibles del navegador (identificador + titulo). Si un clic abre una pestana
  // o una ventana nueva, la huella cambia (la pestana nueva cambia el titulo). No se cuentan procesos:
  // Firefox y Chrome crean y cierran procesos solos y eso daba falsas alarmas.
  delegate bool EnumWinProc(IntPtr h, IntPtr l);
  [DllImport("user32.dll")] static extern bool EnumWindows(EnumWinProc cb, IntPtr l);
  [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, System.Text.StringBuilder s, int n);
  static string BrowserState() {
    var pids = new System.Collections.Generic.List<int>();
    foreach (var b in Browsers) { try { foreach (var p in System.Diagnostics.Process.GetProcessesByName(b)) pids.Add(p.Id); } catch { } }
    var sb = new System.Text.StringBuilder();
    if (pids.Count == 0) return "";
    EnumWindows((h, l) => {
      if (!IsWindowVisible(h)) return true;
      uint pid; GetWindowThreadProcessId(h, out pid);
      if (!pids.Contains((int)pid)) return true;
      var t = new System.Text.StringBuilder(300); GetWindowText(h, t, 300);
      if (t.Length > 0) sb.Append(h.ToInt64()).Append(":").Append(System.Text.RegularExpressions.Regex.Replace(t.ToString(), @"^\(\d+\)\s*", "")).Append("|");   // sin el contador "(14) " de avisos
      return true;
    }, IntPtr.Zero);
    return sb.ToString();
  }
  static bool ForegroundIsBrowser() {
    try {
      IntPtr fg = GetForegroundWindow(); if (fg == IntPtr.Zero) return false;
      uint pid; GetWindowThreadProcessId(fg, out pid);
      string name = System.Diagnostics.Process.GetProcessById((int)pid).ProcessName.ToLowerInvariant();
      foreach (var b in Browsers) if (name == b) return true;
    } catch { }
    return false;
  }
  [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
  static System.Collections.Generic.List<long[]> forbidden = new System.Collections.Generic.List<long[]>();   // x, y, hasta (ticks)
  static System.Collections.Generic.List<DateTime> adClickTimes = new System.Collections.Generic.List<DateTime>();
  static DateTime adClicksBlockedUntil = DateTime.MinValue;
  public static int BrowserOpens;
  // Zona neutra (gris/negro/blanco) alrededor del punto: las X y el boton de saltar estan sobre fondo neutro;
  // los botones de anuncio (INSTALL azul, "Abrir tienda"...) tienen color.
  static bool NeutralAround(int x, int y, int rad) {
    int col = 0, tot = 0;
    for (int dy = -rad; dy <= rad; dy += 3) for (int dx = -rad; dx <= rad; dx += 3) {
      int px2 = x + dx, py2 = y + dy; if (px2 < 0 || py2 < 0 || px2 >= W || py2 >= H) continue;
      int r, g, b; Rgb(px2, py2, out r, out g, out b); tot++;
      int mx = Math.Max(r, Math.Max(g, b)), mn = Math.Min(r, Math.Min(g, b));
      if (mx - mn > 55 && mx > 90) col++;
    }
    return tot > 0 && col * 4 < tot;
  }
  // Clic en un anuncio con todas las protecciones. Devuelve false si no se hizo.
  static bool AdClick(int x, int y, int hold, string what) { return AdClick(x, y, hold, what, true); }
  // checkColor=false solo para botones ya reconocidos por su forma exacta (▶| de saltar)
  static bool AdClick(int x, int y, int hold, string what, bool checkColor) {
    if (BrowserOpens >= 3) return false;   // ya abrio el navegador 3 veces: no se tocan mas anuncios en esta sesion
    if (DateTime.Now < adClicksBlockedUntil) return false;
    foreach (var f in forbidden) if (f[2] > DateTime.Now.Ticks && Math.Abs(f[0] - x) < 30 && Math.Abs(f[1] - y) < 30) return false;
    adClickTimes.RemoveAll(t => (DateTime.Now - t).TotalSeconds > 180);
    if (adClickTimes.Count >= 5) { Log("Demasiados clics en anuncios seguidos: paro de tocar 3 min."); adClicksBlockedUntil = DateTime.Now.AddMinutes(3); return false; }
    if (checkColor && !NeutralAround(x, y, 22)) { Log(string.Format("({0},{1}) parece un botón del anuncio (con color): no lo toco", x, y)); forbidden.Add(new long[] { x, y, DateTime.Now.AddMinutes(10).Ticks }); return false; }
    string before = BrowserState(); bool fgBefore = ForegroundIsBrowser();
    Log(string.Format("{0} en ({1},{2})", what, x, y));
    // force: la X o el boton ya se han reconocido; la franja de arriba no se bloquea aqui (la pastilla
    // blanca "Reward granted" hacia creer que habia un banner y la X nunca se pulsaba)
    // Solo en la esquina superior derecha y si la mitad izquierda de la franja NO es clara (un banner
    // de anuncio ocupa todo el ancho; la pastilla "Reward granted" solo la derecha)
    // Franja de arriba: solo se bloquea si es un BANNER, es decir, una tira de anuncio con el juego visible
    // justo debajo. En un anuncio de pantalla completa (barra gris "Ad 1 of 2", video) la X si se pulsa.
    bool force = true;
    if (y < 120 && BannerEdge() && (GameBelow() || CoinHud()) && (LeftBanner() || TopBannerZone())) { Log(string.Format("({0},{1}) está en el banner de arriba: no lo toco", x, y)); return false; }
    Click(x, y, hold, force); adClickTimes.Add(DateTime.Now);
    Thread.Sleep(1800);
    if (BrowserState() != before || (!fgBefore && ForegroundIsBrowser())) {
      BrowserOpens++; forbidden.Add(new long[] { x, y, DateTime.MaxValue.Ticks });
      adClicksBlockedUntil = DateTime.Now.AddMinutes(10);
      Log(string.Format("¡Ese clic abrió el navegador! ({0},{1}) queda prohibido y no toco anuncios en 10 min.", x, y));
    }
    return true;
  }
  // ---- Reinicio del juego (anuncio colgado que nunca termina) ----
  // Cierra la ventana del juego y lo vuelve a abrir con su acceso directo del menu Inicio
  // ("Google Play Games\Space Shooter*.lnk").
  public static int Restarts;
  static string FindShortcut() {
    foreach (var root in new[] { Environment.GetFolderPath(Environment.SpecialFolder.Programs), Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms) }) {
      try {
        foreach (var f in System.IO.Directory.GetFiles(root, "Space Shooter*.lnk", System.IO.SearchOption.AllDirectories)) return f;
      } catch { }
    }
    return null;
  }
  static bool RestartGame(string why) {
    string lnk = FindShortcut();
    if (lnk == null) { Log("No encuentro el acceso directo de Space Shooter para reiniciarlo (" + why + ")."); return false; }
    Restarts++;
    Log("Reinicio el juego: " + why);
    ReleaseAll(); ReleaseInput();
    PostMessage(hwnd, 0x0010, IntPtr.Zero, IntPtr.Zero);   // WM_CLOSE
    for (int i = 0; i < 40 && FindGame() != IntPtr.Zero && !StopReq; i++) Thread.Sleep(500);
    Thread.Sleep(3000);
    try { System.Diagnostics.Process.Start(lnk); } catch (Exception ex) { Log("No se pudo abrir el juego: " + ex.Message); return false; }
    IntPtr nh = IntPtr.Zero;
    for (int i = 0; i < 120 && nh == IntPtr.Zero && !StopReq; i++) { Thread.Sleep(1000); nh = FindGame(); }
    if (nh == IntPtr.Zero) { Log("El juego no ha vuelto a abrirse."); return false; }
    hwnd = nh;
    for (int i = 0; i < 25 && !StopReq; i++) Thread.Sleep(1000);   // carga del juego
    RECT r2; GetWindowRect(hwnd, out r2);
    if (r2.R - r2.L != W || r2.B - r2.T != H) Log("Aviso: el juego ha vuelto con otro tamaño de ventana.");
    Log("Juego reabierto.");
    return true;
  }
  // Barra de progreso del anuncio obligatorio: cuantos pixeles amarillos hay (sube si avanza)
  static int RewardedProgress() {
    int r, g, b, n = 0;
    for (int x = 66; x < 620; x += 2) { Rgb(x, 44, out r, out g, out b); if (r > 230 && g > 160 && g < 220 && b < 90) n++; }
    return n;
  }
  // Boton de saltar anuncio: pestana gris (~190,190,190) con dos triangulos blancos "▶▶" dentro.
  // Se busca en toda la pantalla: zona gris uniforme de 50-160 px con un icono blanco en el centro.
  static bool SkipTab(out int ox, out int oy) {
    const int st = 4; int cw = W / st + 1, ch = H / st + 1;
    var grey = new bool[cw, ch]; var seen = new bool[cw, ch];
    for (int y = 40; y < H - 4; y += st) for (int x = PX0; x < W - 4; x += st) {
      int r, g, b; Rgb(x, y, out r, out g, out b);
      grey[x / st, y / st] = r > 172 && r < 208 && Math.Abs(r - g) < 8 && Math.Abs(g - b) < 9;
    }
    var stack = new System.Collections.Generic.Stack<int>();
    for (int gx = 0; gx < cw; gx++) for (int gy = 0; gy < ch; gy++) {
      if (!grey[gx, gy] || seen[gx, gy]) continue;
      int minX = gx, maxX = gx, minY = gy, maxY = gy, n = 0;
      stack.Push(gx * 10000 + gy); seen[gx, gy] = true;
      while (stack.Count > 0) {
        int v = stack.Pop(), cx = v / 10000, cy = v % 10000; n++;
        if (cx < minX) minX = cx; if (cx > maxX) maxX = cx; if (cy < minY) minY = cy; if (cy > maxY) maxY = cy;
        for (int dx = -1; dx <= 1; dx++) for (int dy = -1; dy <= 1; dy++) {
          int nx = cx + dx, ny = cy + dy;
          if (nx < 0 || ny < 0 || nx >= cw || ny >= ch || seen[nx, ny] || !grey[nx, ny]) continue;
          seen[nx, ny] = true; stack.Push(nx * 10000 + ny);
        }
      }
      int bw = (maxX - minX + 1) * st, bh = (maxY - minY + 1) * st;
      if (bw < 50 || bw > 170 || bh < 50 || bh > 170) continue;
      if (n * st * st < bw * bh * 0.55) continue;   // tiene que ser una zona gris casi solida
      // icono blanco dentro, en el centro
      int x0 = minX * st, y0 = minY * st, white = 0, tot = 0;
      for (int y = y0 + bh / 4; y < y0 + bh * 3 / 4; y += 2) for (int x = x0 + bw / 4; x < x0 + bw * 3 / 4; x += 2) {
        tot++; if (Lum(x, y) > 238) white++;
      }
      if (tot > 0 && white > tot * 0.08 && white < tot * 0.55) { ox = x0 + bw / 2; oy = y0 + bh / 2; return true; }
    }
    ox = oy = 0; return false;
  }
  // Anuncio obligatorio "Ad 1 of 2" (el que da la fase 2): franja gris oscura arriba con la barra de progreso
  // amarilla/gris en y=44. Ahi NO se intenta saltar (Esc o tocar el video lo pausan y se queda atascado).
  static bool RewardedAd() {
    int r, g, b, yel = 0, grey = 0;
    for (int x = 72; x < 616; x += 8) { Rgb(x, 44, out r, out g, out b); if (r > 230 && g > 160 && g < 220 && b < 90) yel++; else if (r > 160 && r < 210 && Math.Abs(r - g) < 12 && Math.Abs(g - b) < 12) grey++; }
    Rgb(300, 70, out r, out g, out b); bool strip = r > 30 && r < 70 && Math.Abs(r - b) < 15;
    return strip && yel + grey > 55;
  }
  // Boton "play" de un video de anuncio en pausa (triangulo blanco abajo a la izquierda del video)
  static bool PlayButton(out int ox, out int oy) {
    for (int cy = 690; cy <= 770; cy += 2) {
      int white = 0, dark = 0;
      for (int y = cy - 18; y <= cy + 18; y += 2) for (int x = 78; x <= 108; x += 2) { int l = Lum(x, y); if (l > 220) white++; else if (l < 60) dark++; }
      // triangulo: aprox. la mitad blanco, resto oscuro; y a los lados (fuera) oscuro
      int side = 0; for (int y = cy - 18; y <= cy + 18; y += 4) { if (Lum(120, y) < 70) side++; if (Lum(70, y) < 90) side++; }
      bool tip = Lum(102, cy) > 200 && Lum(81, cy - 12) > 200 && Lum(81, cy + 12) > 200 && Lum(104, cy - 15) < 90 && Lum(104, cy + 15) < 90 && Lum(72, cy) < 90;
      if (tip && white >= 60 && white <= 200 && dark >= 60 && side >= 14) { ox = 92; oy = cy; return true; }
    }
    ox = oy = 0; return false;
  }
  static int Lum(int x, int y) { int r, g, b; Rgb(x, y, out r, out g, out b); return (r + g + b) / 3; }
  static bool Dark(int x, int y) { int r, g, b; Rgb(x, y, out r, out g, out b); return r + g + b < 200; }
  // Boton de cerrar anuncio: circulo claro con una X oscura, en la franja superior
  static bool GreyDisc(int x, int y) {
    int r, g, b; Rgb(x, y, out r, out g, out b);
    return r > 70 && r < 160 && Math.Abs(r - g) < 15 && Math.Abs(g - b) < 15;
  }
  static bool FindAdClose(out int ox, out int oy) { return FindAdClose(out ox, out oy, true); }
  static bool FindAdClose(out int ox, out int oy, bool generic) {
    // Banner pequeno arriba (claro en y=60, juego oscuro en y=140): su icono no es un "cerrar"
    int dark = 0, n = 0;
    for (int x = PX0; x < PX1; x += 6) { n++; if (Dark(x, 140)) dark++; }
    DetectBanner();
    if (TopY > PY0 && dark * 2 > n) { ox = oy = 0; return false; }
    // Solo en las esquinas superiores (asi nunca pulsa dentro del contenido del anuncio)
    for (int y = 45; y < 112; y++) for (int x = 76; x < W - 14; x++) {
      if (x > 190 && x < W - 95) continue;
      int arms = 0;
      // Estilo 1: X oscura sobre circulo claro
      if (Dark(x, y) && LightNeutral(x - 11, y) && LightNeutral(x + 11, y) && LightNeutral(x, y - 11) && LightNeutral(x, y + 11)) {
        if (Dark(x - 4, y - 4)) arms++; if (Dark(x + 4, y + 4)) arms++;
        if (Dark(x + 4, y - 4)) arms++; if (Dark(x - 4, y + 4)) arms++;
      }
      // Estilo 2: X blanca sobre circulo gris
      else if (LightNeutral(x, y) && GreyDisc(x - 11, y) && GreyDisc(x + 11, y) && GreyDisc(x, y - 11) && GreyDisc(x, y + 11)) {
        if (LightNeutral(x - 4, y - 4)) arms++; if (LightNeutral(x + 4, y + 4)) arms++;
        if (LightNeutral(x + 4, y - 4)) arms++; if (LightNeutral(x - 4, y + 4)) arms++;
      }
      if (arms >= 3) { ox = x; oy = y; return true; }
    }
    if (!generic) { ox = oy = 0; return false; }
    // Estilo 3 (generico): cualquier "X" con contraste, sin importar el fondo. Las diagonales
    // del aspa son de un tono y los puntos en cruz (arriba/abajo/lados) del contrario.
    for (int y = 45; y < 150; y++) for (int x = 74; x < W - 10; x++) {
      if (x > 200 && x < W - 110) continue;
      int c = Lum(x, y);
      int d = (Lum(x - 4, y - 4) + Lum(x + 4, y + 4) + Lum(x + 4, y - 4) + Lum(x - 4, y + 4)
             + Lum(x - 6, y - 6) + Lum(x + 6, y + 6) + Lum(x + 6, y - 6) + Lum(x - 6, y + 6)) / 8;
      int o = (Lum(x - 6, y) + Lum(x + 6, y) + Lum(x, y - 6) + Lum(x, y + 6)) / 4;
      int dmin = Math.Min(Math.Min(Lum(x - 4, y - 4), Lum(x + 4, y + 4)), Math.Min(Lum(x + 4, y - 4), Lum(x - 4, y + 4)));
      int dmax = Math.Max(Math.Max(Lum(x - 4, y - 4), Lum(x + 4, y + 4)), Math.Max(Lum(x + 4, y - 4), Lum(x - 4, y + 4)));
      // aspa clara sobre fondo oscuro (o al reves), con las 4 diagonales parecidas al centro
      bool light = c > 170 && dmin > 150 && o < c - 90 && d > o + 80;
      bool darkX = c < 90 && dmax < 110 && o > c + 90 && o > d + 80;
      if (light || darkX) { ox = x; oy = y; return true; }
    }
    ox = oy = 0; return false;
  }
  // Video de anuncio en pausa: triangulo blanco de "play" abajo a la izquierda
  static bool PausedVideo() { return White(66, 756) && White(70, 756) && Dark(80, 756) && Dark(68, 745); }

  // Agrupa celdas vecinas de una rejilla en objetos: x, y, vx, vy, radio, tipo
  static void Blobs(float[,] grid, int gw, int gh, double minMass, int maxCells, int type, double defVy,
                    System.Collections.Generic.List<double[]> outList) {
    bool[,] seen = new bool[gw, gh];
    var stack = new System.Collections.Generic.Stack<int>();
    for (int gx = 0; gx < gw; gx++) for (int gy = 0; gy < gh; gy++) {
      if (grid[gx, gy] < 1 || seen[gx, gy]) continue;
      double mass = 0, mx = 0, my = 0; int cells = 0, minX = gx, maxX = gx, minY = gy, maxY = gy;
      stack.Push(gx * 10000 + gy); seen[gx, gy] = true;
      while (stack.Count > 0) {
        int v = stack.Pop(); int cx = v / 10000, cy = v % 10000;
        float m = grid[cx, cy]; mass += m; mx += m * (cx * CELL + 5); my += m * (cy * CELL + 5); cells++;
        minX = Math.Min(minX, cx); maxX = Math.Max(maxX, cx); minY = Math.Min(minY, cy); maxY = Math.Max(maxY, cy);
        for (int ox = -1; ox <= 1; ox++) for (int oy = -1; oy <= 1; oy++) {
          int nx = cx + ox, ny = cy + oy;
          if (nx < 0 || ny < 0 || nx >= gw || ny >= gh || seen[nx, ny] || grid[nx, ny] < 1) continue;
          seen[nx, ny] = true; stack.Push(nx * 10000 + ny);
        }
      }
      if (cells > maxCells && type == 0) {
        // Masa de fuego grande: explosiones. Si se mueve hacia abajo es que hay un enemigo
        // dentro (un caza en picado al que estamos dando). Se guarda con su tamano real (tipo 3).
        double rad3 = Math.Max(maxX - minX + 1, maxY - minY + 1) * CELL / 2.0;
        outList.Add(new double[] { mx / mass, my / mass, 0, 0, Math.Min(rad3, 70), 3, rad3, (maxX - minX + 1) * CELL / 2.0, (maxY - minY + 1) * CELL / 2.0, 0 });
        continue;
      }
      if (cells > maxCells || mass < minMass) continue;
      double radius = Math.Max(maxX - minX + 1, maxY - minY + 1) * CELL / 2.0;
      double minHalf = Math.Min(maxX - minX + 1, maxY - minY + 1) * CELL / 2.0;   // medio lado corto (las balas son alargadas)
      outList.Add(new double[] { mx / mass, my / mass, 0, defVy, radius, type, minHalf, (maxX - minX + 1) * CELL / 2.0, (maxY - minY + 1) * CELL / 2.0, 0 });   // ... medio ancho, medio alto, edad
    }
  }

  // Busca la nave: mancha azul de 20-75 px de ancho y alto (excluye balas propias y la estrella)
  static bool FindShip(bool tracking, ref double sx, ref double sy) {
    int x0 = PX0, x1 = PX1, y0 = SHIP_MIN_Y - 160, y1 = PY1;
    int[] col = new int[W];
    for (int y = y0; y < y1; y += 2) for (int x = x0; x < x1; x += 2) {
      int r, g, b; Rgb(x, y, out r, out g, out b);
      if (IsPlayer(r, g, b)) col[x]++;
    }
    double bestD = double.MaxValue, bx = 0, by = 0; bool found = false;
    double nearD = double.MaxValue, nx = 0, ny = 0;
    int xx = x0;
    while (xx < x1) {
      if (col[xx] == 0) { xx += 2; continue; }
      int s = xx, e = xx, gap = 0;
      while (xx < x1 && gap <= 8) { if (col[xx] > 0) { e = xx; gap = 0; } else gap += 2; xx += 2; }
      int width = e - s + 2;
      // el disparo doble mide ~20 px: no es la nave. (Sin limite superior: si la estrella o un dardo
      // comparten columnas con la nave, el grupo se ensancha y antes se descartaba la nave entera;
      // el filtro de ancho de cada trozo, mas abajo, ya separa la nave)
      if (width < 28) continue;
      // Trozos verticales dentro de esas columnas (separa nave, balas propias y estrella)
      int top = -1, bot = -1, gapY = 0, cMinX = 99999, cMaxX = -1; long ay = 0, axs = 0, n = 0;
      for (int y = y0; y <= y1; y += 2) {
        int c = 0; long rowX = 0;
        if (y < y1) for (int x = s; x <= e; x += 2) { int r, g, b; Rgb(x, y, out r, out g, out b); if (IsPlayer(r, g, b)) { c++; rowX += x; if (x < cMinX) cMinX = x; if (x > cMaxX) cMaxX = x; } }
        if (c > 0) { if (top < 0) top = y; bot = y; gapY = 0; ay += (long)y * c; axs += rowX; n += c; continue; }
        if (top < 0) continue;
        gapY += 2;
        if (gapY <= 10 && y < y1) continue;
        // cerrar trozo
        int height = bot - top + 2;
        double cy = n > 0 ? (double)ay / n : 0;
        // La nave mide ~44 px de ancho: una bala azul alargada (10 px) nunca pasa por nave
        int cw = cMaxX - cMinX + 2;
        int maxSz = tracking ? 125 : 80;   // con escudo la nave es una burbuja azul mas grande
        bool ok = n >= 12 && height >= 26 && height <= maxSz && cw >= 30 && cw <= maxSz && bot < PY1 - 6 && top > y0 && cy >= SHIP_MIN_Y - 10;
        if (ok) {
          double cx = (double)axs / n;   // centro real de los pixeles de este trozo
          double d = tracking ? Math.Abs(cx - sx) + Math.Abs(cy - sy) : -cy;  // sin seguimiento: la mas baja
          if (d < bestD) { bestD = d; bx = cx; by = cy; found = true; }
          double dn = Math.Abs(cx - sx) + Math.Abs(cy - sy);
          if (dn < nearD) { nearD = dn; nx = cx; ny = cy; }
        }
        top = -1; bot = -1; gapY = 0; ay = 0; axs = 0; n = 0; cMinX = 99999; cMaxX = -1;
      }
    }
    if (!found) return false;
    if (tracking && bestD > 70) {
      // Re-enganche: la nave puede haberse alejado de la estima (parpadeo, estrella encima);
      // aceptar el trozo valido mas cercano a menos de 160 px en vez de seguir a ciegas
      if (nearD > 160) return false;
      sx = nx; sy = ny; return true;
    }
    sx = bx; sy = by; return true;
  }

  public static void Run(int seconds, string debugDir, bool auto, bool oneGame) {
    SetProcessDPIAware();
    hwnd = FindGame();
    if (hwnd == IntPtr.Zero) { Log("No encuentro la ventana del juego. Abre Space Shooter en Google Play Games."); Status = "Juego no encontrado"; return; }
    if (debugDir != null && debugDir.Length > 0) System.IO.Directory.CreateDirectory(debugDir);

    // Con el juego minimizado no se puede capturar: esperar a que lo restaures
    while (IsIconic(hwnd) && !StopReq) { Status = "Juego minimizado: restáuralo (puede quedar detrás de otras ventanas)"; Thread.Sleep(500); }
    if (StopReq) return;
    RECT rc; GetWindowRect(hwnd, out rc);
    W = rc.R - rc.L; H = rc.B - rc.T;
    Bitmap bmp = new Bitmap(W, H, PixelFormat.Format32bppArgb);
    Graphics gr = Graphics.FromImage(bmp);
    int gw = W / CELL + 1, gh = H / CELL + 1;
    float[,] bullet = new float[gw, gh];
    float[,] enemy = new float[gw, gh];
    float[,] star = new float[gw, gh];
    float[,] still = new float[gw, gh];
    bool[,] boom = new bool[gw, gh];
    banList.Clear(); lockX = -1; lockTime = 0;
    DateTime lastFrameT = DateTime.Now;

    double sx = W / 2.0, sy = HOME_Y; bool haveShip = false; int lost = 0;
    bool paused = false, wasOver = false, wasPanel = false; int games = 0, panelN = 0, playedFrames = 0, snapN = 0;
    DateTime lastSnap = DateTime.MinValue;
    Bitmap[] ring = new Bitmap[30]; int ringPos = 0;
    var prevBullets = new System.Collections.Generic.List<double[]>(); double prevTime = 0;
    bool f8Was = false, sizeWarned = false;
    double frozenX = -1, frozenY = -1; DateTime frozenSince = DateTime.Now;
    int unknownN = 0; DateTime lastUnknownSave = DateTime.MinValue;
    DateTime lastKnown = DateTime.Now, lastAdClick = DateTime.MinValue, mapSeen = DateTime.MinValue, lastPlayClick = DateTime.MinValue;
    DateTime lastRestartT = DateTime.MinValue;
    int playTries = 0, fallbackN = 0; DateTime lastMoved = DateTime.Now, lastOwnShot = DateTime.Now, probeT = DateTime.Now;
    int xLastX = -100, xLastY = -100; DateTime xLastT = DateTime.MinValue, lastPanelT = DateTime.MinValue, shipT = DateTime.Now;
    var xBans = new System.Collections.Generic.List<long[]>();   // X falsas recordadas: x, y, hasta (ticks)
    DateTime start = DateTime.Now, lastLog = DateTime.Now; int frames = 0, lastFrames = 0;
    Log("Bot activo. F8 = pausa, F9 = parar.");
    Hits = 0; phaseNum = 0; phaseStart = clk.Elapsed.TotalSeconds;
    if (Strategy == 1) LoadPattern(); else pattern = null;
    OpenRecording();

    DateTime lastPrev = DateTime.MinValue;

    while (true) {
      if (StopReq || (GetAsyncKeyState(0x78) & 0x8000) != 0) break;   // boton Parar o F9
      bool f8 = (GetAsyncKeyState(0x77) & 0x8000) != 0;          // F8: cambia al pulsar
      if (f8 && !f8Was) PauseReq = !PauseReq;
      f8Was = f8;
      if (PauseReq != paused) { paused = PauseReq; ReleaseAll(); if (paused) ReleaseInput(); Log(paused ? "Pausado" : "Reanudado"); lastKnown = DateTime.Now; haveShip = false; }
      if ((DateTime.Now - lastCaptureCheck).TotalMilliseconds >= 1000) { lastCaptureCheck = DateTime.Now; FixStuckMouse(); }
      if (seconds > 0 && (DateTime.Now - start).TotalSeconds > seconds) { Log("Tiempo límite alcanzado."); break; }
      if (paused) { Status = "Pausado"; Thread.Sleep(50); continue; }
      if (IsIconic(hwnd)) { ReleaseAll(); lastKnown = DateTime.Now; haveShip = false; Status = "Juego minimizado: restáuralo (puede quedar detrás de otras ventanas)"; Thread.Sleep(500); continue; }
      if (GetWindowRect(hwnd, out rc) && (rc.R - rc.L != W || rc.B - rc.T != H)) {
        if (!sizeWarned) Log("La ventana del juego ha cambiado de tamaño (" + (rc.R - rc.L) + "x" + (rc.B - rc.T) + "). Vuelve a ponerla a " + W + "x" + H + " o reinicia el bot.");
        sizeWarned = true;
        Status = "Ventana con otro tamaño"; ReleaseAll(); lastKnown = DateTime.Now; haveShip = false; Thread.Sleep(1000); continue;
      }

      if (sizeWarned) { sizeWarned = false; Log("La ventana del juego vuelve a tener su tamaño."); }
      IntPtr hdc = gr.GetHdc(); PrintWindow(hwnd, hdc, 2); gr.ReleaseHdc(hdc);
      BitmapData bd = bmp.LockBits(new Rectangle(0, 0, W, H), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
      stride = bd.Stride;
      if (px == null || px.Length != stride * H) px = new byte[stride * H];
      Marshal.Copy(bd.Scan0, px, 0, px.Length);
      bmp.UnlockBits(bd);
      frames++;
      if ((DateTime.Now - lastLog).TotalSeconds >= 1) {   // fps reales del ultimo segundo
        Fps = (frames - lastFrames) / (DateTime.Now - lastLog).TotalSeconds; lastFrames = frames; lastLog = DateTime.Now;
      }
      TrackMotion();
      // Menu visto sin interrupcion y respuesta al toque de RANKEDS (se sale del menu = empieza su anuncio)
      if (MainMenu()) { if (menuSinceT == DateTime.MinValue) menuSinceT = DateTime.Now; }
      else {
        menuSinceT = DateTime.MinValue;
        if (rankedPressT != DateTime.MinValue && !rankedLeft) {
          rankedLeft = true; rankedAdT = DateTime.Now; rankedNoResp = 0;
          Log("RANKEDS respondió: sale su anuncio. No lo cierro hasta que termine (si no, no da la misión).");
        }
      }
      bool prevDue = WantPreview && (DateTime.Now - lastPrev).TotalMilliseconds > 120;
      if (prevDue) { lastPrev = DateTime.Now; MakePreview(bmp, null); }   // imagen sin marcas (menus, paneles...)

      // Panel de misión (se mira ANTES que el fin de partida para no pulsar nunca en él):
      // no pulsar nada (ni Esc, que podria elegir "Salir"). Decide el usuario.
      if (MissionPanel()) {
        ReleaseAll(); haveShip = false;
        if (rankedPressT != DateTime.MinValue) {
          Log("RANKEDS funcionó: panel de la misión.");
          rankedPressT = DateTime.MinValue; rankedLeft = false;
        }
        rankedBounces = 0; rankedNoResp = 0;
        // Ranked (modo offline por oleadas): en Automatico se sigue la mision sola.
        //  - "FASE N COMPLETADA" -> boton naranja de arriba "JUGAR FASE N+1" (nunca "SALIR", que es el azul de abajo)
        //  - "PUNTUACION FINAL"  -> boton naranja de abajo "VOLVER AL MENU"
        bool btnNext = Orange(440, 437) && !Orange(440, 490);
        bool btnMenu = Orange(440, 490) && Orange(250, 490) && !Orange(440, 437);
        if (auto && !oneGame && (btnNext || btnMenu)) {
          if (panelSeenN++ >= 2) {   // el panel tiene que verse quieto en 3 capturas seguidas
            // El boton naranja de abajo es DESPEGAR (inicio de mision) o VOLVER AL MENU (final): misma posicion
            Log(btnNext ? "Ranked: fase completada -> JUGAR SIGUIENTE FASE" : "Ranked: botón naranja (DESPEGAR / VOLVER AL MENÚ)");
            // Si el toque no surte efecto, variar el punto dentro del boton y la duracion del toque
            int[] xs = { 343, 300, 390, 343, 260, 420 }; int[] holds = { 200, 400, 120, 700, 300, 250 };
            int k2 = panelTries % xs.Length; panelTries++;
            int by2 = btnNext ? (panelTries % 2 == 0 ? 440 : 432) : (panelTries % 2 == 0 ? 492 : 486);
            if (panelTries > 1) Log(string.Format("  (intento {0}: toque en {1},{2} de {3} ms)", panelTries, xs[k2], by2, holds[k2]));
            if (panelTries > 1) ReleaseInput();   // el toque anterior no surtio efecto: el juego podria tener un dedo "puesto"
            Click(xs[k2], by2, holds[k2]); panelSeenN = 0;
            // Reloj de fase para el grabador: la fase empieza en la primera captura de juego tras este boton
            phaseArmed = true; phaseNum = btnNext ? phaseNum + 1 : 1;
            if (!btnNext && panelTries == 1) OpenRecording();   // DESPEGAR / VOLVER AL MENU: cada mision en su propio archivo
            Thread.Sleep(2500);
          } else Thread.Sleep(400);
          lastKnown = DateTime.Now; lastPanelT = DateTime.Now; continue;
        }
        panelSeenN = 0; panelTries = 0;
        Status = "Panel de misión: pulsa tú";
        if (!wasPanel) {
          Log("Panel de misión: espero a que pulses tú (no toco nada).");
          if (debugDir != null && debugDir.Length > 0) bmp.Save(System.IO.Path.Combine(debugDir, "panel" + (++panelN) + ".png"), ImageFormat.Png);
          if (oneGame && playedFrames > 300) break;
        }
        wasPanel = true; lastKnown = DateTime.Now; lastPanelT = DateTime.Now; Thread.Sleep(200); continue;
      }
      wasPanel = false; panelTries = 0;

      if (GameOverPanel()) {
        ReleaseAll(); haveShip = false; Status = "Fin de partida";
        if (!wasOver) {
          games++; Games = games;
          Log(string.Format("Fin de partida #{0}. (vel. nave {1:0}/{2:0} px/s, medidas p25/p50/p75 {4}, balas propias {3:0} px/s, retraso tecla->movimiento {5})", games, shipVx, shipVy, ownBulletSpeed, RawVText(), LatText()));
          if (debugDir != null && debugDir.Length > 0) {   // guardar los últimos fotogramas antes de morir
            for (int i = 0; i < ring.Length; i++) {
              Bitmap f = ring[(ringPos + i) % ring.Length];
              if (f != null) f.Save(System.IO.Path.Combine(debugDir, "death" + games + "_" + i.ToString("00") + ".png"), ImageFormat.Png);
            }
          }
        }
        bool firstOver = !wasOver; wasOver = true;
        if (oneGame) break;   // -OneGame: parar al terminar la partida, sin pulsar nada
        // OK (nunca "Ver anuncio"): solo con el panel visto en dos capturas seguidas (ya quieto)
        if (auto && !firstOver) { Click(343, 681); Thread.Sleep(1500); }
        else if (auto) Thread.Sleep(800);
        else Thread.Sleep(200);
        lastKnown = DateTime.Now; continue;
      }
      wasOver = false;

      // Menus: se comprueban antes que la nave (el regalo azul del menu parece una nave)
      bool inMenu = MainMenu(), inMap = !inMenu && LevelMap();
      if (inMenu || inMap) {
        ReleaseAll(); haveShip = false; Status = inMenu ? "Menú principal" : "Mapa de niveles";
        // Por decision del usuario el bot NUNCA pulsa ¡PLAY! ni elige niveles: en el menu y en el mapa
        // espera a que tu empieces la partida (por ejemplo una mision Ranked) y entonces juega.
        // Automatico: siempre Ranked (boton RANKEDS del menu), nunca ¡PLAY!
        // Un anuncio grande puede tapar la mitad de arriba del menu (encima de RANKEDS): entonces NO se
        // pulsa RANKEDS (caeria en el anuncio y abriria la web del anunciante). Se busca su X o se espera.
        if (auto && GameMode == 0 && inMenu && !RankedsVisible()) {
          int mx, my;
          Status = "Menú tapado por un anuncio: espero su X";
          if ((DateTime.Now - lastAdClick).TotalSeconds > 4 && FindAdClose(out mx, out my)) {
            AdClick(mx, my, 70, "Anuncio encima del menú -> X"); lastAdClick = DateTime.Now;
          } else Thread.Sleep(400);
          lastKnown = DateTime.Now; continue;
        }
        // Modo Play (partida normal): ¡PLAY! y luego el nivel mas alto desbloqueado del mapa
        if (auto && GameMode == 1 && (inMenu || inMap)) {
          if (inMenu) {
            if ((DateTime.Now - lastPlayClick).TotalSeconds < 12) playTries++; else playTries = 0;
            if (playTries >= 3) { Status = "Menú: ¡PLAY! no responde, espero"; Thread.Sleep(8000); playTries = 0; }
            else { Log("Menú -> ¡PLAY!"); Click(343, 833, 150); lastPlayClick = DateTime.Now; Thread.Sleep(2500); }
          } else if ((DateTime.Now - mapSeen).TotalSeconds > 2.5) { mapSeen = DateTime.Now; Thread.Sleep(600); }
          else {
            mapSeen = DateTime.MinValue; int lv = BestLevel();
            Log("Mapa -> nivel " + (lv + 1)); Click(Tiles[lv, 0], Tiles[lv, 1], 150);
            phaseArmed = true; phaseNum = 0; Thread.Sleep(2500);
          }
          lastKnown = DateTime.Now; continue;
        }
        if (auto && inMenu) {
          // Al acabar el anuncio de RANKEDS el juego ensena el menu ~2 s y LUEGO el panel de la mision.
          // Antes se miraba en ese instante y se contaba como "rebote": con 2 se reiniciaba el juego y se
          // esperaban 10 min sin hacer nada. Ahora solo se decide con el menu quieto 4 s seguidos.
          if ((DateTime.Now - menuSinceT).TotalSeconds < 4) { Status = "Menú principal"; Thread.Sleep(200); lastKnown = DateTime.Now; continue; }
          // Toque sin respuesta: RANKEDS solo reacciona cuando el juego ya tiene cargado su anuncio con
          // recompensa (comprobado: ni un clic real del raton lo abre mientras tanto). No es un fallo del
          // clic ni un rebote: se vuelve a tocar cada 20 s, sin reiniciar nada.
          if (rankedPressT != DateTime.MinValue && !rankedLeft && (DateTime.Now - rankedPressT).TotalSeconds > 8) {
            rankedNoResp++; rankedPressT = DateTime.MinValue;
            if (rankedNoResp == 1 || rankedNoResp % 15 == 0)
              Log("RANKEDS aún no responde: el juego no tiene su anuncio cargado. Lo vuelvo a tocar cada 20 s.");
          }
          // Rebote de verdad: hubo anuncio y se volvio al menu sin panel de mision (el anuncio no dio la recompensa)
          if (rankedPressT != DateTime.MinValue && rankedLeft) {
            rankedBounces++; rankedPressT = DateTime.MinValue; rankedLeft = false;
            Log(string.Format("RANKEDS volvió al menú sin empezar la misión ({0}): el anuncio no dio la recompensa. Lo intento otra vez.", rankedBounces));
            // Reiniciar el juego solo si pasa muchas veces seguidas, y como mucho una vez cada 20 min
            if (rankedBounces >= 4 && (DateTime.Now - rankedRestartT).TotalMinutes >= 20) {
              rankedBounces = 0; rankedRestartT = DateTime.Now;
              if (RestartGame("RANKEDS vuelve al menú una y otra vez")) { lastKnown = DateTime.Now; haveShip = false; lastAdClick = DateTime.Now; menuSinceT = DateTime.MinValue; continue; }
            }
          }
          double waitS = rankedNoResp > 0 ? 20 : (rankedBounces > 0 ? 10 : 2);
          if (rankedPressT == DateTime.MinValue && (DateTime.Now - lastPlayClick).TotalSeconds >= waitS) {
            // en la mitad del boton, sobre las letras, variando un poco el punto en cada intento
            int[][] pts = { new[] { 343, 280 }, new[] { 330, 278 }, new[] { 358, 282 }, new[] { 343, 274 } };
            var pt = pts[rankedPt++ % pts.Length];
            if (rankedNoResp == 0) Log("Menú -> RANKEDS");
            Click(pt[0], pt[1], 300); lastPlayClick = DateTime.Now; rankedPressT = DateTime.Now; rankedLeft = false;
            Thread.Sleep(500);
          } else {
            Status = rankedNoResp > 0 ? string.Format("RANKEDS esperando a que el juego cargue su anuncio (intento {0})", rankedNoResp + 1) : "Menú: RANKEDS pulsado";
            Thread.Sleep(200);
          }
        }
        else { if (inMenu) Status = "Menú principal: empieza tú la partida"; Thread.Sleep(200); }
        lastKnown = DateTime.Now; continue;
      }

      // 1) Nave
      // Tras 3 capturas sin verla se busca sin seguimiento (la mas baja), en vez de esperar a perderla del todo
      if (FindShip(haveShip && lost < 3, ref sx, ref sy)) {
        if (!haveShip) {
          frozenSince = lastMoved = DateTime.Now; frozenX = sx; frozenY = sy; prevTX = prevTY = -9999; prevDirX = prevDirY = 0;
          // Gracia de 8 s solo si es una partida NUEVA (nave ausente >3 s). Si una "nave" falsa de un
          // anuncio aparece y desaparece, no se renueva la gracia (antes se quedaba atascado asi).
          // lastOwnShot NO se toca: solo lo actualizan disparos propios de verdad.
          if ((DateTime.Now - shipFoundT).TotalSeconds > 3) { shipT = probeT = DateTime.Now; }
        }   // nave recien encontrada
        haveShip = true; lost = 0; lastSeenT = DateTime.Now; shipFoundT = DateTime.Now;
      }
      else {
        // Nave no vista (parpadeo al recibir un golpe, solape con estrella o explosion):
        // estimar donde esta por las teclas que estamos pulsando, en vez de usar la posicion vieja
        double dl = Math.Min(0.05, (DateTime.Now - lastSeenT).TotalSeconds); lastSeenT = DateTime.Now;
        if (haveShip) {
          sx += ((held[SC_D] ? 1 : 0) - (held[SC_A] ? 1 : 0)) * shipVx * dl;
          sy += ((held[SC_S] ? 1 : 0) - (held[SC_W] ? 1 : 0)) * shipVy * dl;
          sx = Math.Max(PX0 + 22, Math.Min(PX1 - 22, sx)); sy = Math.Max(SHIP_MIN_Y, Math.Min(SHIP_MAX_Y, sy));
        }
        if (++lost > 15) haveShip = false;   // tolera parpadeos y solapes con la estrella
      }
      // "Nave" que no responde a las teclas durante 3 s = anuncio con algo azul que parece la nave.
      // Se trata como pantalla de anuncio; cada 15 s se vuelve a probar a jugar 3 s por si acaso.
      bool anyKey = held[SC_W] || held[SC_A] || held[SC_S] || held[SC_D];
      if (haveShip) {
        if (Math.Abs(sx - frozenX) > 3 || Math.Abs(sy - frozenY) > 3) { frozenX = sx; frozenY = sy; frozenSince = DateTime.Now; lastMoved = DateTime.Now; }
        // quieta porque no pulsamos o porque esta contra un borde: no es un anuncio
        else if ((!anyKey || sy > SHIP_MAX_Y - 45 || sx < PX0 + 50 || sx > PX1 - 50) && (DateTime.Now - frozenSince).TotalSeconds <= 3) frozenSince = DateTime.Now;
      }
      // o que no dispara: en partida la nave dispara sin parar (balas azules que suben)
      // 8 s de gracia al encontrar la nave: cuenta atras "3,2,1,Go"
      // Durante la "prueba" (6 s cada 24 s) se juega de verdad, sin sospechas: si es partida, se veran
      // los disparos propios y se saldra del modo anuncio (antes dos condiciones se turnaban y no salia nunca)
      bool inProbe = (DateTime.Now - probeT).TotalSeconds < 6;
      // Sin fondo espacial durante 5 s = no es la partida, aunque algo azul parezca la nave y se mueva
      // (anuncio jugable de War Robots, videos...). Antes el bot "jugaba" dentro del anuncio 10 min.
      bool spaceAd = false;
      if (haveShip) {
        int spc = SpaceScore();
        if (spc < 34) { if (lowSpaceT == DateTime.MinValue) lowSpaceT = DateTime.Now; }
        else if (spc >= 40) { lowSpaceT = DateTime.MinValue; spaceAdLogged = false; }
        spaceAd = lowSpaceT != DateTime.MinValue && (DateTime.Now - lowSpaceT).TotalSeconds > 5;
        if (spaceAd && !spaceAdLogged) { spaceAdLogged = true; Log("Esto no es la partida (no se ve el fondo espacial, " + spc + " %): es un anuncio."); }
      } else lowSpaceT = DateTime.MinValue;
      bool adSuspect = auto && haveShip && (spaceAd || (!inProbe && (DateTime.Now - shipT).TotalSeconds > 8 && ((DateTime.Now - frozenSince).TotalSeconds > 3 || ((DateTime.Now - lastOwnShot).TotalSeconds > 6 && (DateTime.Now - probeT).TotalSeconds > 6))));
      if (adSuspect && (DateTime.Now - probeT).TotalSeconds > 24) { probeT = DateTime.Now; frozenSince = DateTime.Now; }   // cada 24 s, 6 s de prueba
      if (!haveShip || adSuspect) {
        ReleaseAll(); Status = adSuspect ? "Anuncio (algo azul parece la nave)" : "Buscando la nave / anuncio";
        if (auto) {
          int ax = 0, ay = 0;
          if ((DateTime.Now - lastKnown).TotalSeconds > 8 && (DateTime.Now - lastUnknownSave).TotalSeconds > 15 && unknownN < 100
              && debugDir != null && debugDir.Length > 0) {
            unknownN++; lastUnknownSave = DateTime.Now;
            bmp.Save(System.IO.Path.Combine(debugDir, "unknown" + unknownN + ".png"), ImageFormat.Png);
            Log("Pantalla desconocida guardada: unknown" + unknownN + ".png");
          }
          // Anuncios: NO tocar el video (tocarlo lo pausa y se queda congelado). Esperar a que
          // aparezca la X o "Skip" en una esquina superior; pulsarla cuando se vea 2 veces seguidas.
          double unk = (DateTime.Now - lastKnown).TotalSeconds;
          // Cualquier pantalla desconocida mas de 10 min (anuncio sin salida): reiniciar el juego
          if (unk > 600 && (DateTime.Now - lastRestartT).TotalSeconds > 600) {
            lastRestartT = DateTime.Now;
            if (RestartGame("10 min en una pantalla que no reconozco")) { lastKnown = DateTime.Now; haveShip = false; continue; }
          }
          // Anuncio de RANKEDS: si se cierra o se salta antes de terminar, el juego no da la mision y vuelve
          // al menu (la X se ve desde el principio). Mientras el video se mueve no se toca nada; se cierra
          // cuando queda quieto 4 s (pantalla final), igual que cuando lo dejas acabar a mano.
          if (RankedAdPending() && StillSeconds() < 4) {
            Status = "Anuncio de RANKEDS: espero a que termine para que cuente";
            Thread.Sleep(15); continue;
          }
          // Primero el boton ▶| de saltar (anuncios jugables): si esta, va antes que cualquier "X", porque el
          // detector de X confunde letras del logo del anuncio con una X
          int skX, skY;
          if (unk > 4 && (DateTime.Now - lastAdClick).TotalSeconds > 6 && (DateTime.Now - skipT).TotalSeconds > 10 && SkipCircle(out skX, out skY)) {
            if (AdClick(skX, skY, 90, "Anuncio jugable -> saltar (▶|)", false)) lastAdClick = DateTime.Now;
            skipT = DateTime.Now; continue;
          }
          bool xFound = unk > 4 && (DateTime.Now - lastAdClick).TotalSeconds > 3 && FindAdClose(out ax, out ay);
          // Una "X" que ya pulsamos y sigue ahi no es una X (logo, dibujo, boton del anuncio): no se vuelve a tocar
          if (xFound) foreach (var bnx in xBans) if (bnx[2] > DateTime.Now.Ticks && Math.Abs(ax - bnx[0]) < 14 && Math.Abs(ay - bnx[1]) < 14) { xFound = false; break; }
          if (xFound) {
            if (Math.Abs(ax - adSeenX) < 8 && Math.Abs(ay - adSeenY) < 8) {
              if (Math.Abs(ax - xLastX) < 14 && Math.Abs(ay - xLastY) < 14 && (DateTime.Now - xLastT).TotalSeconds < 8) {
                xBans.Add(new long[] { ax, ay, DateTime.Now.AddMinutes(5).Ticks });   // prohibida 5 min
                Log(string.Format("({0},{1}) no cierra nada: no es una X, no la toco en 5 min", ax, ay));
              } else if (AdClick(ax, ay, 70, "Anuncio -> X")) {
                lastAdClick = DateTime.Now; xLastX = ax; xLastY = ay; xLastT = DateTime.Now;
              } else xBans.Add(new long[] { ax, ay, DateTime.Now.AddMinutes(1).Ticks });   // clic no permitido ahora: reintentar en 1 min
              adSeenX = adSeenY = -100;
            } else { adSeenX = ax; adSeenY = ay; Thread.Sleep(250); }
          }
          else if (unk > 4 && (adSeenX != -100 || adSeenY != -100)) { adSeenX = adSeenY = -100; }   // sin X ahora: olvidar la vista antes
          // Boton gris de saltar "▶▶": pulsarlo (despues sale la X). Durante 20 s no se toca nada mas.
          else if (unk > 2 && (DateTime.Now - lastAdClick).TotalSeconds > 2 && (DateTime.Now - skipT).TotalSeconds > 6 && SkipTab(out ax, out ay)) {
            if (AdClick(ax, ay, 120, "Anuncio -> botón saltar (▶▶)")) { lastAdClick = DateTime.Now; skipT = DateTime.Now; }
            else skipT = DateTime.Now;
          }
          // Pastilla "▶|" (saltar al final) arriba a la izquierda, SOLO si se ve de verdad
          // o circulo pequeno ▶| (War Robots): despues de pulsarlo sale la X
          else if (unk > 6 && (DateTime.Now - lastAdClick).TotalSeconds > 8 && (DateTime.Now - skipT).TotalSeconds > 12
                   && (SkipCircle(out ax, out ay) || (unk > 20 && SkipPill() && (ax = 104) > 0 && (ay = 85) > 0))) {
            if (AdClick(ax, ay, 90, "Anuncio jugable -> saltar (▶|)")) lastAdClick = DateTime.Now;
            skipT = DateTime.Now;
          }
          // Video de anuncio EN PAUSA (triangulo de play): darle a play para que termine y salga la X
          else if (unk > 4 && (DateTime.Now - lastAdClick).TotalSeconds > (RewardedAd() ? 4 : 8) && ((DateTime.Now - lastPanelT).TotalSeconds > 60 || RewardedAd())
                   && (PlayButton(out ax, out ay) || (PausedVideo() && (ax = 68) > 0 && (ay = 756) > 0))) {   // grande o pequeno (video vertical)
            if (AdClick(ax, ay, 70, "Video de anuncio en pausa -> play")) lastAdClick = DateTime.Now; else lastAdClick = DateTime.Now;
          }
          // Anuncio obligatorio "Ad N of M": no se salta. Si la barra no avanza en 4 min, el video esta colgado: reiniciar
          else if (RewardedAd()) {
            Status = "Anuncio obligatorio: espero a que termine";
            int prog = RewardedProgress();
            if (prog != rewProg) { rewProg = prog; rewProgSince = DateTime.Now; }
            else if ((DateTime.Now - rewProgSince).TotalSeconds > 240) {
              rewProgSince = DateTime.Now;
              if (RestartGame("el anuncio obligatorio lleva 4 min sin avanzar")) { lastKnown = DateTime.Now; haveShip = false; lastAdClick = DateTime.Now; continue; }
            }
          }
          // Sin X ni boton de saltar: solo "atras" (Esc), que nunca abre nada. Si nada funciona, el reinicio
          // del juego a los 10 min lo resuelve. (Quitados los toques a ciegas en esquinas y en el video:
          // caian sobre botones INSTALL y abrian el navegador.)
          else if (unk > 30 && unk < 600 && (DateTime.Now - lastAdClick).TotalSeconds > 20 && (DateTime.Now - lastPanelT).TotalSeconds > 60 && (DateTime.Now - skipT).TotalSeconds > 20) {
            Log("Anuncio sin X -> atrás (Esc)"); Key(0x01, true); Thread.Sleep(80); Key(0x01, false);
            lastAdClick = DateTime.Now; Thread.Sleep(1500);
          }
        }
        Thread.Sleep(15); continue;
      }
      Status = "Jugando";
      // La nave responde: partida normal (si no, el bloque de arriba trata la pantalla como anuncio)
      if ((DateTime.Now - lastMoved).TotalSeconds < 3 && (DateTime.Now - lastOwnShot).TotalSeconds < 6) lastKnown = DateTime.Now;

      // 2) Mapas de balas y enemigos
      Array.Clear(bullet, 0, bullet.Length); Array.Clear(enemy, 0, enemy.Length); Array.Clear(star, 0, star.Length);
      DetectBanner();
      for (int y = TopY; y < PY1; y += 2) for (int x = PX0; x < PX1; x += 2) {
        if (Math.Abs(x - sx) < 27 && Math.Abs(y - sy) < 27) continue;   // solo la nave (antes 38: las balas cercanas desaparecian)
        if (Hud(x, y)) continue;
        int r, g, b; Rgb(x, y, out r, out g, out b);
        if (IsBullet(r, g, b)) bullet[x / CELL, y / CELL] += 1f;
        else if (IsPlayer(r, g, b)) star[x / CELL, y / CELL] += 1f;   // azul fuera de la nave: estrella o balas propias
        else if (IsEnemy(r, g, b)) enemy[x / CELL, y / CELL] += 1f;
      }
      // Celdas de "enemigo" que no se mueven en mucho rato = decorado/HUD: no se apunta a ellas
      double dtFrame = Math.Min(0.2, (DateTime.Now - lastFrameT).TotalSeconds); lastFrameT = DateTime.Now;
      // Calibracion automatica (como twinject): velocidad real de la nave por eje mientras se pulsa
      // Por TRAMOS: mientras la misma tecla siga pulsada, se mide el desplazamiento total entre
      // 0,1 s despues de pulsar (latencia) y el final. Medir fotograma a fotograma tenia sesgo al alza.
      {
        int kx = (held[SC_D] ? 1 : 0) - (held[SC_A] ? 1 : 0), ky = (held[SC_S] ? 1 : 0) - (held[SC_W] ? 1 : 0);
        double tn = (DateTime.Now - start).TotalSeconds;
        CalibAxis(ref segKx, ref segX0, ref segTx0, ref segPressX, kx, sx, tn, lost == 0 && sx > PX0 + 45 && sx < PX1 - 45, ref shipVx, true);
        CalibAxis(ref segKy, ref segY0, ref segTy0, ref segPressY, ky, sy, tn, lost == 0 && sy > SHIP_MIN_Y + 15 && sy < SHIP_MAX_Y - 15, ref shipVy, false);
      }
      lastSx = sx; lastSy = sy; lastKx = 0; lastKy = 0;
      for (int gx = 0; gx < gw; gx++) for (int gy = 0; gy < gh; gy++) {
        if (enemy[gx, gy] >= 1) still[gx, gy] += (float)dtFrame; else still[gx, gy] = 0;
        if (still[gx, gy] > 15f) enemy[gx, gy] = 0;   // 15 s: las naves en formacion casi quietas siguen siendo objetivo
      }
      // Explosiones: nucleo blanco rodeado de amarillo/naranja. Si alrededor de una celda "enemiga"
      // hay mucho mas color de explosion que de enemigo, no es una nave.
      for (int gx = 0; gx < gw; gx++) for (int gy = 0; gy < gh; gy++) {
        if (enemy[gx, gy] < 1) continue;
        float em = 0, bm = 0;
        for (int ix = Math.Max(0, gx - 2); ix <= Math.Min(gw - 1, gx + 2); ix++)
          for (int iy = Math.Max(0, gy - 2); iy <= Math.Min(gh - 1, gy + 2); iy++) { em += enemy[ix, iy]; bm += bullet[ix, iy]; }
        boom[gx, gy] = bm > 1.5f * em && bm > 20;
      }
      for (int gx = 0; gx < gw; gx++) for (int gy = 0; gy < gh; gy++) if (boom[gx, gy]) enemy[gx, gy] = 0;

      // 2b) Agrupar en objetos (balas, enemigos, estrella) y seguirlos entre fotogramas
      //     Cada objeto: x, y, vx, vy, radio, tipo (0 bala, 1 enemigo, 2 estrella)
      double now = clk.Elapsed.TotalSeconds;   // reloj de alta precision (DateTime.Now va a saltos de ~15 ms)
      var cur = new System.Collections.Generic.List<double[]>();
      Blobs(bullet, gw, gh, 2, 12, 0, 260, cur);    // balas: pequenas; las explosiones grandes no hacen dano
      Blobs(enemy, gw, gh, 6, 400, 1, 0, cur);       // enemigos (incluye los grandes que bajan en picado)
      Blobs(star, gw, gh, 5, 400, 2, 0, cur);       // estrella azul: tambien mata (velocidad: se mide)
      double dtb = now - prevTime;
      foreach (var bl in cur) {
        double best = bl[5] == 0 ? 55 : 70; double[] match = null;
        foreach (var pb in prevBullets) {
          if (pb[5] != bl[5]) continue;
          // Comparar con donde DEBERIA estar ahora (posicion + velocidad): asi una bala enemiga
          // que baja no se confunde con un disparo propio que sube por la misma columna.
          double px2 = pb[0] + pb[2] * dtb, py2 = pb[1] + pb[3] * dtb;
          if (dtb <= 0 || dtb > 0.3) { px2 = pb[0]; py2 = pb[1]; }
          double d = Math.Abs(px2 - bl[0]) + Math.Abs(py2 - bl[1]);
          if (d < best) { best = d; match = pb; }
        }
        if (match != null) {
          // Conservar siempre la velocidad conocida y suavizar segun el tiempo real transcurrido
          // (fotogramas repetidos o reloj a saltos ya no la ponen a 0 ni la reducen a la mitad)
          bl[2] = match[2]; bl[3] = match[3];
          bool firstMatch = match.Length > 9 && match[9] == 0;   // primera vez que se empareja: velocidad real ya, sin suavizar
          if (bl.Length > 9) bl[9] = (match.Length > 9 ? match[9] : 0) + 1;
          if (dtb > 0.004 && dtb < 0.3 && (Math.Abs(bl[0] - match[0]) + Math.Abs(bl[1] - match[1]) > 0.5 || dtb > 0.05)) {
            double a = firstMatch ? 1.0 : Math.Min(1.0, dtb / 0.08);
            bl[2] += a * ((bl[0] - match[0]) / dtb - bl[2]);
            bl[3] += a * ((bl[1] - match[1]) / dtb - bl[3]);
          }
        }
      }
      prevBullets = cur; prevTime = now;
      // Balas propias (azules que suben, o recien salidas justo encima de la nave): no son peligro
      var hazards = new System.Collections.Generic.List<double[]>();
      var pickups = new System.Collections.Generic.List<double[]>();
      foreach (var bl in cur) {
        // Ojo: las balas ENEMIGAS tambien son azules. Solo se ignora lo que sube, o lo que acaba de
        // salir del morro de la nave y aun no baja (vy <= 40). Una azul que cae es peligro.
        // (subir a mas de 600 px/s = bala propia; antes -120 tambien tiraba dardos enemigos mal medidos)
        if (bl[5] == 2 && (bl[3] < -600 || (Math.Abs(bl[0] - sx) < 26 && bl[1] < sy && bl[1] > sy - 90 && bl[3] <= 40 && bl[4] <= 15))) continue;
        // Trozos de la burbuja del escudo alrededor de la nave: no son nada (pero un dardo que cae si)
        if (bl[5] == 2 && Math.Abs(bl[0] - sx) < 44 && Math.Abs(bl[1] - sy) < 44 && !(bl[4] <= 15 && bl[3] > 150)) continue;
        // Estrella azul grande = PREMIO (escudo). Se recoge, no se esquiva.
        if (bl[5] == 2 && bl[4] >= 20 && bl.Length > 6 && bl[6] >= 18 && bl[3] > -100) { pickups.Add(bl); continue; }   // estrella: grande en ancho Y alto
        // OJO: se trabaja sobre COPIAS. Modificar bl cambiaba el objeto que se sigue al fotograma
        // siguiente y su velocidad se perdia (los aros alternaban entre vy=0 y la mitad).
        if (bl[5] == 2 && bl[4] <= 15 && bl[3] > 40) { var h2 = (double[])bl.Clone(); h2[3] = Math.Max(h2[3], 200); hazards.Add(h2); continue; }
        // Bolitas grises/blancas pequenas que se mueven rapido (aros del jefe): son balas, no naves
        if (bl[5] == 1 && bl[4] <= 15 && Math.Abs(bl[3]) + Math.Abs(bl[2]) > 120) { var h = (double[])bl.Clone(); h[5] = 0; h[4] = Math.Max(h[4], 12); hazards.Add(h); continue; }
        hazards.Add(bl);
      }
      // ---- Patron aprendido (Ranked): lo que se repite en todas las partidas grabadas ----
      // Balas que el patron dice que pasaran por aqui en el proximo 1,5 s y que aun no se ven
      // (salen por arriba, tapadas por explosiones...) se esquivan por adelantado.
      double tPh = clk.Elapsed.TotalSeconds - phaseStart;
      var predEnemies = new System.Collections.Generic.List<double[]>();
      if (Strategy == 1 && GameMode == 0 && pattern != null && phaseNum > 0) {
        foreach (var po in pattern) {
          if ((int)po[0] != phaseNum || po[1] < tPh || po[1] > tPh + 1.5) continue;
          double dtp = po[1] - tPh;
          double nx = po[3] - po[5] * dtp, ny = po[4] - po[6] * dtp;   // donde deberia estar ahora para llegar a tiempo
          bool seen = false;
          foreach (var bl in cur) if (Math.Abs(bl[0] - po[3]) < 45 && Math.Abs(bl[1] - po[4]) < 45) { seen = true; break; }
          if (seen) continue;
          if (po[2] == 1) predEnemies.Add(new double[] { po[3], po[4], po[5], po[6], po[7], 1 });
          else if (dtp < 1.2) hazards.Add(new double[] { nx, ny, po[5], po[6], Math.Max(6, po[7]), 0, Math.Max(6, po[7]) });
        }
      }
      // Cuantas balas hay cerca: con lluvia densa (jefe) se afina el margen para encontrar huecos
      int crowd = 0;
      foreach (var bl in hazards) if (bl[5] != 1 && Math.Abs(bl[0] - sx) < 220 && bl[1] > sy - 400 && bl[1] < sy + 60) crowd++;
      double marginNow = crowd >= 7 ? Math.Max(25, Margin - 4) : Margin;   // nunca menos que el medio casco de la nave (~22 px)

      // Velocidad real de nuestras balas (azules que suben rapido): se mide sola durante la partida
      foreach (var bl in cur)
        if (bl[5] == 2 && bl[3] < -300 && bl[3] > -3000) { ownBulletSpeed = 0.9 * ownBulletSpeed + 0.1 * (-bl[3]); if (Math.Abs(bl[0] - sx) < 60) lastOwnShot = DateTime.Now; }

      // 3a) Objetivos: cada enemigo visible, apuntando a donde ESTARA cuando llegue la bala
      //     (x + vx * tiempo de vuelo). Se prioriza el mas bajo y el que queda mas a mano.
      var aims = new System.Collections.Generic.List<double[]>();   // aimX, radio, peso
      double targetX = -1, targetY = -1, bestScore = double.MaxValue;
      foreach (var bl in cur) {
        if (bl[5] != 1 || bl[1] > sy - 45) continue;                 // solo enemigos por encima de la nave
        // Objetivo "imposible": llevamos rato disparandole y sigue ahi = no es una nave (explosion, sol...)
        bool banned = false;
        foreach (var bn in banList) if (now < bn[2] && Math.Abs(bl[0] - bn[0]) < 45 && Math.Abs(bl[1] - bn[1]) < 60) { banned = true; break; }
        if (banned) continue;
        double tFly = (sy - 40 - bl[1]) / ownBulletSpeed;
        double aimX = bl[0] + bl[2] * Math.Min(tFly, 0.8);
        aimX = Math.Max(PX0 + 28, Math.Min(PX1 - 28, aimX));
        double w = 1.0 + (bl[1] - PY0) / 300.0;                       // los mas bajos valen mas
        aims.Add(new double[] { aimX, bl[4], w });
        double score = Math.Abs(aimX - sx) - (bl[1] - PY0) * 0.35;
        if (score < bestScore) { bestScore = score; targetX = aimX; targetY = bl[1]; }
      }
      // Patron aprendido: enemigos que van a aparecer pronto -> colocarse debajo antes de que salgan
      foreach (var pe in predEnemies) aims.Add(new double[] { Math.Max(PX0 + 28, Math.Min(PX1 - 28, pe[0])), pe[4], 0.6 });
      if (targetX < 0 && predEnemies.Count > 0) {
        double bdist = double.MaxValue;
        foreach (var pe in predEnemies) if (Math.Abs(pe[0] - sx) < bdist) { bdist = Math.Abs(pe[0] - sx); targetX = pe[0]; targetY = pe[1]; }
      }
      // Si estamos alineados con el mismo objetivo mas de 2,5 s y no desaparece, se descarta 8 s
      if (targetX >= 0 && Math.Abs(targetX - lockX) < 60 && Math.Abs(targetY - lockY) < 120) {
        lockX = targetX; lockY = targetY;   // sigue al objetivo aunque se mueva
        if (Math.Abs(sx - targetX) < 25) lockTime += dtFrame;
        if (lockTime > 2.5) {
          banList.Add(new double[] { targetX, targetY, now + 8 });
          Log(string.Format("Objetivo en ({0:0},{1:0}) no cae: no es una nave, lo ignoro", targetX, targetY));
          lockTime = 0;
        }
      } else { lockX = targetX; lockY = targetY; lockTime = 0; }
      banList.RemoveAll(bn => now >= bn[2]);
      int gyLimit = targetX >= 0 ? -1 : (int)((sy - 150) / CELL);   // sin blobs: plan B por rejilla
      for (int gy = Math.Min(gh - 1, gyLimit); gy >= PY0 / CELL + 2 && targetX < 0; gy--) {
        double mass = 0, mx = 0;
        for (int k = 0; k < 4 && gy - k >= 0; k++)
          for (int gx = PX0 / CELL; gx < PX1 / CELL; gx++) { float e = enemy[gx, gy - k]; mass += e; mx += e * (gx * CELL + CELL / 2.0); }
        if (mass >= 12) {
          // quedarse con el enemigo mas cercano a la nave dentro de esa franja
          double bestDx = double.MaxValue;
          for (int gx = PX0 / CELL; gx < PX1 / CELL; gx++) {
            float e = 0; for (int k = 0; k < 4 && gy - k >= 0; k++) e += enemy[gx, gy - k];
            if (e >= 3) { double xx = gx * CELL + CELL / 2.0; if (Math.Abs(xx - sx) < bestDx) { bestDx = Math.Abs(xx - sx); targetX = xx; } }
          }
        }
      }

      // 3b) Evaluar posiciones candidatas (rango amplio para esquivas bruscas)
      // Jefe: mucha masa "enemiga" en la mitad de arriba
      double topMass = 0;
      for (int gx = 0; gx < gw; gx++) for (int gy = PY0 / CELL; gy < 600 / CELL; gy++) topMass += enemy[gx, gy];
      // Con histeresis: entra tras 1 s con mucha masa arriba y sale tras 3 s sin ella (no parpadea)
      if (topMass > 3000) bossOn += dtFrame; else bossOn = 0;
      if (topMass < 1500) bossOff += dtFrame; else bossOff = 0;
      if (!wasBoss && bossOn > 1.0) { wasBoss = true; Log("Jefe detectado: me quedo abajo para tener más tiempo de esquivar"); }
      if (wasBoss && bossOff > 3.0) wasBoss = false;
      bool boss = wasBoss;
      // Premio mas alcanzable: el que cae mas cerca de la nave (prediccion de donde estara)
      double starX = -1, starY = -1, starBest = double.MaxValue;
      foreach (var pk in pickups) {
        if (pk[1] > SHIP_MAX_Y + 40) continue;                     // ya se ha ido por abajo
        double tArr = Math.Min(2.0, Math.Max(0, (sy - pk[1]) / Math.Max(40, pk[3])));
        double px3 = Math.Max(PX0 + 30, Math.Min(PX1 - 30, pk[0] + pk[2] * tArr));
        double reach = Math.Abs(px3 - sx) / shipVx;                // tiempo para ponerse debajo
        if (pk[1] < sy - 650 && reach > tArr) continue;             // demasiado lejos todavia
        double sc2 = reach + (sy - pk[1]) / 800.0;
        if (sc2 < starBest) { starBest = sc2; starX = px3; starY = Math.Max(pk[1] + pk[3] * Math.Min(tArr, 0.5), SHIP_MIN_Y); }
      }
      // Enemigo a menos de 300 px por encima (o por debajo): no pegarse al fondo ni a las paredes
      bool enemyLow = false;
      foreach (var bl in hazards) if (bl[5] == 1 && bl[1] > sy - 300) { enemyLow = true; break; }
      double bestCost = double.MaxValue, bx = sx, by = sy, bestDanger = 0;
      double safeCost = double.MaxValue, safeX = sx, safeY = sy;
      double prevCost = double.MaxValue, prevCX = sx, prevCY = sy, prevDanger = 0;
      for (int dy = -120; dy <= 120; dy += 20) for (int dx = -240; dx <= 240; dx += 12) {
        double cx = sx + dx, cy = sy + dy;
        if (cx < PX0 + 28 || cx > PX1 - 28 || cy < SHIP_MIN_Y || cy > SHIP_MAX_Y) continue;
        double danger = 0;
        // Simular el proximo segundo: la nave va hacia (cx,cy) a su velocidad maxima y
        // cada bala sigue su trayectoria medida. Choque pronto = peligro enorme.
        double dist = Math.Max(Math.Abs(dx), Math.Abs(dy));
        double tFirst = 9, firstPen = 1; int nHits = 0; double minClear = 9999;
        bool sX = prevDirX != 0 && Math.Sign(dx) == prevDirX, sY = prevDirY != 0 && Math.Sign(dy) == prevDirY;
        foreach (var bl in hazards) {
          // Jefe grande: dispara bolas de fuego por su centro. Atacarle desde un lado
          // (sus balas siguen dando porque es ancho) y no quedarse bajo su centro.
          if (bl[5] == 1 && bl[4] >= 40 && bl[1] < cy) {
            double off = Math.Abs(cx - bl[0]);
            if (off < 26) danger += 2500 * (1.0 - off / 26.0);
          }
          // Enemigos lejanos y lentos no son peligro de choque: son objetivos
          if (bl[5] == 1 && (cy - bl[1]) > 350 && bl[3] < 40) continue;
          // radio del objeto + medio casco de la nave (~26 px) + margen. Los enemigos que bajan
          // rapido (cazas en picado) se tratan con mas margen: chocar con ellos mata.
          // Fuego que baja = caza en picado envuelto en explosiones: tan peligroso como el caza
          // (o fuego ya cerca por encima de la nave: puede llevar un caza dentro aunque su velocidad medida sea ruidosa)
          bool fallingFire = bl[5] == 3 && (bl[3] > 60 || (bl[1] < cy && cy - bl[1] < 260 && bl[3] > -40));
          bool diver = (bl[5] == 1 && bl[3] > 100) || fallingFire;
          if (bl[5] == 3 && !fallingFire) continue;   // explosion quieta: no hace dano
          double hit = (bl[5] == 3 ? bl[4] * 0.6 : bl[4]) + (bl[5] == 1 ? Margin : marginNow) + 9 + (diver ? 10 : 0),   // +9: medido en capturas, las balas matan a ~40-45 px
                 near = hit + (diver ? 34 : (crowd >= 7 ? 14 : 26));
          // Enemigo ya cerca de la nave (aunque vaya lento): los cazas cambian de rumbo de golpe.
          // Zona de exclusion alrededor: no acercarse a menos de ~2 cuerpos.
          // Medio ancho / medio alto reales del enemigo (dos naves apiladas ya no hacen un circulo de 115 px)
          double hw = bl.Length > 8 ? bl[7] : bl[4], hh = bl.Length > 8 ? bl[8] : bl[4];
          if (bl[5] == 1) {
            double gx2 = Math.Abs(cx - bl[0]), gy2 = Math.Abs(cy - bl[1]);
            double keep = hw + 70;
            // Caza aparcado abajo o a la altura de la nave: puede salir disparado hacia arriba -> cono prohibido encima
            if (bl[1] > cy - 30 && gx2 < hw + 90 && bl[1] - cy < 350) danger += 5000 * (1.0 - gx2 / (hw + 90));
            // Enemigo a la altura de la nave o por debajo: no se le puede disparar, solo estorba -> mas fuerte
            double kw = bl[1] > cy - 60 ? 6000 : 4000;
            if (gx2 < keep && gy2 < 200) danger += kw * (1.0 - gy2 / 200.0) * (1.0 - gx2 / keep);
          }
          // No quedarse en la vertical de algo que cae hacia la nave: cuanto mas cerca, mas urgente
          if (diver && bl[1] < cy) {
            double gap = cy - bl[1];
            double colW = bl[5] == 1 ? hw + 22 + 12 : hit + 10;
            if (Math.Abs(cx - bl[0]) < colW && gap < 650) danger += 3000 * (1.0 - gap / 650.0);
          }
          // Atajo: si en 1,5 s no puede bajar hasta la trayectoria de la nave, no hace falta simular
          if (bl[1] + Math.Max(0, bl[3]) * 1.5 + near < Math.Min(sy, cy)) continue;
          if (bl[5] != 1 && bl[5] != 3) { hit = Math.Max(46, hit); near = Math.Max(near, hit + 14); }   // las balas matan a ~40-45 px
          double grazeT = -1;
          for (int k = 0; k <= 30; k++) {
            double t = k * 0.05;
            // Movimiento real con WASD: cada eje avanza por separado a ~210 px/s. Inercia medida:
            // si ya vamos en esa direccion no hay retraso; si invertimos, ~0,1 s derivando hacia el lado antiguo.
            double tmx = sX ? t : Math.Max(0, t - LATENCY), tmy = sY ? t : Math.Max(0, t - LATENCY);
            // En diagonal la nave parece ir mas lenta por eje (~150 px/s): estimacion prudente
            double vxe = dy != 0 ? shipVx * 0.75 : shipVx, vye = dx != 0 ? shipVy * 0.75 : shipVy;
            double pxs = sx + (sX || prevDirX == 0 ? 0 : prevDirX * shipVx * 0.5 * Math.Min(t, LATENCY)) + Math.Sign(dx) * Math.Min(Math.Abs(dx), vxe * tmx);
            double pys = sy + (sY || prevDirY == 0 ? 0 : prevDirY * shipVy * 0.5 * Math.Min(t, LATENCY)) + Math.Sign(dy) * Math.Min(Math.Abs(dy), vye * tmy);
            double ex = bl[0] + bl[2] * t - pxs, ey = bl[1] + bl[3] * t - pys;
            double d2 = ex * ex + ey * ey;
            double clear = bl[5] == 1 ? Math.Max(Math.Abs(ex) - hw - 22, Math.Abs(ey) - hh - 19) : Math.Sqrt(d2) - hit;
            if (clear < minClear) minClear = clear;
            // Enemigos: caja con su ancho y alto reales + casco de la nave (22x19) + 8 px de margen
            if (bl[5] == 1) {
              if (Math.Abs(ex) < hw + 22 + 8 && Math.Abs(ey) < hh + 19 + 8) {
                double pen1 = 2.0 - Math.Max(Math.Abs(ex) / (hw + 30), Math.Abs(ey) / (hh + 27));
                if (t < tFirst) { tFirst = t; firstPen = pen1; }
                nHits++; grazeT = -1; break;
              }
              if (grazeT < 0 && Math.Abs(ex) < hw + 22 + 30 && Math.Abs(ey) < hh + 19 + 30) grazeT = t;
              continue;
            }
            // Choque: circulo (la caja cuadrada sobrestimaba un 41 % en diagonal y tapaba huecos).
            // Se guarda el PRIMER choque del candidato: entre candidatos que chocan, gana el que choca mas tarde.
            if (d2 < hit * hit) {
              double pen = 2.0 - Math.Sqrt(d2) / hit;   // cuanto se mete: distingue alejarse de acercarse
              if (t < tFirst) { tFirst = t; firstPen = pen; }
              nHits++; grazeT = -1; break;
            }
            // Rozar NO corta la simulacion (antes el break aqui ocultaba los choques reales que venian despues)
            if (grazeT < 0 && d2 < near * near) grazeT = t;
          }
          if (grazeT >= 0) danger += 1100 * (1.6 - grazeT);
        }
        if (nHits > 0) danger += 20000 * (1.7 - tFirst) * firstPen + 1500 * (nHits - 1);
        // Atacar: enemigos en la columna de disparo
        double attack = 0;
        int ga = (int)((cx - 14) / CELL), gb = (int)((cx + 14) / CELL);
        for (int gx = Math.Max(0, ga); gx <= Math.Min(gw - 1, gb); gx++)
          for (int gy = PY0 / CELL; gy < (int)((cy - 140) / CELL); gy++) attack += enemy[gx, gy];
        // Bonus por cada enemigo al que la bala le dara desde aqui (con anticipacion)
        foreach (var a in aims)
          if (Math.Abs(a[0] - cx) < Math.Max(10, a[1] * 0.7)) attack += 150 * a[2];
        double move = Math.Abs(dx) * 0.02 + Math.Abs(dy) * 0.02;
        // Abajo = mas tiempo para ver venir las balas. Con jefe en pantalla, todavia mas abajo.
        double home = Math.Abs(cy - (boss && !enemyLow ? SHIP_MAX_Y - 40 : HOME_Y)) * (boss ? 0.15 : 0.08)
                    + ((cx < PX0 + 70 || cx > PX1 - 70) && enemyLow ? 1500 : 0)   // no arrinconarse contra la pared con enemigos cerca
                    + Math.Max(0, Math.Abs(cx - (PX0 + PX1) / 2.0) - 170) * 0.6;   // no arrinconarse en los bordes
        double chase = targetX >= 0 ? Math.Min(Math.Abs(cx - targetX), 250) * ChaseW : 0;   // perseguir al enemigo objetivo
        // Premios (estrella azul = escudo): ir a por ellos. Si la trayectoria hacia este punto
        // toca la estrella en el proximo segundo y medio, gran bonus; si no, acercarse a donde caera.
        double loot = 0;
        // Sin perseguir la estrella si la nave no se ve bien o la estrella ya esta encima (se confunden)
        bool starOn = starX >= 0 && lost == 0 && !(Math.Abs(starX - sx) < 60 && sy - starY < 400 && sy - starY > -40);
        if (starOn) {
          // Solo alinearse en horizontal: NO subir a buscarla (arriba esta el enjambre); ella baja sola
          chase = Math.Min(Math.Abs(cx - starX), 300) * 1.1;
          foreach (var pk in pickups)
            for (int k = 0; k <= 30; k++) {
              double t = k * 0.05, tm = Math.Max(0, t - LATENCY);
              double pxs = sx + Math.Sign(dx) * Math.Min(Math.Abs(dx), shipVx * tm);
              double pys = sy + Math.Sign(dy) * Math.Min(Math.Abs(dy), shipVy * tm);
              if (Math.Abs(pk[0] + pk[2] * t - pxs) < pk[4] + 14 && Math.Abs(pk[1] + pk[3] * t - pys) < pk[4] + 14) { loot += 900 * (1.6 - t); break; }
            }
          // El premio nunca justifica acercarse a un peligro: si este punto tiene riesgo, no hay bonus
          if (danger > 150) { loot = 0; chase *= 0.3; }
        }
        double cost = danger - Math.Min(attack, 900) * (starOn ? 0.3 : 1.0) - loot + chase + move + home;
        // Si este punto choca, no cuentan ataque/persecucion/premio: solo importa cuanta holgura deja
        if (danger >= 20000) cost = danger - Math.Max(-80, Math.Min(80, minClear)) * 150 + move;
        // Compromiso: mantener la direccion elegida en el fotograma anterior. Sin esto, con dos huecos
        // parecidos (izquierda/derecha) el bot cambiaba de idea cada fotograma y la nave no se movia.
        if (prevDirX != 0 && Math.Sign(dx) == prevDirX) cost -= 120;
        if (prevDirY != 0 && Math.Sign(dy) == prevDirY) cost -= 40;
        if (cost < bestCost) { bestCost = cost; bx = cx; by = cy; bestDanger = danger; }
        // El destino elegido en el fotograma anterior (mismo punto absoluto de pantalla)
        if (prevTX > -999 && Math.Abs(cx - prevTX) <= 6 && Math.Abs(cy - prevTY) <= 10 && cost < prevCost) { prevCost = cost; prevCX = cx; prevCY = cy; prevDanger = danger; }
        double sc = danger + move + home * 0.3;
        if (sc < safeCost) { safeCost = sc; safeX = cx; safeY = cy; }
      }
      // Indecision: mantener el destino anterior salvo que el nuevo sea claramente mejor (400) o el
      // anterior ya choque. Evita que la linea roja cambie de lado cada fotograma y la nave se quede quieta.
      double keepTh = (prevDanger > 0 || bestDanger > 0) ? 400 : 60;   // sin peligro, libre para cambiar de objetivo
      if (prevCost < double.MaxValue && prevDanger < 20000 && bestCost > prevCost - keepTh) { bx = prevCX; by = prevCY; bestDanger = prevDanger; }
      prevTX = bx; prevTY = by;
      // Regla de twinject: solo se ataca si es seguro. Si la mejor opcion de ataque
      // tiene algo de riesgo, manda la supervivencia: ir a la posicion mas segura.
      // (Quitado a peticion del usuario: ataca siempre. El choque seguro sigue vetado por su coste enorme.)

      // 4) WASD hacia el objetivo (solo si el juego está en primer plano)
      {   // en segundo plano: no hace falta que el juego este en primer plano
        const int DZ = 4;
        Key(SC_A, bx < sx - DZ); Key(SC_D, bx > sx + DZ);
        Key(SC_W, by < sy - DZ); Key(SC_S, by > sy + DZ);
        lastKx = bx < sx - DZ ? -1 : (bx > sx + DZ ? 1 : 0);
        lastKy = by < sy - DZ ? -1 : (by > sy + DZ ? 1 : 0);
        prevDirX = lastKx; prevDirY = lastKy;
        ResendKeys();
      }

      // ---- Grabador: posicion de la nave y de todo lo detectado, con el tiempo desde el inicio de la fase ----
      if (phaseArmed) { phaseArmed = false; phaseStart = clk.Elapsed.TotalSeconds; }
      double tPhase = clk.Elapsed.TotalSeconds - phaseStart;
      if (rec != null && (clk.Elapsed.TotalSeconds - lastRecT) >= 0.05) {
        lastRecT = clk.Elapsed.TotalSeconds;
        var ci = System.Globalization.CultureInfo.InvariantCulture;
        rec.WriteLine(string.Format(ci, "{0},{1:0.00},ship,{2:0},{3:0},0,0,0", phaseNum, tPhase, sx, sy));
        foreach (var bl in cur) {
          string ty = bl[5] == 0 ? "bullet" : bl[5] == 1 ? "enemy" : bl[5] == 2 ? "blue" : "fire";
          if (bl[5] == 2 && bl[3] < -600) continue;   // disparos propios: no interesan
          rec.WriteLine(string.Format(ci, "{0},{1:0.00},{2},{3:0},{4:0},{5:0},{6:0},{7:0}", phaseNum, tPhase, ty, bl[0], bl[1], bl[2], bl[3], bl[4]));
        }
      }

      // ---- Impactos: algo peligroso en el centro de la nave (en Ranked cada impacto resta 10 puntos) ----
      bool hitNow = false;
      foreach (var hz in hazards) {
        if (hz[5] == 3) continue;
        double ddx = hz[0] - sx, ddy = hz[1] - sy;
        if (hz[5] == 1) { double hw2 = hz.Length > 8 ? hz[7] : hz[4], hh2 = hz.Length > 8 ? hz[8] : hz[4]; if (Math.Abs(ddx) < hw2 + 14 && Math.Abs(ddy) < hh2 + 12) { hitNow = true; break; } }
        else if (ddx * ddx + ddy * ddy < 22 * 22) { hitNow = true; break; }
      }
      // Evitar falsos impactos: nave vista de verdad (no estimada), sin saltos raros de posicion (escudo,
      // re-enganche) en el ultimo medio segundo, y el contacto visto en 2 capturas seguidas
      if (lost > 0 || Math.Abs(sx - hitPrevX) > 60 || Math.Abs(sy - hitPrevY) > 60) hitQuietUntil = clk.Elapsed.TotalSeconds + 0.5;
      hitPrevX = sx; hitPrevY = sy;
      bool hitOk = hitNow && hitLast && clk.Elapsed.TotalSeconds > hitQuietUntil;
      hitLast = hitNow;
      if (hitOk && (clk.Elapsed.TotalSeconds - lastHitT) > 1.2) {
        lastHitT = clk.Elapsed.TotalSeconds; Hits++;
        Log(string.Format("Impacto #{0} (fase {1}, {2:0.0} s)", Hits, phaseNum, tPhase));
        if (rec != null) rec.WriteLine(string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0},{1:0.00},hit,{2:0},{3:0},0,0,0", phaseNum, tPhase, sx, sy));
        hitSaveAt = frames + 9;    // el anillo guarda 1 de cada 3 capturas: asi el golpe queda en el ultimo tercio
      }

      if (debugDir != null && debugDir.Length > 0 && frames % 3 == 0) {
        using (Graphics dg = Graphics.FromImage(bmp)) {
          dg.DrawRectangle(Pens.Lime, (float)sx - 22, (float)sy - 22, 44, 44);
          dg.DrawLine(Pens.Red, (float)sx, (float)sy, (float)bx, (float)by);
          // Depuracion: caja de choque de cada peligro (rojo) y riesgo calculado del punto elegido
          foreach (var hz in hazards) {
            if (hz[5] == 3 && hz[3] <= 60) continue;
            double hh = (hz[5] == 3 ? hz[4] * 0.6 : hz[4]) + marginNow + 9;
            dg.DrawRectangle(Pens.OrangeRed, (float)(hz[0] - hh), (float)(hz[1] - hh), (float)(hh * 2), (float)(hh * 2));
          }
          using (Font df = new Font("Consolas", 11)) dg.DrawString(string.Format("riesgo {0:0} vy-balas ok  n={1} crowd={2}", bestDanger, hazards.Count, crowd), df, Brushes.White, 70, 990);
          foreach (var pk in pickups) dg.DrawEllipse(Pens.Magenta, (float)(pk[0] - pk[4]), (float)(pk[1] - pk[4]), (float)(pk[4] * 2), (float)(pk[4] * 2));
          foreach (var bl in cur)
            dg.DrawLine(Pens.Cyan, (float)bl[0], (float)bl[1], (float)(bl[0] + bl[2] * 0.5), (float)(bl[1] + bl[3] * 0.5));
        }
        if (ring[ringPos] != null) ring[ringPos].Dispose();
        ring[ringPos] = (Bitmap)bmp.Clone(); ringPos = (ringPos + 1) % ring.Length;
      }
      // Capturas solo cuando nos dan (antes era una foto cada 4 s, inutil en Ranked donde no se muere)
      if (hitSaveAt > 0 && frames >= hitSaveAt && debugDir != null && debugDir.Length > 0) {
        hitSaveAt = 0;
        // Solo los 6 ultimos fotogramas del anillo (el golpe y lo de justo antes) y como mucho 50 impactos
        // por sesion: antes eran 30 fotos por impacto y una sesion larga llenaba 4 GB
        if (snapN < 50) {
          snapN++;
          for (int i = ring.Length - 6; i < ring.Length; i++) {
            Bitmap f = ring[(ringPos + i) % ring.Length];
            if (f != null) f.Save(System.IO.Path.Combine(debugDir, "impacto" + snapN.ToString("000") + "_" + i.ToString("00") + ".png"), ImageFormat.Png);
          }
        }
      }
      playedFrames++;
      // Vista previa para el panel: lo que ve el bot (verde = nave, rojo = hacia donde va, cian = objetos y su velocidad)
      if (prevDue) MakePreview(bmp, g => {
          using (Pen pg = new Pen(Color.Lime, 3)) g.DrawRectangle(pg, (float)sx - 24, (float)sy - 24, 48, 48);
          using (Pen pr = new Pen(Color.Red, 3)) g.DrawLine(pr, (float)sx, (float)sy, (float)bx, (float)by);
          using (Pen pc = new Pen(Color.Cyan, 2)) foreach (var bl in hazards) {
            g.DrawEllipse(pc, (float)(bl[0] - bl[4]), (float)(bl[1] - bl[4]), (float)(bl[4] * 2), (float)(bl[4] * 2));
            g.DrawLine(pc, (float)bl[0], (float)bl[1], (float)(bl[0] + bl[2] * 0.5), (float)(bl[1] + bl[3] * 0.5));
          }
          if (targetX >= 0) using (Pen py = new Pen(Color.Yellow, 2)) g.DrawLine(py, (float)targetX, PY0, (float)targetX, (float)sy - 60);
          using (Pen pm = new Pen(Color.Magenta, 3)) foreach (var pk in pickups)   // premios: circulo magenta
            g.DrawEllipse(pm, (float)(pk[0] - pk[4]), (float)(pk[1] - pk[4]), (float)(pk[4] * 2), (float)(pk[4] * 2));
      });
    }
    ReleaseAll();
    ReleaseInput();
    if (rec != null) { try { rec.Close(); } catch { } rec = null; }
    Status = "Detenido";
    Log("Bot detenido.");
  }
}
