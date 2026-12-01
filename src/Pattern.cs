// Aprendizaje del patron de Ranked a partir de las misiones grabadas por el bot (partidas/*.csv).
// Si las misiones se parecen lo suficiente (el juego repite las oleadas), construye un patron medio
// con lo que aparece en todas; si no, el bot juega por si mismo.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

static class PatternLearner {
  static CultureInfo CI = CultureInfo.InvariantCulture;
  const double Bin = 0.5, Near = 45;
  public const double MinSimilarity = 0.75;   // a partir de aqui se considera que el patron se repite

  // Fila: fase, t, tipo (0 bala, 1 enemigo), x, y, vx, vy, r
  public static List<double[]> LoadMission(string f) {
    var l = new List<double[]>();
    bool first = true;
    using (var fs = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
    using (var sr = new StreamReader(fs)) {
      string line;
      while ((line = sr.ReadLine()) != null) {
        if (first) { first = false; continue; }
        var p = line.Split(','); if (p.Length < 8) continue;
        double ty = p[2] == "enemy" ? 1 : p[2] == "bullet" ? 0 : -1;
        if (ty < 0) continue;
        double ph = double.Parse(p[0], CI); if (ph <= 0) continue;
        l.Add(new[] { ph, double.Parse(p[1], CI), ty, double.Parse(p[3], CI), double.Parse(p[4], CI), double.Parse(p[5], CI), double.Parse(p[6], CI), double.Parse(p[7], CI) });
      }
    }
    return l;
  }
  static Dictionary<long, List<double[]>> Index(List<double[]> l, double type) {
    var d = new Dictionary<long, List<double[]>>();
    foreach (var o in l) {
      if (o[2] != type) continue;
      long k = (long)o[0] * 100000 + (long)(o[1] / Bin);
      List<double[]> v; if (!d.TryGetValue(k, out v)) { v = new List<double[]>(); d[k] = v; }
      v.Add(o);
    }
    return d;
  }
  static bool Has(Dictionary<long, List<double[]>> idx, double[] o) {
    long k = (long)o[0] * 100000 + (long)(o[1] / Bin);
    for (long d = -1; d <= 1; d++) {
      List<double[]> v; if (!idx.TryGetValue(k + d, out v)) continue;
      foreach (var c in v) if (Math.Abs(c[3] - o[3]) < Near && Math.Abs(c[4] - o[4]) < Near) return true;
    }
    return false;
  }
  // Fraccion de enemigos de A que tambien aparecen en B (misma fase, mismo momento, mismo sitio)
  public static double Similarity(List<double[]> a, List<double[]> b) {
    var ib = Index(b, 1); int n = 0, hit = 0;
    foreach (var o in a) { if (o[2] != 1) continue; n++; if (Has(ib, o)) hit++; }
    return n > 0 ? (double)hit / n : 0;
  }
  // Analiza las misiones grabadas. Devuelve el patron si se repite (y la similitud media en 'sim').
  public static List<double[]> Learn(string dir, bool force, out double sim, out int missions) {
    sim = 0; missions = 0;
    if (dir == null || !Directory.Exists(dir)) return null;
    var files = new List<string>(Directory.GetFiles(dir, "partida_*.csv"));
    files.Sort(); if (files.Count > 6) files = files.GetRange(files.Count - 6, 6);   // las 6 mas recientes
    var runs = new List<List<double[]>>();
    foreach (var f in files) {
      try {
        var r = LoadMission(f);
        bool p1 = false, p2 = false; foreach (var o in r) { if (o[0] == 1) p1 = true; if (o[0] == 2) p2 = true; }
        if (p1 && r.Count > 2000) runs.Add(r);   // solo misiones con juego de verdad
      } catch { }
    }
    missions = runs.Count;
    if (runs.Count < 2) return null;
    double tot = 0; int pairs = 0;
    for (int i = 0; i < runs.Count; i++) for (int j = 0; j < runs.Count; j++) if (i != j) { tot += Similarity(runs[i], runs[j]); pairs++; }
    sim = tot / pairs;
    if (sim < MinSimilarity && !force) return null;
    // Patron: lo de la primera mision que aparece en todas las demas
    var idx = new List<Dictionary<long, List<double[]>>[]>();
    foreach (var r in runs) idx.Add(new[] { Index(r, 0), Index(r, 1) });
    var pat = new List<double[]>();
    foreach (var o in runs[0]) {
      bool all = true;
      for (int i = 1; i < runs.Count && all; i++) all = Has(idx[i][(int)o[2]], o);
      if (all) pat.Add(o);
    }
    return pat;
  }
}
