// Herramienta para estudiar el patron de Ranked a partir de las partidas grabadas (CSV del bot).
//   PatternTool compare a.csv b.csv   -> cuanto se parecen dos partidas (por fase y por tiempo)
//   PatternTool build salida.pattern a.csv b.csv ...  -> patron medio (lo que se repite en todas)
// Formato CSV: fase,t,tipo,x,y,vx,vy,r   (tipo: ship, enemy, bullet, blue, fire, hit)
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

class Obj { public int Phase; public double T, X, Y, Vx, Vy, R; public string Type; }

static class PatternTool {
  static CultureInfo CI = CultureInfo.InvariantCulture;
  const double Bin = 0.5;      // segundos por casilla de tiempo
  const double Near = 45;      // px para considerar "el mismo" objeto

  static List<Obj> Load(string f) {
    var l = new List<Obj>();
    foreach (var line in File.ReadLines(f).Skip(1)) {
      var p = line.Split(','); if (p.Length < 8) continue;
      var o = new Obj();
      o.Phase = int.Parse(p[0], CI); o.T = double.Parse(p[1], CI); o.Type = p[2];
      o.X = double.Parse(p[3], CI); o.Y = double.Parse(p[4], CI); o.Vx = double.Parse(p[5], CI); o.Vy = double.Parse(p[6], CI); o.R = double.Parse(p[7], CI);
      l.Add(o);
    }
    return l;
  }
  static string Key(int ph, int b) { return ph + ":" + b; }
  static Dictionary<string, List<Obj>> ByBin(List<Obj> l, string type) {
    var d = new Dictionary<string, List<Obj>>();
    foreach (var o in l) {
      if (o.Type != type || o.Phase <= 0 || o.T < 0) continue;
      string k = Key(o.Phase, (int)(o.T / Bin));
      List<Obj> v; if (!d.TryGetValue(k, out v)) { v = new List<Obj>(); d[k] = v; }
      v.Add(o);
    }
    return d;
  }
  // fraccion de objetos de A que tienen uno parecido en B en la misma casilla de tiempo (o la vecina)
  static double Match(Dictionary<string, List<Obj>> a, Dictionary<string, List<Obj>> b, out int total) {
    int hit = 0; total = 0;
    foreach (var kv in a) {
      var parts = kv.Key.Split(':'); int ph = int.Parse(parts[0]), bi = int.Parse(parts[1]);
      var cand = new List<Obj>();
      for (int d = -1; d <= 1; d++) { List<Obj> v; if (b.TryGetValue(Key(ph, bi + d), out v)) cand.AddRange(v); }
      foreach (var o in kv.Value) {
        total++;
        foreach (var c in cand) if (Math.Abs(c.X - o.X) < Near && Math.Abs(c.Y - o.Y) < Near) { hit++; break; }
      }
    }
    return total > 0 ? (double)hit / total : 0;
  }
  static int Main(string[] args) {
    if (args.Length >= 3 && args[0] == "compare") {
      var A = Load(args[1]); var B = Load(args[2]);
      Console.WriteLine("Partida A: " + Path.GetFileName(args[1]) + "  (" + A.Count + " filas, fases " + string.Join(",", A.Select(o => o.Phase).Distinct().OrderBy(x => x)) + ")");
      Console.WriteLine("Partida B: " + Path.GetFileName(args[2]) + "  (" + B.Count + " filas, fases " + string.Join(",", B.Select(o => o.Phase).Distinct().OrderBy(x => x)) + ")");
      foreach (var ty in new[] { "enemy", "bullet", "blue", "fire" }) {
        int n1, n2; double m1 = Match(ByBin(A, ty), ByBin(B, ty), out n1), m2 = Match(ByBin(B, ty), ByBin(A, ty), out n2);
        Console.WriteLine(string.Format(CI, "  {0,-7} A en B {1,5:0.0}% ({2})   B en A {3,5:0.0}% ({4})", ty, m1 * 100, n1, m2 * 100, n2));
      }
      // Linea de tiempo: primer enemigo de cada casilla (para ver a ojo si las oleadas salen igual)
      Console.WriteLine("\nOleadas (enemigos que aparecen arriba, y<260) por fase y segundo:");
      foreach (var ph in A.Select(o => o.Phase).Concat(B.Select(o => o.Phase)).Where(p => p > 0).Distinct().OrderBy(x => x)) {
        Console.WriteLine("  Fase " + ph);
        for (int s = 0; s < 200; s += 5) {
          Func<List<Obj>, string> row = L => {
            var xs = L.Where(o => o.Phase == ph && o.Type == "enemy" && o.Y < 260 && o.T >= s && o.T < s + 5).Select(o => (int)(o.X / 60)).Distinct().OrderBy(x => x);
            return string.Join(" ", xs.Select(x => (x * 60).ToString()));
          };
          string ra = row(A), rb = row(B);
          if (ra.Length == 0 && rb.Length == 0) continue;
          Console.WriteLine(string.Format("    {0,3}-{1,3}s  A: {2,-36} B: {3}", s, s + 5, ra, rb));
        }
      }
      var hitsA = A.Where(o => o.Type == "hit").ToList(); var hitsB = B.Where(o => o.Type == "hit").ToList();
      Console.WriteLine("\nImpactos A: " + string.Join("  ", hitsA.Select(h => "F" + h.Phase + "@" + h.T.ToString("0.0", CI) + "s")));
      Console.WriteLine("Impactos B: " + string.Join("  ", hitsB.Select(h => "F" + h.Phase + "@" + h.T.ToString("0.0", CI) + "s")));
      return 0;
    }
    if (args.Length >= 3 && args[0] == "shift") {
      // Busca el desfase de tiempo (por fase) que mejor alinea B con A: si el juego es fijo, con el desfase
      // correcto la coincidencia sube mucho
      var A = Load(args[1]); var B = Load(args[2]);
      foreach (var ph in new[] { 1, 2 }) {
        double best = -1, bestD = 0;
        var a = ByBin(A.Where(o => o.Phase == ph).ToList(), "enemy");
        for (double d = -8; d <= 8.01; d += 0.5) {
          var Bs = B.Where(o => o.Phase == ph).Select(o => new Obj { Phase = o.Phase, T = o.T + d, Type = o.Type, X = o.X, Y = o.Y }).ToList();
          int n; double m = Match(a, ByBin(Bs, "enemy"), out n);
          Console.WriteLine(string.Format(CI, "  fase {0} desfase {1,5:0.0}s -> {2,5:0.0}%", ph, d, m * 100));
          if (m > best) { best = m; bestD = d; }
        }
        Console.WriteLine(string.Format(CI, "FASE {0}: mejor desfase {1:0.0}s con {2:0.0}% de enemigos coincidentes", ph, bestD, best * 100));
      }
      return 0;
    }
    if (args.Length >= 3 && args[0] == "build") {
      // Patron: enemigos y balas que se repiten en al menos la mitad de las partidas, por fase y casilla de 0,25 s
      var runs = args.Skip(2).Select(Load).ToList();
      var w = new StreamWriter(args[1]); w.WriteLine("fase,t,tipo,x,y,vx,vy,r,veces");
      int need = Math.Max(1, (runs.Count + 1) / 2);
      foreach (var ty in new[] { "enemy", "bullet", "blue" }) {
        var first = runs[0].Where(o => o.Type == ty && o.Phase > 0).ToList();
        var others = runs.Skip(1).Select(r => ByBin(r, ty)).ToList();
        foreach (var o in first) {
          int seen = 1;
          foreach (var ob in others) {
            bool f = false;
            for (int d = -1; d <= 1 && !f; d++) {
              List<Obj> v; if (!ob.TryGetValue(Key(o.Phase, (int)(o.T / Bin) + d), out v)) continue;
              foreach (var c in v) if (Math.Abs(c.X - o.X) < Near && Math.Abs(c.Y - o.Y) < Near) { f = true; break; }
            }
            if (f) seen++;
          }
          if (seen >= need && runs.Count > 1)
            w.WriteLine(string.Format(CI, "{0},{1:0.00},{2},{3:0},{4:0},{5:0},{6:0},{7:0},{8}", o.Phase, o.T, ty, o.X, o.Y, o.Vx, o.Vy, o.R, seen));
        }
      }
      w.Close(); Console.WriteLine("Patron guardado en " + args[1]);
      return 0;
    }
    Console.WriteLine("Uso: PatternTool compare a.csv b.csv | PatternTool build salida.pattern a.csv b.csv ...");
    return 1;
  }
}
