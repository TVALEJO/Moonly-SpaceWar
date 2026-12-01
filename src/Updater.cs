// Actualizacion automatica desde las Releases de GitHub.
// Mira la ultima Release publica; si es mas nueva que esta version descarga MoonlySpaceWar.exe,
// comprueba su huella SHA-256 (MoonlySpaceWar.exe.sha256 de la misma Release), cambia el .exe en uso
// por el nuevo (Windows deja renombrar un .exe que se esta ejecutando) y vuelve a abrir el panel.
using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

static class Updater {
  const string Api = "https://api.github.com/repos/TVALEJO/Moonly-SpaceWar/releases/latest";
  const string AssetName = "MoonlySpaceWar.exe";

  public class Info { public string Version, ExeUrl, ShaUrl; }

  static WebClient Client() {
    ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072;   // TLS 1.2 (GitHub no acepta menos)
    var w = new WebClient();
    w.Headers[HttpRequestHeader.UserAgent] = "MoonlySpaceWar-Updater";
    w.Headers[HttpRequestHeader.Accept] = "application/vnd.github+json";
    return w;
  }

  // Ultima Release publicada (null si no hay red o no hay .exe adjunto)
  public static Info Latest() {
    string json;
    using (var w = Client()) json = w.DownloadString(Api);
    var tag = Regex.Match(json, "\"tag_name\"\\s*:\\s*\"v?([0-9]+\\.[0-9]+\\.[0-9]+)\"");
    if (!tag.Success) return null;
    var info = new Info { Version = tag.Groups[1].Value };
    foreach (Match m in Regex.Matches(json, "\"browser_download_url\"\\s*:\\s*\"([^\"]+)\"")) {
      string u = m.Groups[1].Value;
      if (u.EndsWith("/" + AssetName, StringComparison.OrdinalIgnoreCase)) info.ExeUrl = u;
      if (u.EndsWith("/" + AssetName + ".sha256", StringComparison.OrdinalIgnoreCase)) info.ShaUrl = u;
    }
    return info.ExeUrl == null ? null : info;
  }

  // a > b ? 1 : a < b ? -1 : 0  (versiones x.y.z)
  public static int Compare(string a, string b) {
    var pa = a.Split('.'); var pb = b.Split('.');
    for (int i = 0; i < 3; i++) {
      int x = i < pa.Length ? int.Parse(pa[i]) : 0, y = i < pb.Length ? int.Parse(pb[i]) : 0;
      if (x != y) return x > y ? 1 : -1;
    }
    return 0;
  }

  public static string ExePath { get { return Process.GetCurrentProcess().MainModule.FileName; } }

  // Descarga y verifica el .exe nuevo junto al actual (.new). Devuelve su ruta o lanza una excepcion.
  public static string Download(Info info) {
    string dest = ExePath + ".new";
    if (File.Exists(dest)) File.Delete(dest);
    using (var w = Client()) w.DownloadFile(info.ExeUrl, dest);
    byte[] head = new byte[2];
    using (var f = File.OpenRead(dest)) {
      if (f.Length < 100 * 1024 || f.Read(head, 0, 2) != 2 || head[0] != 'M' || head[1] != 'Z') { f.Close(); File.Delete(dest); throw new Exception("el archivo descargado no es un .exe válido"); }
    }
    if (info.ShaUrl != null) {
      string want;
      using (var w = Client()) want = w.DownloadString(info.ShaUrl).Trim().Split(' ', '\t')[0].ToLowerInvariant();
      string got;
      using (var sha = SHA256.Create()) using (var f = File.OpenRead(dest)) got = BitConverter.ToString(sha.ComputeHash(f)).Replace("-", "").ToLowerInvariant();
      if (want != got) { File.Delete(dest); throw new Exception("la huella SHA-256 no coincide con la de GitHub"); }
    }
    return dest;
  }

  // Cambia el .exe en uso por el nuevo y lo abre con los argumentos dados. Despues hay que cerrar este proceso.
  public static void Apply(string newExe, string args) {
    string exe = ExePath, old = exe + ".old";
    if (File.Exists(old)) File.Delete(old);
    File.Move(exe, old);
    try { File.Move(newExe, exe); }
    catch { File.Move(old, exe); throw; }   // si falla, se deja todo como estaba
    Process.Start(new ProcessStartInfo(exe, args) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(exe) });
  }

  // Al arrancar: borrar el .exe viejo de la actualizacion anterior
  public static void CleanOld() {
    string old = ExePath + ".old", tmp = ExePath + ".new";
    for (int i = 0; i < 10; i++) {
      try { if (File.Exists(old)) File.Delete(old); if (File.Exists(tmp)) File.Delete(tmp); return; }
      catch { System.Threading.Thread.Sleep(500); }
    }
  }
}
