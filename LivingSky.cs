// Living Sky: an animated desktop background. It never changes your Windows wallpaper setting.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

static class Win {
  [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int k);
  [StructLayout(LayoutKind.Sequential)] struct Throttle { public uint Version, Control, State; }
  [DllImport("kernel32.dll")] static extern bool SetProcessInformation(IntPtr p, int c, ref Throttle t, int n);
  // frames are tiny but must be on time: ask Windows 11 not to slow this process down as background work
  public static void FullSpeed() { try { var t = new Throttle { Version = 1, Control = 1, State = 0 }; SetProcessInformation(System.Diagnostics.Process.GetCurrentProcess().Handle, 4, ref t, 12); } catch (Exception) { } }
  public delegate bool EnumProc(IntPtr h, IntPtr l);
  [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
  [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
  [StructLayout(LayoutKind.Sequential)] public struct PT { public int X, Y; }
  [DllImport("user32.dll")] public static extern bool GetCursorPos(out PT p);
  [DllImport("user32.dll")] public static extern IntPtr WindowFromPoint(PT p);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string c, string n);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindowEx(IntPtr p, IntPtr a, string c, string n);
  [DllImport("user32.dll")] public static extern IntPtr SendMessageTimeout(IntPtr h, uint m, IntPtr w, IntPtr l, uint f, uint t, out IntPtr r);
  [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr a, int x, int y, int cx, int cy, uint f);
  [DllImport("user32.dll")] public static extern bool SetLayeredWindowAttributes(IntPtr h, uint k, byte a, uint f);
  [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
  [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
  [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
  [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc e, IntPtr l);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr h, System.Text.StringBuilder s, int n);
  [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr h, int i);
  [DllImport("user32.dll")] public static extern IntPtr GetDC(IntPtr h);
  [DllImport("user32.dll")] public static extern int ReleaseDC(IntPtr h, IntPtr d);
  [DllImport("user32.dll")] public static extern bool ValidateRect(IntPtr h, IntPtr r);
  [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int s);
  [DllImport("gdi32.dll")] public static extern IntPtr CreateCompatibleDC(IntPtr d);
  [DllImport("gdi32.dll")] public static extern IntPtr SelectObject(IntPtr d, IntPtr o);
  [DllImport("gdi32.dll")] public static extern bool BitBlt(IntPtr d, int x, int y, int w, int h, IntPtr s, int sx, int sy, uint r);
  [StructLayout(LayoutKind.Sequential)] public struct BMI { public int Size, W, H; public short Planes, Bits; public int Comp, Img, X, Y, Used, Imp, Col; }
  [DllImport("gdi32.dll")] public static extern IntPtr CreateDIBSection(IntPtr d, ref BMI b, uint u, out IntPtr p, IntPtr s, uint o);
}

class Star { public float Dim = 1, Age, Life, Mass, Hv; public float Z, B = 1, Px, Py, Pz, Ux, Uy, Uz; public int K, Mate = -1; public int W, H; public byte[] P; public float R, X, Y, V, Ph, Sp, Amp, Ox, Oy, Vx, Vy; public int Rx, Ry, Rw, Rh; }

class Meteor { public int[] T; public float X, Y, Dx, Dy, Speed, Dist, Len, S, Delay, Power; public int Rx, Ry, Rw, Rh; }
class Spark { public float X, Y, Vx, Vy, Age, Life; public int Rx, Ry, Rw, Rh; }

unsafe class Scene {
  const float Reach = 75, Push = 13;
  readonly List<Meteor> meteors = new List<Meteor>(); readonly List<Spark> sparks = new List<Spark>(); readonly Random luck = new Random(Guid.NewGuid().GetHashCode());
  int[] cloud, gcol; const int BS = 16; int bw, bh; bool[] live; double cloudAt = -9; double nextMeteor = -1; float mx = -999, my = -999, force; bool stirred;
  // mouse over the desktop: nearby stars move aside
  public void Mouse(bool on, float x, float y, float dt) { if (on) { if (force < .02f) { mx = x; my = y; } float a = Math.Min(1, dt * 14); mx += (x - mx) * a; my += (y - my) * a; } force += ((on ? 1 : 0) - force) * Math.Min(1, dt * 5); }
  public bool Busy { get { return Rush > 1 || stirred || earMoved || flares.Count > 0 || t0 - sweepAt < SweepLife || t0 - blastAt < BlastLife || meteors.Count > 0 || sparks.Count > 0; } }
  public void Launch(float delay, float power) {
    double a = (17 + luck.NextDouble() * 17) * Math.PI / 180; meteors.Add(new Meteor { T = Hues[luck.Next(5)], X = W * (.74f + (float)luck.NextDouble() * .3f), Y = H * (-.04f + (float)luck.NextDouble() * .3f), Dx = -(float)Math.Cos(a), Dy = (float)Math.Sin(a),
      Speed = W * (.27f + (float)luck.NextDouble() * .17f), Dist = W * (.38f + (float)luck.NextDouble() * .2f), Len = W * (.12f + (float)luck.NextDouble() * .08f), Delay = delay, Power = power });
  }
  // tail colours: aqua, rose, gold, violet, blue
  static readonly int[][] Hues = { new[] { 70, 235, 190 }, new[] { 255, 95, 135 }, new[] { 255, 180, 80 }, new[] { 165, 125, 255 }, new[] { 95, 180, 255 } };
  // several meteors travelling together, almost parallel, each with its own colour
  public void Group(int n) {
    int h = luck.Next(5); Launch(0, .8f + .2f * (float)luck.NextDouble()); var a = meteors[meteors.Count - 1]; a.X = W * (.82f + .14f * (float)luck.NextDouble()); a.Y = H * (.1f + .15f * (float)luck.NextDouble()); a.T = Hues[h];
    for (int i = 1; i < n; i++) {
      Launch(.12f + .75f * (float)luck.NextDouble(), .5f + .4f * (float)luck.NextDouble()); var m = meteors[meteors.Count - 1]; double w = (luck.NextDouble() - .5) * .07, c = Math.Cos(w), s = Math.Sin(w); float side = (i % 2 == 0 ? -1 : 1) * W * (.022f + .03f * (float)luck.NextDouble()) * ((i + 1) / 2), along = W * .09f * (float)(luck.NextDouble() - .3);
      m.Dx = (float)(a.Dx * c - a.Dy * s); m.Dy = (float)(a.Dx * s + a.Dy * c); m.X = a.X - a.Dy * side - a.Dx * along; m.Y = a.Y + a.Dx * side - a.Dy * along; m.Speed = a.Speed * (.88f + .24f * (float)luck.NextDouble()); m.Dist = a.Dist * (.75f + .3f * (float)luck.NextDouble()); m.T = Hues[(h + i) % 5];
    }
  }
  void Restore(int* f, int* b, int rx, int ry, int rw, int rh) { for (int y = ry; y < ry + rh; y++) for (int x = rx; x < rx + rw; x++) f[y * W + x] = b[y * W + x]; }
  void DrawMeteors(int* f, byte* m, double t, float dt) {
    // rare and unpredictable: from 40 s to several minutes apart, sometimes faint, sometimes clear
    MeteorTime(t);
    for (int n = meteors.Count - 1; n >= 0; n--) {
      var q = meteors[n]; q.Rw = 0; if (q.Delay > 0) { q.Delay -= dt; continue; }
      q.S += q.Speed * dt; float life = q.S / q.Dist; if (life >= 1) { meteors.RemoveAt(n); continue; }
      float env = (float)Math.Sin(Math.PI * Math.Pow(life, .75)) * q.Power, len = Math.Max(6, Math.Min(q.S, q.Len)), hx = q.X + q.Dx * q.S, hy = q.Y + q.Dy * q.S, tx = hx - q.Dx * len, ty = hy - q.Dy * len;
      int x0 = Math.Max(0, (int)Math.Min(hx, tx) - 18), x1 = Math.Min(W, (int)Math.Max(hx, tx) + 19), y0 = Math.Max(0, (int)Math.Min(hy, ty) - 18), y1 = Math.Min(H, (int)Math.Max(hy, ty) + 19);
      if (x1 <= x0 || y1 <= y0) continue; q.Rx = x0; q.Ry = y0; q.Rw = x1 - x0; q.Rh = y1 - y0;
      for (int y = y0; y < y1; y++) for (int x = x0; x < x1; x++) {
        int i = y * W + x, a = m[i]; if (a == 0) continue; float px = hx - x, py = hy - y, u = px * q.Dx + py * q.Dy, d = Math.Abs(px * q.Dy - py * q.Dx), v = 0, h = 0, rr = px * px + py * py;
        if (d < 7 && u > 0 && u < len) { float k = 1 - u / len, w = .55f + 1.25f * k; v = k * k * (float)Math.Exp(-d * d / (2 * w * w)); }
        if (rr < 324) h = .95f * (float)Math.Exp(-rr / 7) + .30f * (float)Math.Exp(-rr / 70);
        float e = (v + h) * env * a / 255; if (e < .004f) continue; float c = u > 0 ? Math.Min(1, u / len) : 0; e *= 1 + .45f * Math.Min(1, c * 3);
        float j = Math.Min(1, c * 2.6f), l = 1 - j; if (rr > 14 && c < .15f) { float z = Math.Min(.55f, (rr - 14) / 90); if (z > j) { j = z; l = 1 - z; } }
        f[i] = Add(f[i], (int)(e * (255 * l + q.T[0] * j)), (int)(e * (246 * l + q.T[1] * j)), (int)(e * (222 * l + q.T[2] * j)));
      }
      if (luck.NextDouble() < dt * (q.Speed < W * .1f ? 4 : 26) * env) sparks.Add(new Spark { X = hx, Y = hy, Vx = q.Dx * q.Speed * .12f + (float)(luck.NextDouble() - .5) * 26, Vy = q.Dy * q.Speed * .12f + (float)(luck.NextDouble() - .5) * 26, Life = .5f + (float)luck.NextDouble() * .8f });
    }
    for (int n = sparks.Count - 1; n >= 0; n--) {
      var p = sparks[n]; p.Age += dt; p.Rw = 0; if (p.Age >= p.Life) { sparks.RemoveAt(n); continue; } p.X += p.Vx * dt; p.Y += p.Vy * dt; p.Vx *= 1 - dt; p.Vy += 9 * dt;
      int x0 = Math.Max(0, (int)p.X - 2), y0 = Math.Max(0, (int)p.Y - 2), x1 = Math.Min(W, (int)p.X + 4), y1 = Math.Min(H, (int)p.Y + 4); if (x1 <= x0 || y1 <= y0) continue; p.Rx = x0; p.Ry = y0; p.Rw = x1 - x0; p.Rh = y1 - y0; float g = 1 - p.Age / p.Life;
      for (int y = y0; y < y1; y++) for (int x = x0; x < x1; x++) { int i = y * W + x; float dx = x - p.X, dy = y - p.Y, e = g * .85f * (float)Math.Exp(-(dx * dx + dy * dy) / 1.1f) * m[i]; f[i] = Add(f[i], (int)e, (int)(e * .93f), (int)(e * .75f)); }
    }
  }
  public readonly int W, H; readonly int[] bg; readonly byte[] mask; readonly List<Star> stars = new List<Star>();
  readonly int nx, ny, nw, nh; readonly short[] neb; readonly int[] cxA, cyA, cxB, cyB;
  public string CatShare { get { if (runs == null) return "-"; int c = 0, z = 0; for (int i = 0; i < runs.Length; i += 3) c += runs[i + 2] - runs[i + 1]; for (int y = 0; y < H; y++) z += sr[y] - sl[y]; return c + "/" + z; } }
  public string LiveShare { get { int c = 0; foreach (bool z in live) if (z) c++; return c + "/" + live.Length; } }
  public int StarCount { get { return stars.Count; } }

  public Scene(string file, int w, int h) {
    W = w; H = h; int n = w * h; int[] px = new int[n]; float sc, oy, ox; bool casque;
    using (var src = new Bitmap(file)) using (var b = new Bitmap(w, h, PixelFormat.Format32bppRgb)) {
      casque = src.Width == 1536; sc = Math.Max((float)w / src.Width, (float)h / src.Height);
      ox = (w - src.Width * sc) / 2; oy = 0; // aligned to the top so the ears are never cropped
      using (var g = Graphics.FromImage(b)) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.DrawImage(src, ox, oy, src.Width * sc, src.Height * sc); }
      var d = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
      Marshal.Copy(d.Scan0, px, 0, n); b.UnlockBits(d);
    }
    var c = new float[3][]; for (int k = 0; k < 3; k++) { c[k] = new float[n]; for (int i = 0; i < n; i++) c[k][i] = (px[i] >> (16 - 8 * k)) & 255; }
    // 1. the cat = large red, cream or black areas
    var raw = new bool[n]; for (int i = 0; i < n; i++) raw[i] = c[0][i] > 105 || (casque && c[0][i] + c[1][i] + c[2][i] < 58);
    var fg = new bool[n];
    foreach (var comp in Components(raw)) {
      int x0 = w, x1 = 0, y0 = h, y1 = 0; foreach (int i in comp) { int x = i % w, y = i / w; if (x < x0) x0 = x; if (x > x1) x1 = x; if (y < y0) y0 = y; if (y > y1) y1 = y; }
      float mx = ((x0 + x1) / 2f - ox) / sc, my = ((y0 + y1) / 2f - oy) / sc; int big = Math.Max(x1 - x0, y1 - y0) + 1;
      bool whisk = !casque ? (mx > 732 && mx < 818 && my > 195 && my < 378) || (mx > 405 && mx < 518 && my > 45 && my < 150) : (mx > 740 && mx < 838 && my > 205 && my < 390) || (mx > 405 && mx < 515 && my > 50 && my < 160);
      if (comp.Count > 250 || big > 16 || whisk) foreach (int i in comp) fg[i] = true;
    }
    // headphones: almost as dark as the sky, so outlined by hand
    using (var gp = new GraphicsPath()) {
      int[] z = !casque ? new[] { 258,518, 330,508, 480,553, 590,610, 640,645, 615,710, 560,692, 385,602, 300,572, 240,582 } : new[] { 130,298, 88,335, 78,440, 150,492, 185,540, 200,610, 430,625, 475,560, 480,440, 435,340, 340,318, 200,335 }; var pt = new PointF[z.Length / 2];
      for (int i = 0; i < pt.Length; i++) pt[i] = new PointF(z[2 * i] * sc + ox, z[2 * i + 1] * sc + oy); gp.AddPolygon(pt);
      using (var hb = new Bitmap(w, h, PixelFormat.Format32bppRgb)) { using (var g = Graphics.FromImage(hb)) g.FillPath(Brushes.White, gp); var hd = hb.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb); int* hp = (int*)hd.Scan0; for (int i = 0; i < n; i++) if ((hp[i] & 255) > 0) fg[i] = true; hb.UnlockBits(hd); }
    }
    fg = Dilate(fg, casque ? 3 : 4);
    var sky = new bool[n]; var q = new Stack<int>();
    foreach (var s in new[] { new[] { 1500, 500 }, new[] { 700, 800 }, new[] { 40, 300 }, new[] { 60, 600 } }) { int x = (int)(s[0] * sc + ox), y = (int)(s[1] * sc + oy); if (x >= 0 && x < w && y >= 0 && y < h && !fg[y * w + x]) q.Push(y * w + x); }
    while (q.Count > 0) { int i = q.Pop(); if (sky[i] || fg[i]) continue; sky[i] = true; int x = i % w; if (x > 0) q.Push(i - 1); if (x < w - 1) q.Push(i + 1); if (i >= w) q.Push(i - w); if (i < n - w) q.Push(i + w); }
    mask = new byte[n]; var mf = new float[n]; for (int i = 0; i < n; i++) mf[i] = sky[i] ? 255 : 0; mf = Blur(mf, null, 1); for (int i = 0; i < n; i++) mask[i] = sky[i] ? (byte)mf[i] : (byte)0;
    // 2. the stars: small dots brighter than their surroundings
    var bl = Blur(c[0], sky, 7); var hot = new bool[n]; for (int i = 0; i < n; i++) hot[i] = sky[i] && c[0][i] > bl[i] + 9;
    var star = new bool[n]; var found = new List<List<int>>();
    foreach (var comp in Components(hot)) { float m = 0; int top = comp[0]; foreach (int i in comp) if (c[0][i] - bl[i] > m) { m = c[0][i] - bl[i]; top = i; } if (m > 26 && c[0][top] > c[1][top] * .85f && comp.Count < 260) { found.Add(comp); foreach (int i in comp) star[i] = true; } }
    star = Dilate(star, 1); var ok = new bool[n]; for (int i = 0; i < n; i++) ok[i] = sky[i] && !star[i];
    var clean = new float[3][]; for (int k = 0; k < 3; k++) { var near = Blur(c[k], ok, 5); var far = Blur(c[k], ok, 16); clean[k] = (float[])c[k].Clone(); for (int i = 0; i < n; i++) if (star[i] && sky[i]) clean[k][i] = near[i] >= 0 ? near[i] : far[i] >= 0 ? far[i] : c[k][i]; }
    var rnd = new Random(7); int skyN = 0; foreach (bool b in sky) if (b) skyN++;
    foreach (var comp in found) {
      int x0 = w, x1 = 0, y0 = h, y1 = 0; foreach (int i in comp) { int x = i % w, y = i / w; x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y); }
      int lg = Math.Max(x1 - x0, y1 - y0) + 1; if (lg > 5 && comp.Count < lg * lg * .45f) continue; // a stroke, not a star
      x0 = Math.Max(0, x0 - 1); y0 = Math.Max(0, y0 - 1); x1 = Math.Min(w - 1, x1 + 1); y1 = Math.Min(h - 1, y1 + 1);
      var s = new Star { W = x1 - x0 + 1, H = y1 - y0 + 1, X = x0, Y = y0 }; s.P = new byte[s.W * s.H * 3];
      for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) { int i = y * w + x; if (star[i]) for (int k = 0; k < 3; k++) s.P[((y - y0) * s.W + x - x0) * 3 + k] = (byte)Math.Max(0, Math.Min(255, c[k][i] - clean[k][i] + clean[k][i] * Math.Max(0, Math.Min(1, (c[0][i] - clean[0][i]) / (250 - clean[0][i]))))); }
      Motion(s, rnd); stars.Add(s);
    }
    // stars hidden behind the cat, so the sky does not empty while it drifts
    int real = stars.Count, extra = skyN > 0 ? (int)((long)real * (n - skyN) / skyN) : 0;
    for (int e = 0; e < extra && real > 0; e++) { int i; int guard = 0; do i = rnd.Next(n); while (sky[i] && ++guard < 200); var m = stars[rnd.Next(real)]; var s = new Star { W = m.W, H = m.H, P = m.P, X = i % w, Y = i / w }; Motion(s, rnd); stars.Add(s); }
    // 3. the nebula, separated from the smooth sky
    var z4 = casque ? new[] { 900, 425, 1450, 765 } : new[] { 940, 380, 1580, 730 };
    nx = Math.Max(0, (int)(z4[0] * sc + ox)); ny = Math.Max(0, (int)(z4[1] * sc + oy)); nw = Math.Min(w, (int)(z4[2] * sc + ox)) - nx; nh = Math.Min(h, (int)(z4[3] * sc + oy)) - ny;
    neb = new short[nw * nh * 3]; float fe = 26;
    var fits = new float[3][]; for (int k = 0; k < 3; k++) fits[k] = Gradient(clean[k], ok);
    var roseMap = new float[nw * nh]; var pres = new float[n]; for (int i = 0; i < n; i++) pres[i] = Math.Max(Math.Abs(clean[0][i] - fits[0][i]), Math.Abs(clean[1][i] - fits[1][i])); pres = Blur(pres, sky, 7); pres = Blur(pres, sky, 4);
    for (int k = 0; k < 3; k++) {
      var fit = fits[k];
      for (int y = 0; y < nh; y++) for (int x = 0; x < nw; x++) {
        float dl = Math.Min(x, y); if (nx + nw < w) dl = Math.Min(dl, nw - 1 - x); if (ny + nh < h) dl = Math.Min(dl, nh - 1 - y); dl = Math.Min(1, dl / fe); float t = dl * dl * (3 - 2 * dl);
        int i = (ny + y) * w + nx + x; float pr = Math.Max(0, Math.Min(1, (pres[i] - 4.5f) / 6)); float diff = (clean[k][i] - fit[i]) * t * pr * pr * (3 - 2 * pr); float rose = clean[0][i] - fits[0][i] > (clean[1][i] - fits[1][i]) + 2 ? 2f : 1; if (k == 0) roseMap[y * nw + x] = rose; neb[(y * nw + x) * 3 + k] = (short)(diff * 16 * roseMap[y * nw + x]); clean[k][i] -= diff;
      }
    }
    string cf = Path.Combine(Path.GetDirectoryName(file), "cat.png");
    if (!casque && File.Exists(cf)) {
      var wide = Dilate(fg, 9); for (int i = 0; i < n; i++) wide[i] |= !sky[i]; var soft = new float[n]; for (int i = 0; i < n; i++) soft[i] = wide[i] ? 1 : 0; soft = Blur(soft, null, 3);
      for (int k = 0; k < 3; k++) for (int i = 0; i < n; i++) if (soft[i] > 0) { float z = wide[i] ? 1 : soft[i]; clean[k][i] = clean[k][i] * (1 - z) + (fits[k][i] + (float)(rnd.NextDouble() - .5) * 2) * z; }
      for (int k = 0; k < 3; k++) for (int i = 0; i < n; i++) clean[k][i] = fits[k][i] + (float)(rnd.NextDouble() - .5) * 1.6f; // the fixed dots of the drawing are removed
      for (int i = 0; i < n; i++) mask[i] = 255; LoadCat(cf, sc, ox, oy); Sky(rnd);
    }
    bw = (nw + BS - 1) / BS; bh = (nh + BS - 1) / BS; live = new bool[bw * bh];
    for (int y = 0; y < nh; y++) for (int x = 0; x < nw; x++) { int j = (y * nw + x) * 3; if (Math.Abs((int)neb[j]) + Math.Abs((int)neb[j + 1]) + Math.Abs((int)neb[j + 2]) < 16) continue; for (int v = Math.Max(0, y / BS - 1); v <= Math.Min(bh - 1, y / BS + 1); v++) for (int u = Math.Max(0, x / BS - 1); u <= Math.Min(bw - 1, x / BS + 1); u++) live[v * bw + u] = true; }
    bg = new int[n]; for (int i = 0; i < n; i++) bg[i] = (B(clean[0][i]) << 16) | (B(clean[1][i]) << 8) | B(clean[2][i]);
    cloud = new int[nw * nh]; for (int y = 0; y < nh; y++) Array.Copy(bg, (ny + y) * w + nx, cloud, y * nw, nw); gcol = new int[nw]; cxA = new int[nh]; cyA = new int[nh]; cxB = new int[nw]; cyB = new int[nw]; if (cat != null) GasInit();
  }
  // cloudless sky gradient: degree 3 polynomial, outliers rejected
  float[] Gradient(float[] v, bool[] ok) {
    const int T = 10; var p = new double[T]; var o = new float[v.Length]; var q = new double[T]; double lim = 1e9;
    for (int pass = 0; pass < 7; pass++) {
      var A = new double[T, T + 1];
      for (int y = 0; y < H; y += 4) for (int x = 0; x < W; x += 4) { int i = y * W + x; if (!ok[i]) continue; Terms(q, x, y); double e = v[i]; for (int j = 0; j < T; j++) e -= p[j] * q[j]; if (pass > 0 && (e > lim || e < -lim * 1.6)) continue; for (int j = 0; j < T; j++) { for (int l = 0; l < T; l++) A[j, l] += q[j] * q[l]; A[j, T] += q[j] * v[i]; } }
      for (int j = 0; j < T; j++) { A[j, j] += 1e-6; int b = j; for (int l = j + 1; l < T; l++) if (Math.Abs(A[l, j]) > Math.Abs(A[b, j])) b = l; for (int l = 0; l <= T; l++) { double z = A[j, l]; A[j, l] = A[b, l]; A[b, l] = z; } for (int l = 0; l < T; l++) if (l != j) { double g = A[l, j] / A[j, j]; for (int u = j; u <= T; u++) A[l, u] -= g * A[j, u]; } }
      for (int j = 0; j < T; j++) p[j] = A[j, T] / A[j, j]; lim = pass == 0 ? 14 : Math.Max(4, lim * .75);
    }
    for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) { Terms(q, x, y); double e = 0; for (int j = 0; j < T; j++) e += p[j] * q[j]; o[y * W + x] = (float)e; }
    return o;
  }
  void Terms(double[] q, int x, int y) { double a = 2.0 * x / W - 1, b = 2.0 * y / H - 1; q[0] = 1; q[1] = a; q[2] = b; q[3] = a * a; q[4] = a * b; q[5] = b * b; q[6] = a * a * a; q[7] = a * a * b; q[8] = a * b * b; q[9] = b * b * b; }
  // ---- gas texture: 3D noise where time is the third dimension ----
  static readonly byte* pm = Perm(); static readonly float* gv = Grads();
  static byte* Perm() { var p = (byte*)Marshal.AllocHGlobal(1024); var r = new Random(41); for (int i = 0; i < 256; i++) p[i] = (byte)i; for (int i = 255; i > 0; i--) { int j = r.Next(i + 1); byte z = p[i]; p[i] = p[j]; p[j] = z; } for (int i = 256; i < 1024; i++) p[i] = p[i & 255]; return p; }
  static float* Grads() { var g = (float*)Marshal.AllocHGlobal(4 * 48); int[] v = { 1,1,0, -1,1,0, 1,-1,0, -1,-1,0, 1,0,1, -1,0,1, 1,0,-1, -1,0,-1, 0,1,1, 0,-1,1, 0,1,-1, 0,-1,-1, 1,1,0, -1,1,0, 0,-1,1, 0,-1,-1 }; for (int i = 0; i < 48; i++) g[i] = v[i]; return g; }
  static float N3(float x, float y, float z) {
    int i = (int)x, j = (int)y, k = (int)z; if (x < i) i--; if (y < j) j--; if (z < k) k--; x -= i; y -= j; z -= k; i &= 255; j &= 255; k &= 255;
    float u = x * x * x * (x * (x * 6 - 15) + 10), v = y * y * y * (y * (y * 6 - 15) + 10), w = z * z * z * (z * (z * 6 - 15) + 10), X = x - 1, Y = y - 1, Z = z - 1; byte* p = pm; int a = p[i] + j, b = p[i + 1] + j, aa = p[a] + k, ab = p[a + 1] + k, ba = p[b] + k, bb = p[b + 1] + k;
    float* g = gv + (p[aa] & 15) * 3; float n0 = g[0] * x + g[1] * y + g[2] * z; g = gv + (p[ba] & 15) * 3; n0 += u * (g[0] * X + g[1] * y + g[2] * z - n0);
    g = gv + (p[ab] & 15) * 3; float n1 = g[0] * x + g[1] * Y + g[2] * z; g = gv + (p[bb] & 15) * 3; n1 += u * (g[0] * X + g[1] * Y + g[2] * z - n1); n0 += v * (n1 - n0);
    g = gv + (p[aa + 1] & 15) * 3; float m0 = g[0] * x + g[1] * y + g[2] * Z; g = gv + (p[ba + 1] & 15) * 3; m0 += u * (g[0] * X + g[1] * y + g[2] * Z - m0);
    g = gv + (p[ab + 1] & 15) * 3; n1 = g[0] * x + g[1] * Y + g[2] * Z; g = gv + (p[bb + 1] & 15) * 3; n1 += u * (g[0] * X + g[1] * Y + g[2] * Z - n1); m0 += v * (n1 - m0);
    return n0 + w * (m0 - n0);
  }
  const int GC_ = 3, Bands = 8; const double GP = 1.0; double bandAt = -9; float[] nd = new float[9], ne = new float[9]; int gw, gh, gRow, band; int[] bg0, ga, gb; short[] gA, gB, gC; double gT = -1e9; byte[] dith;
  static float Sm(float v) { return v <= 0 ? 0 : v >= 1 ? 1 : v * v * (3 - 2 * v); }
  // slow camera drift: near stars slide more than far ones
  float camX, camY; void Camera(double t) { float u = W / 1366f; camX = u * (float)(26 * Math.Sin(t * .0131) + 11 * Math.Sin(t * .0297 + 1.7)); camY = u * (float)(13 * Math.Sin(t * .0107 + .8) + 6 * Math.Sin(t * .0253 + 2.9)); }
  void GasInit() {
    gw = W / GC_ + 2; gh = H / GC_ + 2; bg0 = (int[])bg.Clone(); gA = new short[gw * gh * 3]; gB = new short[gw * gh * 3]; gC = new short[gw * gh * 3]; ga = new int[gh]; gb = new int[gh]; dith = new byte[16384]; var r = new Random(5); for (int i = 0; i < 16384; i++) dith[i] = (byte)r.Next(16);
    for (int i = 0; i < bg0.Length; i++) { int c = bg0[i]; bg0[i] = ((c >> 16) * 62 / 100 << 16) | ((c >> 8 & 255) * 62 / 100 << 8) | (c & 255) * 70 / 100; }
    for (int y = 0; y < gh; y++) { int a = 0, b = W; for (int j = Math.Max(0, y * GC_ - 6); j <= Math.Min(H - 1, y * GC_ + 6); j++) { if (or_[j] <= ol[j]) { a = W; break; } a = Math.Max(a, ol[j]); b = Math.Min(b, or_[j]); } ga[y] = (a + 6) / GC_ + 1; gb[y] = (b - 6) / GC_ - 1; }
    UniInit();
  }
  // ---- a tiny universe: only the laws are set, never the events ----
  // gas: self-gravity + turbulence + stellar wind; where it gets too dense, it collapses into a star;
  // a heavy star lives briefly and explodes, and its gas returns to the sky. Total mass is conserved.
  const float MC = 12, MG = 120; int mw, mh; float[][] F; float[] r1, g1, g2, g3, Vx, Vy; const int Modes = 16; int[] mkx = new int[Modes], mky = new int[Modes]; float[] mam = new float[Modes]; double[] mph = new double[Modes], mom = new double[Modes]; double ut, Mgas; public static int Warm = 300; bool quiet; public int births, blasts, fades;
  const float Grav = 9, Press = 1.3f, Dense = .95f;
  byte[] hid; public int seenBlasts;
  void Hide() { hid = new byte[mw * mh]; float u = W / 1366f; for (int y = 0; y < mh; y++) for (int x = 0; x < mw; x++) { int c = 0, t = 0, off = 0; for (int b = -1; b <= 1; b++) for (int a = -1; a <= 1; a++) { int X = (int)(((x + a * .8f) * MC - MG) * u), Y = (int)(((y + b * .8f) * MC - MG) * u); t++; if (X < 0 || Y < 0 || X >= W || Y >= H) { off++; continue; } if (cat != null && (uint)cat[Y * W + X] >> 24 > 200) c++; } hid[y * mw + x] = (byte)(off > 0 ? 2 : c == t ? 1 : 0); } }
  bool[] born; void Open() { born = new bool[mw * mh]; for (int y = 4; y < mh - 4; y++) for (int x = 4; x < mw - 4; x++) { bool ok = true; for (int b = -4; b <= 4 && ok; b++) for (int a = -4; a <= 4; a++) if (a * a + b * b <= 17 && (hid[(y + b) * mw + x + a] != 0 || !Seen(((x + a) * MC - MG) * W / 1366f, ((y + b) * MC - MG) * W / 1366f))) { ok = false; break; } born[y * mw + x] = ok; } }
  bool Seen(float X, float Y) { int x = (int)X, y = (int)Y; return x >= 0 && y >= 0 && x < W && y < H && (cat == null || (uint)cat[y * W + x] >> 24 < 128); }
  public static float HG = .3f, HP = 0, BR = .0002f, Cool = 600, LR = .6f, HT = .008f, EV = .003f;
  void UniInit() {
    mw = (int)((1366 + 2 * MG) / MC); mh = (int)((H * 1366f / W + 2 * MG) / MC); int n = mw * mh; F = new float[7][]; for (int k = 0; k < 7; k++) F[k] = new float[n]; r1 = new float[n]; g1 = new float[n]; g2 = new float[n]; g3 = new float[n]; Vx = new float[n]; Vy = new float[n];
    for (int k = 0; k < Modes; k++) { do { mkx[k] = luck.Next(-6, 7); mky[k] = luck.Next(-4, 5); } while (mkx[k] * mkx[k] + mky[k] * mky[k] < 2); double ka = mkx[k] * 6.283 / mw, kb = mky[k] * 6.283 / mh, l = Math.Sqrt(ka * ka + kb * kb); mam[k] = (float)(.62 * Math.Pow(.16 / Math.Max(.08, l), .6) / l); mph[k] = luck.NextDouble() * 6.283; mom[k] = (luck.Next(2) * 2 - 1) * (.008 + .022 * luck.NextDouble()); }
    ut = luck.NextDouble() * 50000; float a = (float)luck.NextDouble() * 200; double sum = 0;
    for (int y = 0; y < mh; y++) for (int x = 0; x < mw; x++) { int i = y * mw + x; float v = .30f + .55f * N3(x / 11f + a, y / 11f, a) + .3f * N3(x / 5f, y / 5f + a, a); F[0][i] = Math.Max(.02f, v); sum += F[0][i]; F[1][i] = Sm(.35f + 1.5f * N3(x / 14f, y / 14f - a, a + 9)); F[2][i] = Sm(.1f + 1.2f * N3(x / 14f - a, y / 14f, a + 31)); }
    Hide(); Open(); int open = 0; for (int i = 0; i < n; i++) if (hid[i] != 1) open++; else { sum -= F[0][i]; F[0][i] = 0; }
    Mgas = .30 * open; float z = (float)(Mgas / sum); for (int i = 0; i < n; i++) F[0][i] *= z;
    quiet = true; for (int i = 0; i < Warm; i++) Uni(1); quiet = false; births = blasts = fades = seenBlasts = 0;
  }
  void Box(float[] a, float[] o, int R) { // sliding average, periodic edges
    float q = 1f / (2 * R + 1); for (int y = 0; y < mh; y++) { int w = y * mw; float s = 0; for (int x = -R; x <= R; x++) s += a[w + (x + mw) % mw]; for (int x = 0; x < mw; x++) { g2[w + x] = s * q; int p = x + R + 1, m = x - R; s += a[w + (p >= mw ? p - mw : p)] - a[w + (m < 0 ? m + mw : m)]; } }
    for (int x = 0; x < mw; x++) { float s = 0; for (int y = -R; y <= R; y++) s += g2[(y + mh) % mh * mw + x]; for (int y = 0; y < mh; y++) { o[y * mw + x] = s * q; int p = y + R + 1, m = y - R; s += g2[(p >= mh ? p - mh : p) * mw + x] - g2[(m < 0 ? m + mh : m) * mw + x]; } }
  }
  void Uni(float dt) {
    ut += dt; float T = (float)ut; int n = mw * mh; var r = F[0]; Box(r, g1, 4); Box(g1, g1, 3); Box(g1, g3, 13); for (int i = 0; i < n; i++) g1[i] -= LR * g3[i]; Box(r, g3, 1);
    // currents: a sum of waves that wrap around the edges, each drifting at its own pace (divergence-free)
    Array.Clear(Vx, 0, n); Array.Clear(Vy, 0, n); fixed (float* px = Vx) fixed (float* py = Vy) for (int k = 0; k < Modes; k++) {
      double a = mkx[k] * 6.2831853 / mw, b = mky[k] * 6.2831853 / mh, ph = mph[k] + ut * mom[k] + .8 * Math.Sin(ut * mom[k] * .37 + k), ca = Math.Cos(a), sa = Math.Sin(a); float mxv = mam[k] * (float)b, myv = -mam[k] * (float)a, ra = (float)ca, rb = (float)sa;
      for (int y = 0; y < mh; y++) { double q = ph + b * y; float c = (float)Math.Cos(q), d = (float)Math.Sin(q); int w = y * mw; for (int x = 0; x < mw; x++) { px[w + x] += mxv * c; py[w + x] += myv * c; float z2 = c * ra - d * rb; d = d * ra + c * rb; c = z2; } } }
    float wx = 1.6f * N3(T / 260, 5.5f, 1.5f), wy = 1.2f * N3(T / 260, 9.5f, 7.5f);
    for (int y = 0; y < mh; y++) { int yu = (y == 0 ? mh - 1 : y - 1) * mw, yd = (y == mh - 1 ? 0 : y + 1) * mw, yc = y * mw; for (int x = 0; x < mw; x++) { int xl = x == 0 ? mw - 1 : x - 1, xr = x == mw - 1 ? 0 : x + 1, i = yc + x; float vx = wx + Vx[i], vy = wy + Vy[i];
      float ri = r[i], heat = F[1][i], gs = Grav * .5f * Math.Max(0, 1 - ri / 1.7f) * (1 - HG * heat), pp = Press * Math.Min(ri, 1.1f) * (1 + HP * heat), a = gs * (g1[yc + xr] - g1[yc + xl]) - pp * (g3[yc + xr] - g3[yc + xl]), b = gs * (g1[yd + x] - g1[yu + x]) - pp * (g3[yd + x] - g3[yu + x]), m = Math.Abs(a) + Math.Abs(b); if (m > 7) { a *= 7 / m; b *= 7 / m; }
      Vx[i] = vx + a + F[3][i]; Vy[i] = vy + b + F[4][i]; } }
    Pull(dt); float kd = dt / MC, du = (float)Math.Exp(-dt / 9), dd = (float)Math.Exp(-dt / 22), dc = (float)Math.Exp(-dt / Cool), db = (float)Math.Exp(-dt / 1000); double sum = 0;
    for (int k = 0; k < 7; k++) { var f = F[k]; var o = r1; fixed (float* fp = f) fixed (float* op = o) for (int y = 0; y < mh; y++) for (int x = 0; x < mw; x++) { int i = y * mw + x; float sx = x - Vx[i] * kd + mw, sy = y - Vy[i] * kd + mh; int ix = (int)sx, iy = (int)sy; float fx = sx - ix, fy = sy - iy; ix %= mw; iy %= mh; int jx = ix + 1 == mw ? 0 : ix + 1, a = iy * mw, b = (iy + 1 == mh ? 0 : iy + 1) * mw; float u = fp[a + ix], v = fp[b + ix]; u += fx * (fp[a + jx] - u); v += fx * (fp[b + jx] - v); op[i] = u + fy * (v - u); }
      if (k == 0) for (int y = 0; y < mh; y++) { int yu = (y == 0 ? mh - 1 : y - 1) * mw, yd = (y == mh - 1 ? 0 : y + 1) * mw; for (int x = 0; x < mw; x++) { int i = y * mw + x; float div = .5f * (Vx[y * mw + (x == mw - 1 ? 0 : x + 1)] - Vx[y * mw + (x == 0 ? mw - 1 : x - 1)] + Vy[yd + x] - Vy[yu + x]) * kd; o[i] = Math.Min(3, o[i] * Math.Max(.6f, Math.Min(1.5f, 1 - div))); sum += o[i]; } }
      else if (k == 1) for (int i = 0; i < n; i++) o[i] *= dc; else if (k == 2) for (int i = 0; i < n; i++) o[i] *= db; else if (k < 5) for (int i = 0; i < n; i++) o[i] *= du; else { var V = k == 5 ? Vx : Vy; for (int i = 0; i < n; i++) o[i] = (o[i] - V[i] * dt) * dd; }
      F[k] = o; r1 = f; }
    Relics(dt); r = F[0]; int open = 0; double left = 0; for (int i = 0; i < n; i++) if (hid[i] != 1) { float h1 = F[1][i]; r[i] *= 1 - Math.Min(.5f, dt * EV * h1 * h1); left += r[i]; open++; } float add = (float)((Mgas - left) / open), z = 1; if (add < 0) { z = (float)(Mgas / left); add = 0; } float dh = (float)Math.Exp(-dt / 12); int hot = -1; for (int i = 0; i < n; i++) { if (hid[i] == 1) { r[i] *= dh; continue; } r[i] = r[i] * z + add; F[1][i] *= 1 - Math.Min(.5f, add / (r[i] + .02f)); if (r[i] > .7f) F[1][i] += (1 - F[1][i]) * Math.Min(.5f, dt * HT * (r[i] - .7f)); // compressed gas heats up and turns red
      if (born[i] && r[i] > Dense && luck.NextDouble() < dt * BR * (Math.Min(1.8f, r[i]) - Dense) * Math.Max(0, 1 - 1.15f * F[1][i])) hot = i; }
    if (hot >= 0) Birth(hot % mw, hot / mw);
    for (int i = stars.Count - 1; i >= 0; i--) { var s = stars[i]; if (s.Life <= 0) break; s.Age += dt; s.Px += s.Ux * dt; s.Py += s.Uy * dt; Live(s, dt); if (s.Age >= s.Life) { Death(s); stars.RemoveAt(i); } }
  }
  // drops gas / radial wind, in cells, periodic edges
  void Stamp(float cx, float cy, float R, float mass, float col, float blue, float kick) {
    int q = (int)(R * 2.4f) + 1; double w = 0; for (int y = -q; y <= q; y++) for (int x = -q; x <= q; x++) w += Math.Exp(-(x * x + y * y) / (R * R)); int X = (int)Math.Floor(cx), Y = (int)Math.Floor(cy);
    for (int y = -q; y <= q; y++) for (int x = -q; x <= q; x++) { int i = ((Y + y) % mh + mh) % mh * mw + ((X + x) % mw + mw) % mw; float dx = X + x - cx, dy = Y + y - cy, d2 = dx * dx + dy * dy, g = (float)Math.Exp(-d2 / (R * R)); if (mass > 0) F[0][i] += (float)(mass * g / w); if (col > 0) F[1][i] += (1 - F[1][i]) * Math.Min(1, col * g); if (blue > 0) F[2][i] += (1 - F[2][i]) * Math.Min(1, blue * g); if (kick != 0) { float d = (float)Math.Sqrt(d2) + .01f, k = kick * d / R * g * 2.33f / d; F[3][i] += dx * k; F[4][i] += dy * k; } }
  }
  float Mx(Star s) { return (s.Px * 1366f / W + MG) / MC; } float My(Star s) { return (s.Py * 1366f / W + MG) / MC; }
  void Dress(Star s) { double m = s.Hv; s.W = s.H = 17; s.R = 1; s.Z = .5f; double am = 130 + 125 * m, cr = m > .6 ? .84 : 1, cg = m > .6 ? .93 : .84, cb = m > .6 ? 1 : .68; s.P = new byte[17 * 17 * 3]; Motion(s, luck); s.Amp *= .6f;
    for (int y = -8; y <= 8; y++) for (int x = -8; x <= 8; x++) { double d = x * x + y * y, e = am * Math.Exp(-d / (1.3 + .9 * m)) + (18 + 24 * m) * Math.Exp(-d / 13); int j = ((y + 8) * 17 + x + 8) * 3; s.P[j] = (byte)Math.Min(255, e * cr); s.P[j + 1] = (byte)Math.Min(255, e * cg); s.P[j + 2] = (byte)Math.Min(255, e * cb); }
  }
  void Birth(int cx, int cy) {
    births++; float R = 3.2f + 2 * (float)luck.NextDouble(), take = .2f + .5f * (float)luck.NextDouble(); double got = 0; int q = (int)(R * 2.4f) + 1, c = cy * mw + cx;
    for (int y = -q; y <= q; y++) for (int x = -q; x <= q; x++) { int i = (cy + y + mh) % mh * mw + (cx + x + mw) % mw; float g = take * F[0][i] * (float)Math.Exp(-(x * x + y * y) / (R * R)); F[0][i] -= g; got += g; }
    Mgas -= got; float u = W / 1366f; double m = Math.Min(1, got / 52); var s = new Star { W = 17, H = 17, R = 1, Mass = (float)got, Hv = (float)m, Px = (cx * MC - MG) * u, Py = (cy * MC - MG) * u, Pz = 0, Ux = Vx[c] * u * .6f, Uy = Vy[c] * u * .6f, Uz = (float)(luck.NextDouble() - .5) * 2 * u, Z = .5f, Dim = 0, K = -1 };
    // heavy = blue, hot, short-lived; light = orange and patient
    float sp = (float)Math.Sqrt(s.Ux * s.Ux + s.Uy * s.Uy) / (.03f * u); if (sp > 1) { s.Ux /= sp; s.Uy /= sp; }
    s.Life = (float)(900 * Math.Pow(Math.Max(.3, m), -1.8) * (.8 + .5 * luck.NextDouble())); Dress(s);
    stars.Add(s); if (Weights.Length < 400) Weights += s.Hv.ToString(" 0.00"); if (!quiet) flares.Add(new Flare { S = s, T0 = t0, Life = 9 + 5 * (float)m, Size = .8f + .6f * (float)m, Power = .8f });
  }
  // ---- what stars leave behind: 0 black hole, 1 pulsar, 2 planetary nebula, 3 neutron star pair ----
  const float HoleAt = .97f; public string Weights = "";
  class Relic { public int Kind, Seed; public float X, Y, Age, Life, Size, Tilt, Ph, Mass; public int Rx, Ry, Rw, Rh; public float[] N; }
  readonly List<Relic> relics = new List<Relic>(); public int nHole, nPulsar, nNeb, nPair, nMerge; float[] lens = new float[0];
  void Leave(int kind, float x, float y, float size, float mass) {
    var q = new Relic { Kind = kind, X = x, Y = y, Size = size, Mass = mass, Seed = luck.Next(9000), Tilt = (float)(luck.NextDouble() * 3.1416), Ph = (float)(luck.NextDouble() * 6.28) }; double r = .7 + .6 * luck.NextDouble();
    q.Life = (float)(r * (kind == 0 ? 4500 : kind == 1 ? 2400 : kind == 2 ? 540 : 1500)); relics.Add(q); if (kind == 0) nHole++; else if (kind == 1) nPulsar++; else if (kind == 2) nNeb++; else nPair++;
  }
  // the inspiral follows the gravitational wave law: separation ~ (time left)^(1/4)
  static float Gap(Relic q) { return 15 * (float)Math.Pow(Math.Max(0, 1 - q.Age / q.Life), .25); }
  void Relics(float dt) {
    for (int i = relics.Count - 1; i >= 0; i--) { var q = relics[i]; q.Age += dt; if (q.Age < q.Life) continue; relics.RemoveAt(i); if (q.Kind != 3) continue;
      nMerge++; Stamp((q.X * 1366f / W + MG) / MC, (q.Y * 1366f / W + MG) / MC, 5, 0, .3f, .5f, 14); if (!quiet) { Explode(t0, q.X + camX * .5f, q.Y + camY * .5f); bout = new[] { 255, 176, 64 }; bin = new[] { 120, 90, 230 }; } Leave(0, q.X, q.Y, .75f, q.Mass); }
  }
  // a black hole pulls nearby gas into a swirl and swallows what reaches the centre
  void Pull(float dt) {
    foreach (var q in relics) { if (q.Kind != 0) continue; float cx = (q.X * 1366f / W + MG) / MC, cy = (q.Y * 1366f / W + MG) / MC, w = Sm(q.Age / 60) * Sm((q.Life - q.Age) / 300) * q.Size; int R = 9, X = (int)cx, Y = (int)cy;
      for (int y = Math.Max(0, Y - R); y <= Math.Min(mh - 1, Y + R); y++) for (int x = Math.Max(0, X - R); x <= Math.Min(mw - 1, X + R); x++) { float dx = x - cx, dy = y - cy, d = (float)Math.Sqrt(dx * dx + dy * dy); if (d > R) continue; int i = y * mw + x; float g = w * 5f / (1 + d) * (1 - d / R); Vx[i] += (-dx * .7f - dy) / (d + .3f) * g; Vy[i] += (-dy * .7f + dx) / (d + .3f) * g; if (d < 1.3f) F[0][i] *= (float)Math.Exp(-dt * w / 25); } }
  }
  void DrawRelics(int* f, int* b, double t, float dt) {
    float u = W / 1366f;
    foreach (var q in relics) {
      q.Rw = q.Rh = 0; float x0 = q.X + camX * .5f, y0 = q.Y + camY * .5f, on = Sm(q.Age / 25) * (q.Kind == 3 ? 1 : Sm((q.Life - q.Age) / (q.Kind == 2 ? 240 : 300))); if (on <= .004f) continue;
      int R = (int)((q.Kind == 0 ? 64 * q.Size : q.Kind == 1 ? 34 : q.Kind == 2 ? 62 * q.Size : 30) * u) + 1, xa = Math.Max(0, (int)x0 - R), xb = Math.Min(W, (int)x0 + R + 1), ya = Math.Max(0, (int)y0 - R), yb = Math.Min(H, (int)y0 + R + 1); if (xb <= xa || yb <= ya) continue; q.Rx = xa; q.Ry = ya; q.Rw = xb - xa; q.Rh = yb - ya;
      float co = (float)Math.Cos(q.Tilt), si = (float)Math.Sin(q.Tilt);
      if (q.Kind == 0) Hole(f, b, q, x0, y0, R, xa, ya, xb, yb, on, co, si, t, u);
      else if (q.Kind == 1) { // pulsar: its spin slows down while two beams sweep through space
        q.Ph += dt * 6.283f / (3.2f + 4 * q.Age / q.Life); float c1 = (float)Math.Cos(q.Ph), bx1 = co * c1 - si * .45f * (float)Math.Sin(q.Ph), by1 = si * c1 + co * .45f * (float)Math.Sin(q.Ph), l = (float)Math.Sqrt(bx1 * bx1 + by1 * by1), fc = 1 - l, pulse = .55f + .75f * fc * fc * 2.2f; bx1 /= l; by1 /= l; float len = 24 * u * l;
        for (int y = ya; y < yb; y++) for (int x = xa; x < xb; x++) { float dx = x - x0, dy = y - y0, d = dx * dx + dy * dy, e = on * (200 * pulse * (float)Math.Exp(-d / 1.5f) + 42 * pulse * (float)Math.Exp(-d / 16)), al = Math.Abs(dx * bx1 + dy * by1), ac = dx * by1 - dy * bx1, wd = 1.1f + al * .09f, be = on * 46 * (float)(Math.Exp(-al / len * 2.2f) * Math.Exp(-ac * ac / (wd * wd))) * Math.Max(0, 1 - d / (R * R)); if (e + be < 1) continue; int i = y * W + x; f[i] = Add(f[i], (int)(e * .78f + be * .45f), (int)(e * .9f + be * .7f), (int)(e + be)); } }
      else if (q.Kind == 2) { // planetary nebula: a light star blows off its layers, teal inside, rose outside; a white dwarf stays at the centre
        int n = 2 * R + 1; if (q.N == null || q.N.Length != n * n) { q.N = new float[n * n]; for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) q.N[y * n + x] = (float)(.62 * Noise(x / 13.0 + q.Seed, y / 13.0) + .38 * Noise(x / 5.0, y / 5.0 + q.Seed)); }
        float rr = 44 * u * q.Size * (1 - (float)Math.Exp(-q.Age / 170)) + 2, wd = 2.5f * u + rr * .17f, amp = on * 120 * (.45f + .55f * (float)Math.Exp(-q.Age / 260));
        for (int y = ya; y < yb; y++) for (int x = xa; x < xb; x++) { float dx = x - x0, dy = y - y0, p = dx * co + dy * si, k = (-dx * si + dy * co) * 1.28f, d = (float)Math.Sqrt(p * p + k * k), no = q.N[(y - (int)y0 + R) * n + x - (int)x0 + R], z = (d * (1 + .16f * (no - .5f)) - rr) / wd; if (z > 3.2f) continue;
          float s1 = amp * (.25f + 1.1f * no) * (float)Math.Exp(-(z + .7f) * (z + .7f) * (z < -.7f ? .35f : 1)), s2 = amp * .85f * (.2f + 1.2f * no) * (float)Math.Exp(-(z - .75f) * (z - .75f) * 1.4f), c = on * 165 * (float)Math.Exp(-(dx * dx + dy * dy) / 1.3f); if (s1 + s2 + c < 1) continue; int i = y * W + x; f[i] = Add(f[i], (int)(s1 * .1f + s2 * .95f + c * .85f), (int)(s1 * .85f + s2 * .28f + c * .94f), (int)(s1 * .72f + s2 * .46f + c)); } }
      else { float a = Gap(q) * u; q.Ph += dt * 6.283f / 22 * (float)Math.Pow(15 * u / Math.Max(1.6f * u, a), 1.5); float c1 = (float)Math.Cos(q.Ph) * a * .5f, s1 = (float)Math.Sin(q.Ph) * a * .5f * .6f, ox = co * c1 - si * s1, oy = si * c1 + co * s1, hot = 1 + .5f * Sm((q.Age - q.Life + 60) / 60);
        for (int y = ya; y < yb; y++) for (int x = xa; x < xb; x++) { float dx = x - x0, dy = y - y0, d1 = (dx - ox) * (dx - ox) + (dy - oy) * (dy - oy), d2 = (dx + ox) * (dx + ox) + (dy + oy) * (dy + oy); if (Math.Min(d1, d2) > 110) continue; float e1 = on * hot * (175 * (float)Math.Exp(-d1 / 1.3f) + 20 * (float)Math.Exp(-d1 / 14)), e2 = on * hot * (150 * (float)Math.Exp(-d2 / 1.2f) + 18 * (float)Math.Exp(-d2 / 14)); if (e1 + e2 < 1) continue; int i = y * W + x; f[i] = Add(f[i], (int)(e1 * .8f + e2), (int)(e1 * .92f + e2 * .88f), (int)(e1 + e2 * .7f)); } }
    }
  }
  // black hole: background light is bent (r' = r - E*E/r), the shadow is black, the disc is brighter on the side moving towards us
  void Hole(int* f, int* b, Relic q, float x0, float y0, int R, int xa, int ya, int xb, int yb, float on, float co, float si, double t, float u) {
    int w = xb - xa, h = yb - ya; if (lens.Length < w * h * 3) lens = new float[w * h * 3]; float rs = 8.5f * u * q.Size, E = 19 * u * q.Size * (float)Math.Sqrt(on), feed = 0; { int cx = (int)((q.X * 1366f / W + MG) / MC), cy = (int)((q.Y * 1366f / W + MG) / MC), c = 0; for (int y = cy - 2; y <= cy + 2; y++) for (int x = cx - 2; x <= cx + 2; x++) if (x >= 0 && y >= 0 && x < mw && y < mh) { feed += F[0][y * mw + x]; c++; } feed = .62f + .6f * Math.Min(1, feed / Math.Max(1, c)); }
    fixed (float* L = lens) {
      for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { int i = (y + ya) * W + x + xa, c = pose != null && (uint)pose[i] >> 24 > 0 ? b[i] : f[i]; float* p = L + (y * w + x) * 3; p[0] = c >> 16 & 255; p[1] = c >> 8 & 255; p[2] = c & 255; }
      for (int y = ya; y < yb; y++) for (int x = xa; x < xb; x++) {
        float dx = x - x0, dy = y - y0, d = (float)Math.Sqrt(dx * dx + dy * dy) + .001f; if (d >= R) continue; float ed = Sm((1 - d / R) * 2.2f), k = 1 - E * E * ed / (d * d), sx = Math.Max(0, Math.Min(w - 1.01f, x0 + dx * k - xa)), sy = Math.Max(0, Math.Min(h - 1.01f, y0 + dy * k - ya)); int ix = (int)sx, iy = (int)sy; float fx = sx - ix, fy = sy - iy; float* p = L + (iy * w + ix) * 3; float* p2 = p + (iy < h - 1 ? w * 3 : 0);
        float sh = 1 - on * Sm((rs + 1.2f - d) / 2.4f), w0 = (1 - fx) * (1 - fy) * sh, w1 = fx * (1 - fy) * sh, w2 = (1 - fx) * fy * sh, w3 = fx * fy * sh, r = p[0] * w0 + p[3] * w1 + p2[0] * w2 + p2[3] * w3, g = p[1] * w0 + p[4] * w1 + p2[1] * w2 + p2[4] * w3, l = p[2] * w0 + p[5] * w1 + p2[2] * w2 + p2[5] * w3;
        // disc seen almost edge-on, with its image folded above and below the shadow
        float a = dx * co + dy * si, e = -dx * si + dy * co, v = e / .26f, m = (float)Math.Sqrt(a * a + v * v) / rs, dop = 1 + .55f * a / (d + rs * .3f), br = 0, tp = 0;
        if (m > 1.5f && m < 4.2f && (e > -1.5f || d > rs - 1)) { float z = Sm((m - 1.5f) * 2.5f) * (float)Math.Exp(-(m - 1.7f) * 1.15f) * Sm((4.2f - m) * 1.2f), an = (float)Math.Atan2(v, a); br = z * Math.Max(Sm((e + 1.5f) / 3), Sm((d - rs + 1) * .5f)) * (.8f + .2f * (float)Math.Sin(an * 3 - t * .5 + m * 4)); tp = (m - 1.5f) / 2.7f; }
        float ri = (d - rs * 1.22f) / (rs * .13f + .35f), ring = .75f * (float)Math.Exp(-ri * ri); float sum = on * feed * 235 * dop, A = br * sum, B = ring * sum; r += A * (1 - .1f * tp) + B; g += A * (.72f - .42f * tp) + B * .76f; l += A * (.38f - .3f * tp) + B * .46f;
        f[y * W + x] = (r > 255 ? 255 : (int)r) << 16 | (g > 255 ? 255 : (int)g) << 8 | (l > 255 ? 255 : (int)l);
      }
    }
  }
  // ---- memory: the universe resumes exactly where it stopped ----
  void Io(BinaryWriter o, BinaryReader i, ref float v) { if (o != null) o.Write(v); else v = i.ReadSingle(); }
  void Io(BinaryWriter o, BinaryReader i, ref int v) { if (o != null) o.Write(v); else v = i.ReadInt32(); }
  void Io(BinaryWriter o, BinaryReader i, ref double v) { if (o != null) o.Write(v); else v = i.ReadDouble(); }
  void Io(BinaryWriter o, BinaryReader i, float[] a) { var z = new byte[a.Length * 4]; if (o != null) { Buffer.BlockCopy(a, 0, z, 0, z.Length); o.Write(z); } else { z = i.ReadBytes(z.Length); if (z.Length != a.Length * 4) throw new EndOfStreamException(); Buffer.BlockCopy(z, 0, a, 0, z.Length); } }
  const int Ver = 1;
  void Walk(BinaryWriter o, BinaryReader i, ref double t) {
    Io(o, i, ref t); Io(o, i, ref ut); Io(o, i, ref Mgas); for (int k = 0; k < 7; k++) Io(o, i, F[k]); for (int k = 0; k < Modes; k++) { Io(o, i, ref mkx[k]); Io(o, i, ref mky[k]); Io(o, i, ref mam[k]); Io(o, i, ref mph[k]); Io(o, i, ref mom[k]); }
    foreach (var a in new[] { dx0, dy0, dz0, du, dv, dw }) Io(o, i, a);
    int nb0 = Base, n = stars.Count; Io(o, i, ref n); if (i != null) { if (n < nb0 || n > nb0 + 3000) throw new InvalidDataException(); stars.RemoveRange(nb0, stars.Count - nb0); }
    for (int k = 0; k < n; k++) { Star s; if (k < stars.Count) s = stars[k]; else { s = new Star(); stars.Add(s); } Io(o, i, ref s.Px); Io(o, i, ref s.Py); Io(o, i, ref s.Pz); Io(o, i, ref s.Ux); Io(o, i, ref s.Uy); Io(o, i, ref s.Uz); Io(o, i, ref s.K); if (k >= nb0) { Io(o, i, ref s.Age); Io(o, i, ref s.Life); Io(o, i, ref s.Mass); Io(o, i, ref s.Hv); Io(o, i, ref s.Dim); if (i != null) Dress(s); } }
    n = relics.Count; Io(o, i, ref n); if (i != null) { if (n < 0 || n > 3000) throw new InvalidDataException(); relics.Clear(); } for (int k = 0; k < n; k++) { Relic q; if (o != null) q = relics[k]; else relics.Add(q = new Relic()); Io(o, i, ref q.Kind); Io(o, i, ref q.Seed); Io(o, i, ref q.X); Io(o, i, ref q.Y); Io(o, i, ref q.Age); Io(o, i, ref q.Life); Io(o, i, ref q.Size); Io(o, i, ref q.Tilt); Io(o, i, ref q.Ph); Io(o, i, ref q.Mass); }
  }
  int Base { get { return 430; } }
  readonly object disk = new object();
  public void Save(string p, double t, bool wait = true) { // snapshot in memory here, slow disk write on another thread
    var m = new MemoryStream(420000); var o = new BinaryWriter(m); o.Write(Ver); o.Write(W); o.Write(H); Walk(o, null, ref t); o.Write(Ver); o.Flush(); byte[] z = m.ToArray();
    Action go = delegate { lock (disk) try { File.WriteAllBytes(p + ".tmp", z); File.Copy(p + ".tmp", p, true); File.Delete(p + ".tmp"); } catch (Exception) { } }; if (wait) go(); else ThreadPool.QueueUserWorkItem(delegate { go(); });
  }
  public bool Load(string p, ref double t) { // missing or damaged file, or another screen size: keep the new universe
    if (!File.Exists(p) || gA == null) return false; double z = 0; var keep = new MemoryStream(); { var o = new BinaryWriter(keep); Walk(o, null, ref z); o.Flush(); }
    try { using (var i = new BinaryReader(new MemoryStream(File.ReadAllBytes(p)))) { if (i.ReadInt32() != Ver || i.ReadInt32() != W || i.ReadInt32() != H) return false; Walk(null, i, ref z); if (i.ReadInt32() != Ver) throw new InvalidDataException(); } t = z; nextTwitch = t + 70; return true; }
    catch (Exception) { keep.Position = 0; z = 0; Walk(null, new BinaryReader(keep), ref z); return false; }
  }
  public string Print() { double a = 0; for (int k = 0; k < 7; k++) foreach (float v in F[k]) a += v * (k + 1); foreach (var s in stars) a += s.Px + s.Py * 2 + s.Age; foreach (var q in relics) a += q.X + q.Age * 3; foreach (float v in dx0) a += v; return a.ToString("R") + "/" + stars.Count + "/" + relics.Count; }
  public void Put(int k, float x, float y, float age) { Leave(k, x, y, 1, 20); var q = relics[relics.Count - 1]; q.Life = k == 0 ? 7200 : k == 1 ? 2400 : k == 2 ? 540 : 1500; q.Age = age; q.Tilt = .35f; }
  void Live(Star s, float dt) { // young, it blows the gas around it and makes it glow; old and heavy, it swells before the end
    s.Dim = Math.Min(1, s.Age / 15); if (s.Hv > .6f) s.Dim *= 1 + .5f * Sm((s.Age - s.Life + 60) / 60); else s.Dim *= Sm((s.Life - s.Age) / 60);
    if (s.Age < 150) Stamp(Mx(s), My(s), 5, 0, .02f * dt, 0, .35f * s.Hv * dt);
  }
  void Death(Star s) {
    Mgas += s.Mass; if (s.Hv > .6f) { blasts++; if (Seen(s.Px + camX * .5f, s.Py + camY * .5f)) seenBlasts++; Leave(s.Hv > HoleAt ? 0 : luck.NextDouble() < .35 ? 3 : 1, s.Px, s.Py, .8f + .3f * s.Hv, s.Mass); bool bl = luck.Next(3) == 0; Stamp(Mx(s), My(s), 8, s.Mass, bl ? 0 : .95f, bl ? .95f : 0, 24); if (!quiet) Explode(t0, s.X + 8, s.Y + 8); }
    else { fades++; Leave(2, s.Px, s.Py, .75f + .5f * s.Hv, s.Mass); Stamp(Mx(s), My(s), 6, s.Mass, .5f, 0, 2); }
  }
  // smoothed gas values at a point (quadratic spline): density, rose, blue, displacement
  void Sample(float X, float Y, float[] o) {
    float gx = (X + MG) / MC, gy = (Y + MG) / MC; int ix = (int)(gx + .5f), iy = (int)(gy + .5f); float a = gx - ix, b = gy - iy; float* w = stackalloc float[9]; float x0 = .5f * (.5f - a) * (.5f - a), x2 = .5f * (.5f + a) * (.5f + a), x1 = 1 - x0 - x2, y0 = .5f * (.5f - b) * (.5f - b), y2 = .5f * (.5f + b) * (.5f + b), y1 = 1 - y0 - y2;
    w[0] = x0 * y0; w[1] = x1 * y0; w[2] = x2 * y0; w[3] = x0 * y1; w[4] = x1 * y1; w[5] = x2 * y1; w[6] = x0 * y2; w[7] = x1 * y2; w[8] = x2 * y2; ix = Math.Max(1, Math.Min(mw - 2, ix)); iy = Math.Max(1, Math.Min(mh - 2, iy)); int p = (iy - 1) * mw + ix - 1;
    for (int k = 0; k < 7; k++) { if (k == 3 || k == 4) continue; var f = F[k]; o[k] = w[0] * f[p] + w[1] * f[p + 1] + w[2] * f[p + 2] + w[3] * f[p + mw] + w[4] * f[p + mw + 1] + w[5] * f[p + mw + 2] + w[6] * f[p + 2 * mw] + w[7] * f[p + 2 * mw + 1] + w[8] * f[p + 2 * mw + 2]; if (k == 0 && o[0] <= Thin) return; }
  }
  const float Thin = .40f; readonly float[] sm = new float[7];
  public string PairCheck() { int c = 0; float u = W / 1366f; for (int i = 0; i < stars.Count; i++) { var q = stars[i]; if (q.Mate < 0) continue; var m = stars[q.Mate]; float x = m.Px - q.Px, y = m.Py - q.Py, z = m.Pz - q.Pz; if (Math.Sqrt(x * x + y * y + z * z) / u < 30) c++; } return "pairs together " + c / 2 + "/22"; }
  public string UniFast(int hours) { births = blasts = fades = 0; quiet = true; double cov = 0, big = 0, red = 0; int c = 0; for (int i = 0; i < hours * 1800; i++) { Uni(2); if (i % 10 == 0) { int v = 0, hot = 0; var z = new int[12]; for (int y = 10; y < mh - 10; y++) for (int x = 10; x < mw - 10; x++) if (F[0][y * mw + x] > Thin + .12f) { v++; z[(y - 10) * 3 / (mh - 20) * 4 + (x - 10) * 4 / (mw - 20)]++; if (F[1][y * mw + x] > .5f) hot++; } int top = 0; foreach (int q in z) top = Math.Max(top, q); big += top / (double)Math.Max(1, v); red += hot / (double)Math.Max(1, v); cov += v / (double)((mw - 20) * (mh - 20)); c++; } } quiet = false; return "fast steps " + hours + "h: births " + births + " explosions " + blasts + " fades " + fades + " gas " + (cov / c * 100).ToString("F0") + "% biggest zone holds " + (big / c * 100).ToString("F0") + "% rose " + (red / c * 100).ToString("F0") + "%" + Tally(); }
  public string Tally() { return "\n left behind: holes " + nHole + " pulsars " + nPulsar + " pairs " + nPair + " mergers " + nMerge + " nebulae " + nNeb + " | present now " + relics.Count + " | weights" + Weights + "\n"; }
  public void Step(float dt) { quiet = true; Uni(dt); quiet = false; }
  public string UniTest(int hours) {
    var zone = new int[12]; double cov = 0, lo = 9, hi = 0; int c = 0; births = blasts = fades = seenBlasts = 0; quiet = true; string gaps = ""; int last = 0, lb = 0; double peak = 0;
    for (int i = 1; i <= hours * 3600; i++) { Uni(1); Physics(.1f); if (blasts > lb) { lb = blasts; if (blasts < 60) gaps += " " + (i - last) / 60; last = i; } if (i % 30 != 0) continue; c++; double v = 0; var seen = new int[12]; for (int y = 10; y < mh - 10; y++) for (int x = 10; x < mw - 10; x++) { float q = F[0][y * mw + x]; peak = Math.Max(peak, q); if (q > Thin + .12f) { v++; seen[(y - 10) * 3 / (mh - 20) * 4 + (x - 10) * 4 / (mw - 20)]++; } } v /= (mw - 20) * (mh - 20); cov += v; lo = Math.Min(lo, v); hi = Math.Max(hi, v); for (int k = 0; k < 12; k++) if (seen[k] > 25) zone[k]++; }
    quiet = false; string o = hours + "h: births " + births + " explosions " + blasts + " (visible " + seenBlasts + ")" + " fades " + fades + " young stars now " + stars.FindAll(s => s.Life > 0).Count + ", gas covers " + (cov / c * 100).ToString("F0") + "% (" + (lo * 100).ToString("F0") + "-" + (hi * 100).ToString("F0") + "), peak " + peak.ToString("F2") + "\n minutes between explosions:" + gaps + "\n % of time gas is in each zone: "; for (int k = 0; k < 12; k++) o += zone[k] * 100 / c + (k % 4 == 3 ? " / " : " "); return o;
  }
  // slowly varying quantities: computed once every 4 cells
  void Node(float[] o, float X, float Y, float T, float F) {
    Sample(X, Y, sm); o[0] = Sm((sm[0] - Thin) * 1.35f); if (o[0] <= .004f) { o[0] = o[1] = o[2] = o[3] = o[4] = o[5] = o[6] = 0; o[7] = sm[5]; o[8] = sm[6]; if (sm[0] <= Thin) { o[7] = o[8] = 0; } else Warp(o, X, Y, T); return; }
    o[7] = sm[5]; o[8] = sm[6]; Warp(o, X, Y, T); o[5] = sm[1] + .45f * o[5]; o[6] = sm[2];
  }
  void Warp(float[] o, float X, float Y, float T) {
    X += o[7]; Y += o[8]; float wx = N3(X / 185, Y / 185, T / 34), wy = N3(X / 185 + 31, Y / 185 + 17, T / 34 + 5), ax = X + 74 * wx, ay = Y + 74 * wy;
    o[1] = wx; o[2] = wy; o[3] = N3(ax / 66, ay / 66, T / 19); o[4] = N3(ax / 66 + 13, ay / 66 + 47, T / 19 + 3); o[5] = N3(X / 150 + 50 + .8f * wx, Y / 150 + 20, T / 75);
  }
  void GasRow(short[] dst, int gy, double time) {
    float S = GC_ * 1366f / W, T = (float)(time * .72), py = gy * S, cx = (float)(13 * Math.Sin(time * .0131) + 5 * Math.Sin(time * .0297 + 1.7));
    Array.Clear(dst, gy * gw * 3, gw * 3);
    fixed (short* o0 = dst) { float FF = 0; int node = -9; for (int x = 0; x < gw; x++) {
      if (x > ga[gy] && x < gb[gy]) { x = gb[gy] - 1; continue; }
      int nq = x >> 2; if (nq != node) { if (nq == node + 1) { var z = nd; nd = ne; ne = z; } else Node(nd, nq * 4 * S - cx, py, T, FF); Node(ne, (nq * 4 + 4) * S - cx, py, T, FF); node = nq; }
      if (nd[0] <= .004f && ne[0] <= .004f) { x = nq * 4 + 3; continue; }
      float l1 = (x & 3) * .25f, l0 = 1 - l1, cov = nd[0] * l0 + ne[0] * l1; if (cov <= .004f) continue; short* o = o0 + (gy * gw + x) * 3; float X = x * S - cx;
      float wx = nd[1] * l0 + ne[1] * l1, wy = nd[2] * l0 + ne[2] * l1, vx = nd[3] * l0 + ne[3] * l1, vy = nd[4] * l0 + ne[4] * l1, hn = nd[5] * l0 + ne[5] * l1, bn = nd[6] * l0 + ne[6] * l1, ax = X + nd[7] * l0 + ne[7] * l1 + 74 * wx + 15 * vx, ay = py + nd[8] * l0 + ne[8] * l1 + 74 * wy + 15 * vy;
      float n = 0, am = .5f, f = 1 / 128f, rg = 0; for (int k = 0; k < 6; k++) { float q = N3(ax * f + k * 9.1f, ay * f - k * 5.7f, T * (.03f + .016f * k) + k * 11); n += am * q; if (k < 4) rg += am * (1 - 2.1f * Math.Abs(q)); am *= .6f; f *= 2.03f; }
      float d = cov * (.30f + 1.25f * n + .34f * (rg - .45f)) ; d -= (1 - cov) * .16f;
      // dark dust lanes
      float du = N3(ax / 92 + 60, ay / 58 - 21, T / 46) + .5f * N3(ax / 36 - 8, ay / 27 + 90, T / 30), dark = Sm((du - .06f) * 2.6f) * cov;
      float haze = cov * .15f; d = Math.Max(0, d); d *= 1 - .72f * dark; float e = .78f * (haze + 1.5f * d), hot = Math.Max(0, d - .42f) * 1.7f; hot *= hot;
      float rose = Sm(hn * 2.3f - .22f + .2f * vx + .2f * n), vio = Sm(bn * 1.5f - .3f) * .8f * (1 - .6f * rose), te = Math.Max(0, 1 - rose - vio);
      float R = e * (20 * te + 178 * rose + 62 * vio) + hot * 300, G = e * (150 * te + 42 * rose + 74 * vio) + hot * 245, B = e * (124 * te + 78 * rose + 172 * vio) + hot * 205, sh = -9 * dark;
      R = R / (1 + R / 520); G = G / (1 + G / 520); B = B / (1 + B / 520);
      o[0] = (short)((R + sh * .5f) * 16); o[1] = (short)((G + sh) * 16); o[2] = (short)((B + sh) * 16);
    } }
  }
  public void Snap(int[] pr, bool first, ref double big, ref double sum) { double d = 0; for (int i = 0; i < bg.Length; i++) { d += Math.Abs((bg[i] >> 8 & 255) - (pr[i] >> 8 & 255)); pr[i] = bg[i]; } d /= bg.Length; if (first) return; sum += d; if (d > big) big = d; }
  // ---- fast time: while the button is held, the laws run up to 200 times faster; the cat keeps its own pace ----
  public float Rush = 1, Pushed; public bool Held; double calmUntil = -99; const float MaxRush = 200; public int PadX = -99, PadY; float glow; bool wasFast;
  public void Hold(bool on, bool near, float dt) {
    Held = on; float aim = !on ? 1 : t0 < calmUntil ? 2 : MaxRush; double l = Math.Log(Rush), g = Math.Log(aim); l = aim > Rush ? Math.Min(g, l + dt * 1.9) : Math.Max(g, l - dt * 7); Rush = (float)Math.Exp(l); if (!on && Rush < 1.02f) Rush = 1;
    Pushed += ((on ? 1 : 0) - Pushed) * Math.Min(1, dt * 12); glow += ((on ? 1 : near ? .8f : .45f) - glow) * Math.Min(1, dt * 6);
  }
  void FastGas(int* f, double t, float dt) { // the whole gas is redrawn each frame: it moves too fast to blend two keyframes
    float sim = Math.Min(dt, .1f) * Rush; int n = Math.Max(1, (int)Math.Ceiling(sim / 2)); for (int i = 0; i < n; i++) Uni(sim / n);
    for (int y = 0; y < gh; y++) GasRow(gA, y, t); Array.Copy(gA, gB, gA.Length); gT = t; gRow = 0; Runs(f); bandAt = -9; Paint(f, t); wasFast = true;
  }
  // the button is a handful of stars: a loose little cluster that gathers into a ring under the mouse and spins while held
  float spin;
  void DrawButton(int* f, double t, float dt) {
    if (PadX < 0) return; int R = 31; float k = (float)(Math.Log(Rush) / Math.Log(MaxRush)), near = Sm((glow - .45f) / .33f); spin += dt * (.05f + .25f * near + 5.5f * k);
    for (int q = 0; q < 23; q++) {
      float a = q * 2.39996f + spin * (q % 3 == 0 ? 1 : q % 3 == 1 ? .86f : 1.12f) * (1 - near) + near * (q * .27318f + spin), loose = 5 + 20 * (float)Math.Sqrt((q + .5f) / 23), rad = loose + (20 - loose) * near * .94f - 2.5f * Pushed, tw = .72f + .28f * (float)Math.Sin(t * (.7 + .13 * (q % 7)) + q * 1.9), am = (q % 5 == 0 ? 190 : q % 2 == 0 ? 120 : 80) * tw * (.42f + .58f * glow) * (1 + .5f * k), sg = q % 5 == 0 ? 1.15f : .75f;
      if (q == 22) { rad = 0; am = 215 * (.4f + .6f * glow) * (1 + .3f * Pushed) * (.85f + .15f * tw); sg = 1.5f + .7f * Pushed; }
      Dot(f, PadX + rad * (float)Math.Cos(a), PadY + rad * (float)Math.Sin(a), am, sg, q % 4 == 1 ? 1 : .88f, q % 4 == 1 ? .8f - .1f * k : .97f - .2f * k, q % 4 == 1 ? .66f - .3f * k : .93f - .48f * k);
    }
    int xa = Math.Max(0, PadX - R), ya = Math.Max(0, PadY - R), xb = Math.Min(W, PadX + R + 1), yb = Math.Min(H, PadY + R + 1); old.Add(xa); old.Add(ya); old.Add(xb - xa); old.Add(yb - ya);
  }
  void Dot(int* f, float x0, float y0, float am, float sg, float r, float g, float b) {
    for (int y = (int)y0 - 4; y <= (int)y0 + 5; y++) for (int x = (int)x0 - 4; x <= (int)x0 + 5; x++) { if (x < 0 || y < 0 || x >= W || y >= H || Math.Abs(x - PadX) > 31 || Math.Abs(y - PadY) > 31) continue; float dx = x - x0, dy = y - y0, d = dx * dx + dy * dy, e = am * ((float)Math.Exp(-d / (2 * sg * sg) * 2) + .12f * (float)Math.Exp(-d / 7)); if (e < 1) continue; int i = y * W + x; f[i] = Add(f[i], (int)(e * r), (int)(e * g), (int)(e * b)); }
  }
  void Gas(int* f, double t) {
    if (wasFast) { wasFast = false; gT = t; Uni((float)GP); for (int y = 0; y < gh; y++) GasRow(gB, y, t + GP); gRow = 0; Runs(f); bandAt = -9; }
    bool full = t < gT || t > gT + 3 * GP; if (full) { gT = t; Array.Copy(bg0, bg, bg.Length); Marshal.Copy(bg, 0, (IntPtr)f, bg.Length); for (int y = 0; y < gh; y++) GasRow(gA, y, t); Uni((float)GP); for (int y = 0; y < gh; y++) GasRow(gB, y, t + GP); Uni((float)GP); gRow = 0; Runs(f); }
    while (t >= gT + GP) { while (gRow < gh) GasRow(gC, gRow++, gT + 2 * GP); var z = gA; gA = gB; gB = gC; gC = z; gT += GP; gRow = 0; Runs(f); Uni((float)GP); bandAt = -9; }
    int want = Math.Min(gh, (int)(gh * (t - gT) / GP * 1.1) + 1); while (gRow < want) GasRow(gC, gRow++, gT + 2 * GP);
    Paint(f, t);
  }
  void Paint(int* f, double t) {
    if (t - bandAt < .088 && t >= bandAt) return; bandAt = t; int m = (int)(1024 * (t - gT) / GP), m0 = 1024 - m;
    int* L0 = stackalloc int[gw * 3 + 3]; int* L1 = stackalloc int[gw * 3 + 3]; int* L = stackalloc int[gw * 3 + 3];
    fixed (short* A = gA) fixed (short* B = gB) fixed (int* b0 = bg0) fixed (int* b = bg) fixed (byte* dt = dith) for (int n = 0; n < gr.Count; n += 3) {
      int gy = gr[n], g0 = gr[n + 1], g1_ = gr[n + 2]; for (int v = 0; v < 2; v++) { int* l = v == 0 ? L0 : L1; int q = (gy + v) * gw * 3; for (int i = g0 * 3; i < g1_ * 3 + 3; i++) l[i] = (A[q + i] * m0 + B[q + i] * m) >> 7; }
      for (int y = gy * GC_, j = 0; j < GC_ && y < H; y++, j++) {
        int w1 = j * 85, w0 = 256 - w1; for (int i = g0 * 3; i < g1_ * 3 + 3; i++) L[i] = L0[i] * w0 + L1[i] * w1 >> 8;
        int* s = b0 + y * W; int* o = b + y * W; int* ff = f + y * W; byte* di = dt + (y & 127) * 128;
        for (int gx = g0, x = g0 * GC_; gx < g1_ && x < W; gx++, x += GC_) { int* p = L + gx * 3; int xe = Math.Min(W, x + GC_), r = p[0], g = p[1], e = p[2], dr = (p[3] - r) / 3, dg = (p[4] - g) / 3, de = (p[5] - e) / 3; for (int q = x; q < xe; q++, r += dr, g += dg, e += de) { int k = di[q & 127] << 3; ff[q] = o[q] = Add(s[q], r + k >> 7, g + k >> 7, e + k >> 7); } }
      }
    }
  }
  // cells holding gas now or at the next keyframe; the previous ones become sky again
  readonly List<int> gr = new List<int>();
  void Runs(int* f) {
    for (int n = 0; n < gr.Count; n += 3) { int x0 = gr[n + 1] * GC_, x1 = Math.Min(W, gr[n + 2] * GC_); if (x1 > x0) for (int y = gr[n] * GC_; y < Math.Min(H, gr[n] * GC_ + GC_); y++) { Array.Copy(bg0, y * W + x0, bg, y * W + x0, x1 - x0); Marshal.Copy(bg0, y * W + x0, (IntPtr)(f + y * W + x0), x1 - x0); } }
    gr.Clear(); fixed (short* A = gA) fixed (short* B = gB) for (int gy = 0; gy < gh - 1; gy++) { int st = -1, en = -1; for (int x = 0; x < gw - 1; x++) { int i = (gy * gw + x) * 3 + 1, j = i + gw * 3; if ((A[i] | A[i + 3] | A[j] | A[j + 3] | B[i] | B[i + 3] | B[j] | B[j + 3] | A[i - 1] | B[i - 1]) == 0) continue; if (st >= 0 && x - en > 6) { gr.Add(gy); gr.Add(st); gr.Add(en + 1); st = -1; } if (st < 0) st = x; en = x; } if (st >= 0) { gr.Add(gy); gr.Add(st); gr.Add(en + 1); } }
  }
  // ---- the sky ----
  static double Gauss(Random r) { return Math.Sqrt(-2 * Math.Log(1 - r.NextDouble())) * Math.Cos(6.2831853 * r.NextDouble()); }
  float[] dx0, dy0, dph; int[] dcol, dold;
  void Sky(Random r) {
    float u = W / 1366f; stars.Clear(); int n = 2600; dx0 = new float[n]; dy0 = new float[n]; dph = new float[n]; dz0 = new float[n]; du = new float[n]; dv = new float[n]; dw = new float[n]; dk = new byte[n]; dcol = new int[n]; dold = new int[n];
    for (int i = 0; i < n; i++) { // fine dust, slightly denser around the clouds
      int k = dk[i] = (byte)r.Next(GX.Length); k = dk[i]; Orbit(r, k, 20 + 420 * Math.Pow(r.NextDouble(), .55)); dx0[i] = oP[0]; dy0[i] = oP[1]; dz0[i] = oP[2]; du[i] = oP[3]; dv[i] = oP[4]; dw[i] = oP[5];
      dph[i] = (float)(r.NextDouble() * 6.283); double v = 22 + 80 * Math.Pow(r.NextDouble(), 3), h = r.NextDouble(); dcol[i] = ((int)(v * (h < .15 ? 1 : .8)) << 16) | ((int)(v * (h < .15 ? .7 : .97)) << 8) | (int)(v * (h < .15 ? .72 : .92));
    }
    for (int i = 0; i < 430; i++) {
      double p = r.NextDouble(), sg = .58 + .5 * Math.Pow(p, 6), am = 85 + 170 * Math.Pow(p, 2), hue = r.NextDouble(); bool glow = p > .965; int rad = glow ? 8 : sg > .72 ? 3 : 2;
      double R = hue < .16 ? 1 : hue < .5 ? .82 : 1, G = hue < .16 ? .78 : .95, B2 = hue < .16 ? .66 : hue < .5 ? 1 : .86;
      var s = new Star { W = 2 * rad + 1, H = 2 * rad + 1, R = 1 }; s.P = new byte[s.W * s.H * 3];
      for (int y = -rad; y <= rad; y++) for (int x = -rad; x <= rad; x++) { double d = x * x + y * y, e = am * Math.Exp(-d / (2 * sg * sg)) + (glow ? 30 * Math.Exp(-d / 13) : 0); int j = ((y + rad) * s.W + x + rad) * 3; s.P[j] = (byte)Math.Min(255, e * R); s.P[j + 1] = (byte)Math.Min(255, e * G); s.P[j + 2] = (byte)Math.Min(255, e * B2); }
      Motion(s, r); s.Amp *= .8f; s.Z = .35f + .4f * (float)p;
      if (i < GX.Length) { s.K = -1; s.Px = GX[i] * W; s.Py = GY[i] * H; } // one sun at the centre of each cluster
      else if (i < GX.Length + 44) { // pairs: two stars orbiting each other
        if ((i - GX.Length) % 2 == 0) { s.K = r.Next(GX.Length); Orbit(r, s.K, 150 + 150 * r.NextDouble(), 1); s.Px = oP[0]; s.Py = oP[1]; s.Pz = oP[2]; s.Ux = oP[3]; s.Uy = oP[4]; s.Uz = oP[5]; s.Mate = i + 1; }
        else { var a = stars[i - 1]; s.K = a.K; s.Z = a.Z; s.Mate = i - 1; double sep = 7 + 5 * r.NextDouble(), v = .5 * Math.Sqrt(2 * PairGM / sep) * u; Basis(r); float h = (float)(sep * .5 * u); float cx = a.Px, cy = a.Py, cz = a.Pz, vx = a.Ux, vy = a.Uy, vz = a.Uz, V = (float)v;
          a.Px = cx + h * e1[0]; a.Py = cy + h * e1[1]; a.Pz = cz + h * e1[2]; s.Px = cx - h * e1[0]; s.Py = cy - h * e1[1]; s.Pz = cz - h * e1[2]; a.Ux = vx + V * e2[0]; a.Uy = vy + V * e2[1]; a.Uz = vz + V * e2[2]; s.Ux = vx - V * e2[0]; s.Uy = vy - V * e2[1]; s.Uz = vz - V * e2[2]; } }
      else { s.K = r.Next(GX.Length); Orbit(r, s.K, 16 + 345 * Math.Pow(r.NextDouble(), .62)); s.Px = oP[0]; s.Py = oP[1]; s.Pz = oP[2]; s.Ux = oP[3]; s.Uy = oP[4]; s.Uz = oP[5]; }
      stars.Add(s);
    }
  }
  // ---- gravity (Newton): a = GM / r^2 towards each cluster; fast near the centre, slow far away ----
  static readonly float[] GX = { .40f, .63f, .88f, .72f, .95f, .52f, .08f }, GY = { .07f, .30f, .16f, .66f, .84f, .93f, .10f }, GMs = { 900, 1400, 1100, 1500, 1000, 800, 900 }; const float PairGM = 200;
  readonly float[] oP = new float[6], e1 = new float[3], e2 = new float[3]; float[] dz0, du, dv, dw; byte[] dk;
  void Basis(Random r) { // two random perpendicular axes: any orbital plane in space
    double a = r.NextDouble() * 6.283, c = 2 * r.NextDouble() - 1, q = Math.Sqrt(1 - c * c), b = r.NextDouble() * 6.283, x = q * Math.Cos(a), y = q * Math.Sin(a), ux = -Math.Sin(a), uy = Math.Cos(a), wx = -c * Math.Sin(a + 1.5708), wy = c * Math.Cos(a + 1.5708);
    wx = -c * Math.Cos(a); wy = -c * Math.Sin(a); double wz = q; e1[0] = (float)x; e1[1] = (float)y; e1[2] = (float)c; e2[0] = (float)(ux * Math.Cos(b) + wx * Math.Sin(b)); e2[1] = (float)(uy * Math.Cos(b) + wy * Math.Sin(b)); e2[2] = (float)(wz * Math.Sin(b)); }
  void Orbit(Random r, int k, double rad, double circ = 0) { // start on an ellipse: 75 to 112 % of the circular speed
    float u = W / 1366f; Basis(r); double v = Math.Sqrt(GMs[k] * rad * rad / Math.Pow(rad * rad + Soft, 1.5)) * (circ > 0 ? circ : .75 + .37 * r.NextDouble()) * u; rad *= u; oP[0] = (float)(GX[k] * W + rad * e1[0]); oP[1] = (float)(GY[k] * H + rad * e1[1]); oP[2] = (float)(rad * e1[2]); for (int i = 0; i < 3; i++) oP[3 + i] = (float)(v * e2[i]); }
  const float Soft = 120;
  void Physics(float dt) {
    if (dt <= 0 || dx0 == null) return; float u = W / 1366f, u3 = u * u * u, so = Soft * u * u; int G = GX.Length; float* gx = stackalloc float[G]; float* gy = stackalloc float[G]; float* gm = stackalloc float[G]; for (int k = 0; k < G; k++) { gx[k] = GX[k] * W; gy[k] = GY[k] * H; gm[k] = GMs[k] * u3 * dt; }
    foreach (var s in stars) { // each star feels its own cluster and its companion (neighbouring clusters would tear the pairs apart)
      if (s.K < 0) continue; float ax = 0, ay = 0, az = 0; { int k = s.K; float x = gx[k] - s.Px, y = gy[k] - s.Py, z = -s.Pz, q = x * x + y * y + z * z + so, m = gm[k] / (q * (float)Math.Sqrt(q)); ax += x * m; ay += y * m; az += z * m; }
      if (s.Mate >= 0) { var o = stars[s.Mate]; float x = o.Px - s.Px, y = o.Py - s.Py, z = o.Pz - s.Pz, q = x * x + y * y + z * z + 2 * u * u, m = PairGM * u3 * dt / (q * (float)Math.Sqrt(q)); ax += x * m; ay += y * m; az += z * m; }
      s.Ux += ax; s.Uy += ay; s.Uz += az; }
    foreach (var s in stars) { if (s.K < 0) continue; s.Px += s.Ux * dt; s.Py += s.Uy * dt; s.Pz += s.Uz * dt; }
    fixed (float* X = dx0) fixed (float* Y = dy0) fixed (float* Z = dz0) fixed (float* A = du) fixed (float* B = dv) fixed (float* C = dw) fixed (byte* K = dk) for (int i = 0, n = dx0.Length; i < n; i++) { int k = K[i]; float x = gx[k] - X[i], y = gy[k] - Y[i], z = -Z[i], q = x * x + y * y + z * z + so, m = gm[k] / (q * (float)Math.Sqrt(q)); A[i] += x * m; B[i] += y * m; C[i] += z * m; X[i] += A[i] * dt; Y[i] += B[i] * dt; Z[i] += C[i] * dt; }
  }
  public string PhysTest() { // one hour of sky: do the orbits hold?
    string o = ""; float u = W / 1366f; for (int q = 0; q < 3; q++) { if (q > 0) for (int i = 0; i < 27000; i++) Physics(.066f);
      double vn = 0, vf = 0; int cn = 0, cf = 0, vis = 0, cp = 0, left = 0; foreach (var s in stars) { if (s.K < 0) continue; double x = s.Px - GX[s.K] * W, y = s.Py - GY[s.K] * H, d = Math.Sqrt(x * x + y * y + s.Pz * s.Pz) / u, v = Math.Sqrt(s.Ux * s.Ux + s.Uy * s.Uy + s.Uz * s.Uz) / u; if (s.Px > 0 && s.Px < W && s.Py > 0 && s.Py < H) vis++; if (d < 60) { vn += v; cn++; } else if (d > 200 && d < 400) { vf += v; cf++; } if (d > 900) left++; if (s.Mate >= 0) { var m = stars[s.Mate]; double a = m.Px - s.Px, b = m.Py - s.Py, c = m.Pz - s.Pz; if (Math.Sqrt(a * a + b * b + c * c) / u < 30) cp++; } }
      int dv2 = 0; for (int i = 0; i < dx0.Length; i++) if (dx0[i] > 0 && dx0[i] < W && dy0[i] > 0 && dy0[i] < H) dv2++;
      o += " | " + q * 30 + "min: speed near " + (vn / Math.Max(1, cn)).ToString("F1") + " far " + (vf / Math.Max(1, cf)).ToString("F1") + " px/s, on screen " + vis + ", lost " + left + ", pairs together " + cp / 2 + "/22, dust on screen " + dv2; } return o; }
  void DrawDust(int* f, double t, bool stir, float R2) {
    for (int i = 0; i < dx0.Length; i++) {
      dold[i] = -1; float x = dx0[i] + camX * .2f, y = dy0[i] + camY * .2f;
      if (x < 0 || y < 0 || x >= W - 1 || y >= H - 1) continue; int iy = (int)y; if (x > ol[iy] && x < or_[iy]) continue;
      if (stir) { float ax = x - mx, ay = y - my, dd = ax * ax + ay * ay; if (dd < R2) { float z = 1 - dd / R2; z = z * z * force * .3f; x += ax * z; y += ay * z; if (x < 0 || y < 0 || x >= W - 1 || y >= H - 1) continue; iy = (int)y; } }
      int ix = (int)x, fx = (int)((x - ix) * 256), fy = (int)((y - iy) * 256), k = iy * W + ix, c = dcol[i], r = c >> 16, g = c >> 8 & 255, l = c & 255; dold[i] = k;
      int w3 = fx * fy >> 8, w1 = fx - w3, w2 = fy - w3, w0 = 256 - fx - w2;
      f[k] = Add(f[k], r * w0 >> 8, g * w0 >> 8, l * w0 >> 8); f[k + 1] = Add(f[k + 1], r * w1 >> 8, g * w1 >> 8, l * w1 >> 8); f[k + W] = Add(f[k + W], r * w2 >> 8, g * w2 >> 8, l * w2 >> 8); f[k + W + 1] = Add(f[k + W + 1], r * w3 >> 8, g * w3 >> 8, l * w3 >> 8);
    }
  }

  // ---- glows: a random star lights up ----
  class Flare { public Star S; public double T0; public float Life, Size, Power; public bool Nova; public int Rx, Ry, Rw, Rh; }
  readonly List<Flare> flares = new List<Flare>(); double nextFlare = 8, nextEvent = -1, sweepAt = -99; int lastEvent = -1; const double SweepLife = 9;
  Star Pick() { for (int g = 0; g < 300; g++) { var s = stars[luck.Next(stars.Count)]; int x = (int)s.X, y = (int)s.Y; if (x < W * .3f || x > W - 30 || y < 30 || y > H - 60 || (x > sl[y] - 30 && x < sr[y] + 30)) continue; return s; } return null; }
  void AddFlare(double t, bool nova) { var s = Pick(); if (s != null) flares.Add(new Flare { S = s, T0 = t, Nova = nova, Life = nova ? 13 : 2.8f + 3 * (float)luck.NextDouble(), Size = nova ? 1 : .6f + .7f * (float)luck.NextDouble(), Power = nova ? 1 : .55f + .45f * (float)luck.NextDouble() }); }
  // 0 meteor shower, 1 slow comet, 2 star birth, 3 light crossing the clouds
  public void Event(double t, int k) {
    if (k == 0) { int c = 5 + luck.Next(5); float d = 0; for (int i = 0; i < c; i++) { Launch(d, .45f + .5f * (float)luck.NextDouble()); d += .25f + 1.5f * (float)luck.NextDouble(); } }
    else if (k == 1) { Launch(0, .85f); var m = meteors[meteors.Count - 1]; m.X = W * 1.04f; m.Y = H * (.05f + .22f * (float)luck.NextDouble()); m.Speed = W * .034f; m.Dist = W * .72f; m.Len = W * .2f; }
    else if (k == 2) AddFlare(t, true); else if (k == 3) sweepAt = t; else Explode(t);
  }
  // distant explosion: a point flares up, an irregular shell opens slowly, then dissolves
  double blastAt = -99; const double BlastLife = 30; int bx, by, bR, brx, bry, brw, brh; float[] bq, bf; int[] bin, bout;
  static double Cell(int x, int y) { unchecked { uint h = (uint)(x * 374761393 + y * 668265263); h = (h ^ (h >> 13)) * 1274126177; return ((h ^ (h >> 16)) & 0xFFFF) / 65535.0; } }
  static double Noise(double x, double y) { int ix = (int)Math.Floor(x), iy = (int)Math.Floor(y); double u = x - ix, v = y - iy; u = u * u * (3 - 2 * u); v = v * v * (3 - 2 * v); return (Cell(ix, iy) * (1 - u) + Cell(ix + 1, iy) * u) * (1 - v) + (Cell(ix, iy + 1) * (1 - u) + Cell(ix + 1, iy + 1) * u) * v; }
  public void Explode(double t, float px = -1, float py = -1) {
    float u = W / 1366f; bR = (int)(92 * u); for (int g = 0; g < 200; g++) { bx = (int)(W * (.56 + .38 * luck.NextDouble())); by = (int)(H * (.12 + .3 * luck.NextDouble())); if (bx - bR > sr[by] || sr[by] == 0) break; }
    if (px != -1 || py != -1) { bx = (int)px; by = (int)py; }
    int n = 2 * bR + 1; bq = new float[n * n]; bf = new float[n * n]; double sx = luck.NextDouble() * 900, sy = luck.NextDouble() * 900, sq = .74 + .2 * luck.NextDouble(), ti = luck.NextDouble() * 3.1, co = Math.Cos(ti), si = Math.Sin(ti);
    int h = luck.Next(3); bout = h == 0 ? new[] { 270, 18, 62 } : h == 1 ? new[] { 275, 88, 14 } : new[] { 185, 30, 235 }; bin = h == 1 ? new[] { 30, 150, 215 } : new[] { 20, 200, 160 };
    for (int y = -bR; y <= bR; y++) for (int x = -bR; x <= bR; x++) { double p = x * co + y * si, q = (-x * si + y * co) / sq, d = Math.Sqrt(p * p + q * q), z = 60 / (double)bR, X = (x * .8 - y * .6) * z + sx, Y = (x * .6 + y * .8) * z + sy, n1 = Noise(X / 26, Y / 26), n2 = Noise(X / 11 + 40, Y / 11), n3 = Noise(X / 4.6, Y / 4.6 + 70), n4 = Noise(X / 2.1 + 9, Y / 2.1), sh = 1 + .24 * (n1 - .5) + .26 * (n2 - .5) + .1 * (n3 - .5); int i = (y + bR) * n + x + bR;
      bq[i] = (float)(d / sh / bR); bf[i] = (float)Math.Max(.04, Math.Min(1.25, (.36 * n1 + .32 * n2 + .22 * n3 + .1 * n4 - .27) * 2.5)); }
    blastAt = t; if (Held) calmUntil = t + 4;
  }
  void DrawBlast(int* f, double t) {
    brw = 0; double v = (t - blastAt) / BlastLife; if (v < 0 || v >= 1 || bq == null) return; int n = 2 * bR + 1; brx = Math.Max(0, bx - bR); bry = Math.Max(0, by - bR); brw = Math.Min(W, bx + bR + 1) - brx; brh = Math.Min(H, by + bR + 1) - bry; if (brw <= 0 || brh <= 0) { brw = brh = 0; return; }
    float s = (float)t, up = (float)Math.Min(1, v / .045), flash = up * up * (3 - 2 * up) * (float)Math.Exp(-Math.Max(0, v - .045) * 11), open = (float)Math.Max(0, v - .03), rad = .58f * (1 - (float)Math.Exp(-open * 3.4)), wd = .05f + .15f * (float)v, end = (float)Math.Pow(1 - v, 1.25), shell = open > 0 ? 185 * end * Math.Min(1, open * 14) : 0, gas = open > 0 ? 150 * end * Math.Min(1, open * 9) : 0;
    float cr = .0011f + .0016f * flash, hr = .012f + .03f * flash;
    for (int y = bry; y < bry + brh; y++) for (int x = brx; x < brx + brw; x++) {
      int j = (y - by + bR) * n + x - bx + bR; float q = bq[j]; if (q >= 1) continue; float dx = (x - bx) / (float)bR, dy = (y - by) / (float)bR, d = dx * dx + dy * dy, ed = 1 - q * q, fl = bf[j], c = 0, h = 0, o = 0, g = 0;
      if (d < .2f) { h = flash * 120 * (float)Math.Exp(-d / hr); if (d < .02f) c = (flash * 250 + 70 * end * up) * (float)Math.Exp(-d / cr); }
      float ax = Math.Abs(dx), ay = Math.Abs(dy); if (flash > .02f) { if (ay < .03f) c += flash * 110 * (float)(Math.Exp(-ax * 7) * Math.Exp(-ay * ay * 9000)); if (ax < .03f) c += flash * 110 * (float)(Math.Exp(-ay * 7) * Math.Exp(-ax * ax * 9000)); }
      if (shell > 0) { float z = (q - rad) / wd; if (z > -3 && z < 3) o = shell * fl * (float)Math.Exp(-z * z); if (q < rad + wd) { float k = q / (rad + wd); g = gas * fl * (.35f + .65f * k) * Math.Min(1, (1 - k) * 4); } }
      c *= ed; h *= ed; o *= ed; g *= ed; if (c + h + o + g < 1) continue; int i = y * W + x;
      f[i] = Add(f[i], (int)(c + h + (o * bout[0] + g * bin[0]) / 255), (int)(c * .95f + h * .8f + (o * bout[1] + g * bin[1]) / 255), (int)(c * .88f + h * .72f + (o * bout[2] + g * bin[2]) / 255));
    }
  }
  // meteors and comets: pure chance, memoryless; debris from a comet brings more meteors after it
  public int nSingle, nGroup, nFlare, nComet; double lastT = -1, cometAt = -1e9;
  void MeteorTime(double t) { }
  void Schedule(double t) {
    double dt = lastT < 0 || t < lastT ? 0 : Math.Min(1, t - lastT); lastT = t; dt *= Math.Min(Rush, 10); double debris = 1 + 14 * Math.Exp(-(t - cometAt) / 90);
    if (luck.NextDouble() < dt / 33) { nFlare++; AddFlare(t, false); }
    if (luck.NextDouble() < dt / 520 * debris) { if (luck.Next(5) == 0) { nGroup++; Group(2 + luck.Next(3)); } else { nSingle++; Launch(0, .45f + .5f * (float)luck.NextDouble()); } }
    if (luck.NextDouble() < dt / 3600) { nComet++; cometAt = t; Event(t, 1); }
  }
  public string Rates(int hours) { lastT = -1; for (int i = 0; i < hours * 3600; i++) { Schedule(i); flares.Clear(); meteors.Clear(); } double h = hours; return "per hour: flares " + (nFlare / h).ToString("F1") + ", single meteors " + (nSingle / h).ToString("F2") + ", groups " + (nGroup / h).ToString("F2") + ", comets " + (nComet / h).ToString("F2"); }
  void DrawFlares(int* f, double t) {
    for (int n = flares.Count - 1; n >= 0; n--) {
      var q = flares[n]; float v = (float)((t - q.T0) / q.Life); q.Rw = 0; if (v >= 1 || v < 0) { flares.RemoveAt(n); continue; }
      float x0 = q.S.X + q.S.Ox + q.S.W / 2, y0 = q.S.Y + q.S.Oy + q.S.H / 2, up = v < .28f ? v / .28f : 1 - (v - .28f) / .72f, e = up * up * (3 - 2 * up) * q.Power, ring = 0, rr = 0, rw = 1;
      if (q.Nova) { rr = 78 * (float)Math.Pow(Math.Max(0, v - .12f), .6); rw = 5 + 11 * v; ring = v < .12f ? 0 : 46 * (1 - v) * (1 - v) * Math.Min(1, (v - .12f) * 8); }
      int R = q.Nova ? 112 : (int)(26 * q.Size) + 4, xa = Math.Max(0, (int)x0 - R), xb = Math.Min(W, (int)x0 + R + 1), ya = Math.Max(0, (int)y0 - R), yb = Math.Min(H, (int)y0 + R + 1); if (xb <= xa || yb <= ya) continue; q.Rx = xa; q.Ry = ya; q.Rw = xb - xa; q.Rh = yb - ya;
      float core = q.Nova ? 5 : 2.2f * q.Size, halo = q.Nova ? 330 : 46 * q.Size * q.Size, arm = (q.Nova ? 15 : 8) * q.Size;
      for (int y = ya; y < yb; y++) for (int x = xa; x < xb; x++) {
        float dx = x - x0, dy = y - y0, d = dx * dx + dy * dy, ed = 1 - d / (R * R); if (ed <= 0) continue; float a = 0, h = 0, z = 0;
        if (d < halo * 6) { h = e * 62 * (float)Math.Exp(-d / halo); if (d < 60) a = e * 215 * (float)Math.Exp(-d / core); }
        float ax = Math.Abs(dx), ay = Math.Abs(dy); if (ay < 2.5f) a += e * 95 * (float)(Math.Exp(-ax / arm) * Math.Exp(-ay * ay * 1.6f)); if (ax < 2.5f) a += e * 95 * (float)(Math.Exp(-ay / arm) * Math.Exp(-ax * ax * 1.6f));
        if (ring > 0) { float g = ((float)Math.Sqrt(d) - rr) / rw; if (g > -3 && g < 3) z = ring * (float)Math.Exp(-g * g); }
        a *= ed; h *= ed; z *= ed; if (a + h + z < 1) continue; int i = y * W + x; f[i] = Add(f[i], (int)(a + h * .8f + z * (.45f + .5f * v)), (int)(a * .96f + h * .95f + z * .85f), (int)(a * .86f + h * .85f + z * .8f));
      }
    }
  }

  // ---- the cat: a separate layer, gently deformed ----
  int[] cat, pose, sl, sr, ol, or_, runs; float[] prof, bump; float edge, pvx, pvy, enx, eny, ek, k1; int earX, earY; double poseAt = -9, twitchAt = -9, nextTwitch = 70;
  public bool Alive { get { return cat != null; } }
  public void Twitch(double t) { twitchAt = t; nextTwitch = t + 100 + luck.NextDouble() * 260; }
  void LoadCat(string file, float sc, float ox, float oy) {
    cat = new int[W * H]; pose = new int[W * H]; sl = new int[H]; sr = new int[H]; prof = new float[H]; bump = new float[H]; k1 = sc;
    using (var src = new Bitmap(file)) using (var b = new Bitmap(W, H, PixelFormat.Format32bppPArgb)) {
      using (var g = Graphics.FromImage(b)) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.DrawImage(src, ox, oy, src.Width * sc, src.Height * sc + 1); }
      var d = b.LockBits(new Rectangle(0, 0, W, H), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb); Marshal.Copy(d.Scan0, cat, 0, W * H); b.UnlockBits(d);
    }
    // left ear: rotates around its base
    pvx = 285 * sc + ox; pvy = 300 * sc + oy; enx = -.749f; eny = -.662f; ek = 1 / (245 * sc); earX = (int)(372 * sc + ox); earY = (int)(410 * sc + oy);
    var l0 = new int[H]; var r0 = new int[H];
    for (int y = 0; y < H; y++) { l0[y] = W; r0[y] = -1; for (int x = 0; x < W; x++) if (((uint)cat[y * W + x] >> 24) > 3) { l0[y] = Math.Min(l0[y], x); r0[y] = x; } if (r0[y] > edge) edge = r0[y];
      float u = (H - y) / (H * .36f); u = Math.Min(1, u); prof[y] = u * u * (3 - 2 * u); float v = (y - H * .86f) / (H * .2f); bump[y] = (float)Math.Exp(-v * v); }
    // solid part of each row: copied as one block
    ol = new int[H]; or_ = new int[H]; var p0 = new int[H]; var p1 = new int[H];
    for (int y = 0; y < H; y++) for (int x = 0, st = 0; x <= W; x++) if (x == W || ((uint)cat[y * W + x] >> 24) != 255) { if (x - st > p1[y] - p0[y]) { p0[y] = st; p1[y] = x; } st = x + 1; }
    for (int y = 0; y < H; y++) { int e = y <= earY ? 20 : 8, a = 0, c = W; for (int j = Math.Max(0, y - e); j <= Math.Min(H - 1, y + e); j++) { a = Math.Max(a, p0[j]); c = Math.Min(c, p1[j]); } if (a > 0) a += e; c -= e; if (c - a < 32) a = c = 0; ol[y] = a; or_[y] = c; }
    for (int y = 0; y < H; y++) { int a = W, c = -1; for (int j = Math.Max(0, y - 18); j <= Math.Min(H - 1, y + 18); j++) { if (Math.Abs(j - y) > 6 && y > earY) continue; a = Math.Min(a, l0[j]); c = Math.Max(c, r0[j]); } int m = y <= earY ? 20 : 7; sl[y] = Math.Max(0, a - m); sr[y] = Math.Min(W, c + 8); if (c < 0) sl[y] = sr[y] = 0; }
    // flat areas: motion changes nothing there, only outlines are computed
    var S = new int[(W + 1) * (H + 1)]; var L = new List<int>(); Array.Copy(cat, pose, cat.Length);
    for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) { int i = y * W + x, j = (y + 1) * (W + 1) + x + 1; int d = (x < W - 1 && cat[i] != cat[i + 1]) || (y < H - 1 && cat[i] != cat[i + W]) ? 1 : 0; S[j] = S[j - 1] + S[j - W - 1] - S[j - W - 2] + d; }
    for (int y = 0; y < H; y++) { int st = -1, en = -1; for (int x = sl[y]; x < sr[y]; x++) { int e = y <= earY && x <= earX ? 20 : 7, a = Math.Max(0, x - e), b = Math.Min(W, x + e + 1), t = Math.Max(0, y - e) * (W + 1), d = Math.Min(H, y + e + 1) * (W + 1); if (S[d + b] - S[d + a] - S[t + b] + S[t + a] == 0) continue; if (st >= 0 && x - en > 4) { L.Add(y); L.Add(st); L.Add(en + 1); st = -1; } if (st < 0) st = x; en = x; } if (st >= 0) { L.Add(y); L.Add(st); L.Add(en + 1); } }
    runs = L.ToArray();
  }
  // a sleeper's breath: length and depth keep drifting, never the same twice
  static float Breath(double t) { double p = t / 7.6 + .36 * Math.Sin(t * .0713) + .24 * Math.Sin(t * .0439 + 1.3), d = .78 + .14 * Math.Sin(t * .0917 + .6) + .08 * Math.Sin(t * .0337); return (float)((.5 - .5 * Math.Cos(2 * Math.PI * p)) * d); }
  void Pose(double t, bool earOnly, float ang) {
    float A = 3.0f * W / 1366f, C = 3.2f * W / 1366f;
    fixed (int* c = cat) fixed (int* o = pose) for (int n = 0; n < runs.Length; n += 3) {
      int y = runs[n]; if (earOnly && y > earY) break; int xe = earOnly ? Math.Min(runs[n + 2], earX) : runs[n + 2]; float sy = y + A * prof[y] * Breath(t - .5 * prof[y]), k = C * bump[y] * Breath(t) / edge;
      for (int x = runs[n + 1]; x < xe; x++) {
        float X = x - x * k, Y = sy;
        if (ang != 0 && x < earX && y < earY) { float dx = x - pvx, dy = y - pvy, d = (dx * enx + dy * eny) * ek; if (d > 0) { d = Math.Min(1, d); d = d * d * (3 - 2 * d) * ang; float f = Math.Max(0, Math.Min(1, (earX - x) / 30f)); d *= f; X += dy * d; Y -= dx * d; } }
        int qx = (int)(X * 256), qy = (int)(Y * 256); if (X < 0) qx = 0; if (Y < 0) { o[y * W + x] = 0; continue; } int ix = qx >> 8, iy = qy >> 8; if (ix > W - 2) ix = W - 2; if (iy > H - 2) { iy = H - 2; qy = 255; }
        int* p = c + iy * W + ix; uint a0 = (uint)p[0], a1 = (uint)p[1], a2 = (uint)p[W], a3 = (uint)p[W + 1]; if (a0 == a1 && a0 == a2 && a0 == a3) { o[y * W + x] = (int)a0; continue; }
        uint fx = (uint)(qx & 255), fy = (uint)(qy & 255), w3 = fx * fy >> 8, w1 = fx - w3, w2 = fy - w3, w0 = 256 - fx - w2;
        uint rb = ((a0 & 0xFF00FF) * w0 + (a1 & 0xFF00FF) * w1 + (a2 & 0xFF00FF) * w2 + (a3 & 0xFF00FF) * w3) >> 8 & 0xFF00FF, ag = ((a0 >> 8 & 0xFF00FF) * w0 + (a1 >> 8 & 0xFF00FF) * w1 + (a2 >> 8 & 0xFF00FF) * w2 + (a3 >> 8 & 0xFF00FF) * w3) & 0xFF00FF00;
        o[y * W + x] = (int)(rb | ag);
      }
    }
  }
  void DrawCat(int* f, double t) {
    if (t > nextTwitch) Twitch(t); double u = t - twitchAt; bool tw = u >= 0 && u < 1.15; float ang = tw ? (float)(.06 * Math.Exp(-2.4 * u) * Math.Sin(u * 2 * Math.PI * 2.1) * Math.Min(1, u * 8) * Math.Min(1, (1.15 - u) * 5)) : 0;
    if (t - poseAt > .12 || t < poseAt) { poseAt = t; Pose(t, false, ang); earMoved = tw; } else if (tw || earMoved) { Pose(poseAt, true, ang); earMoved = tw; }
    fixed (int* c = pose) for (int y = 0; y < H; y++) { int i = y * W + sl[y], e = y * W + sr[y], o0 = y * W + ol[y], o1 = y * W + or_[y]; for (; i < e; i++) { if (i == o0 && o1 > o0) { Marshal.Copy(pose, o0, (IntPtr)(f + o0), o1 - o0); i = o1 - 1; continue; } uint p = (uint)c[i], a = p >> 24; if (a == 255) { f[i] = (int)(p & 0xFFFFFF); continue; } if (a == 0) continue; uint g = 256 - a - (a >> 7), b = (uint)f[i]; f[i] = (int)((((b & 0xFF00FF) * g >> 8 & 0xFF00FF) + ((b & 0xFF00) * g >> 8 & 0xFF00) + (p & 0xFFFFFF)) & 0xFFFFFF); } }
  }
  bool earMoved;
  static int B(float v) { return v < 0 ? 0 : v > 255 ? 255 : (int)(v + .5f); }
  static void Motion(Star s, Random r) { float size = Math.Min(1, s.W * s.H / 90f); s.V = 0.9f + 2.6f * size + (float)r.NextDouble() * .5f; s.Ph = (float)(r.NextDouble() * 6.283); s.Sp = .5f + (float)r.NextDouble() * 1.6f; s.Amp = .15f + (float)r.NextDouble() * .3f; }
  bool[] Dilate(bool[] a, int r) { for (; r > 0; r--) { var o = (bool[])a.Clone(); for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) { int i = y * W + x; if (!a[i]) continue; if (x > 0) o[i - 1] = true; if (x < W - 1) o[i + 1] = true; if (y > 0) o[i - W] = true; if (y < H - 1) o[i + W] = true; } a = o; } return a; }
  List<List<int>> Components(bool[] a) {
    var seen = new bool[a.Length]; var all = new List<List<int>>(); var st = new Stack<int>();
    for (int s = 0; s < a.Length; s++) { if (!a[s] || seen[s]) continue; var l = new List<int>(); st.Push(s); seen[s] = true;
      while (st.Count > 0) { int i = st.Pop(); l.Add(i); int x = i % W, y = i / W; for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++) { int X = x + dx, Y = y + dy; if (X < 0 || Y < 0 || X >= W || Y >= H) continue; int j = Y * W + X; if (a[j] && !seen[j]) { seen[j] = true; st.Push(j); } } }
      all.Add(l); } return all;
  }
  // local average limited to allowed pixels; -1 if there are none
  float[] Blur(float[] v, bool[] ok, int r) {
    var S = new double[(W + 1) * (H + 1)]; var N = new int[(W + 1) * (H + 1)]; var o = new float[v.Length];
    for (int y = 0; y < H; y++) { double s = 0; int c = 0; for (int x = 0; x < W; x++) { int i = y * W + x; if (ok == null || ok[i]) { s += v[i]; c++; } int j = (y + 1) * (W + 1) + x + 1; S[j] = S[j - W - 1] + s; N[j] = N[j - W - 1] + c; } }
    for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) { int a = Math.Max(0, x - r), b = Math.Min(W, x + r + 1), t = Math.Max(0, y - r) * (W + 1), d = Math.Min(H, y + r + 1) * (W + 1); int c = N[d + b] - N[d + a] - N[t + b] + N[t + a]; o[y * W + x] = c > 0 ? (float)((S[d + b] - S[d + a] - S[t + b] + S[t + a]) / c) : -1; }
    return o;
  }
  public void Reset(int* f) { fixed (int* b = bg) for (int i = 0; i < W * H; i++) f[i] = b[i]; foreach (var s in stars) s.Rw = 0; }

  double t0; readonly List<int> old = new List<int>();
  public void Render(int* f, double t, float dt) { t0 = t; Camera(t); { float all = Math.Min(dt, .1f) * Math.Min(Rush, 25); int n = Math.Max(1, (int)Math.Ceiling(all / .1f)); for (int i = 0; i < n; i++) Physics(all / n); } if (gA != null) { if (Rush > 1) FastGas(f, t, dt); else Gas(f, t); }
    fixed (int* b = bg) fixed (byte* m = mask) fixed (short* nb = neb) {
      if (cat != null) for (int y = 0; y < H; y++) if (sr[y] > sl[y]) { int a = y * W + sl[y], e = y * W + sr[y], c0 = y * W + ol[y], c1 = y * W + or_[y]; if (c1 > c0) { if (c0 > a) Marshal.Copy(bg, a, (IntPtr)(f + a), c0 - a); if (e > c1) Marshal.Copy(bg, c1, (IntPtr)(f + c1), e - c1); } else Marshal.Copy(bg, a, (IntPtr)(f + a), e - a); }
      if (cat != null) Schedule(t);
      if (brw > 0) Restore(f, b, brx, bry, brw, brh);
      foreach (var q in flares) Restore(f, b, q.Rx, q.Ry, q.Rw, q.Rh);
      for (int n = 0; n < old.Count; n += 4) Restore(f, b, old[n], old[n + 1], old[n + 2], old[n + 3]); old.Clear();
      if (dold != null) foreach (int i in dold) if (i > 0) { f[i] = b[i]; f[i + 1] = b[i + 1]; f[i + W] = b[i + W]; f[i + W + 1] = b[i + W + 1]; }
      foreach (var s in stars) Restore(f, b, s.Rx, s.Ry, s.Rw, s.Rh);
      foreach (var q in meteors) Restore(f, b, q.Rx, q.Ry, q.Rw, q.Rh); foreach (var q in sparks) Restore(f, b, q.Rx, q.Ry, q.Rw, q.Rh);
      float R2 = Reach * Reach, cmx = mx - nx, cmy = my - ny; bool stir = force > .02f; float energy = 0;
      // nebula: slow deformation + breathing (fixed point 1/256)
      double k = Math.Min(1, t / 6);
      // the cloud is slow: recomputed 8 times a second unless the mouse touches it
      bool touch = stir && cmx > -Reach && cmy > -Reach && cmx < nw + Reach && cmy < nh + Reach;
      bool all = t - cloudAt > (t - sweepAt < SweepLife ? .06 : .13) || t < cloudAt; if (gA == null && (touch || all)) { if (all) cloudAt = t; float lim = Reach + BS; fixed (int* cl = cloud) {
      for (int y = 0; y < nh; y++) { cxA[y] = (int)(256 * k * (5 * Math.Sin(y * .021 + t * .23) + 2.2 * Math.Sin(y * .057 - t * .31))); cyA[y] = (int)(256 * k * 2.5 * Math.Sin(y * .03 + t * .19)); }
      for (int x = 0; x < nw; x++) { cxB[x] = (int)(256 * k * 3 * Math.Sin(x * .026 - t * .17)); cyB[x] = (int)(256 * k * (4.5 * Math.Sin(x * .018 + t * .21) + 1.8 * Math.Sin(x * .049 - t * .37))); }
      double sv = (t - sweepAt) / SweepLife; bool sw = sv >= 0 && sv < 1; double sc2 = (-.15 + 1.3 * sv) * nw, se = sw ? 1.5 * Math.Sin(Math.PI * sv) : 0;
      int gain0 = (int)(256 * (1 + k * (.08 * Math.Sin(t * .19) + .06 * Math.Sin(t * .117 + 2))));
      for (int x = 0; x < nw; x++) { double z = (x - sc2) / (nw * .13); gcol[x] = (int)(gain0 * (1 + (sw ? se * Math.Exp(-z * z) : 0))); }
      for (int v = 0; v < bh; v++) for (int u = 0; u < bw; u++) {
       if (!live[v * bw + u] || (!all && (Math.Abs(u * BS + 8 - cmx) > lim || Math.Abs(v * BS + 8 - cmy) > lim))) continue;
       for (int y = v * BS, ye = Math.Min(nh, y + BS); y < ye; y++) { int* o = cl + y * nw; int* bb = b + (ny + y) * W + nx;
        for (int x = u * BS, xe = Math.Min(nw, x + BS); x < xe; x++) {
          int sx = (x << 8) + cxA[y] + cxB[x], sy = (y << 8) + cyA[y] + cyB[x];
          if (stir) { float ax = x - cmx, ay = y - cmy, dd = ax * ax + ay * ay; if (dd < R2) { float z = 1 - dd / R2; z = z * z * force * 50; sx -= (int)(ax * z); sy -= (int)(ay * z); } }
          int ix = sx >> 8, iy = sy >> 8;
          if (ix < 0) { ix = 0; sx = 0; } else if (ix > nw - 2) { ix = nw - 2; sx = 255; } if (iy < 0) { iy = 0; sy = 0; } else if (iy > nh - 2) { iy = nh - 2; sy = 255; }
          int gain = gcol[x];
          int fx = sx & 255, fy = sy & 255, w11 = fx * fy >> 8, w10 = fx - w11, w01 = fy - w11, w00 = 256 - fx - w01;
          short* p = nb + (iy * nw + ix) * 3; short* q = p + nw * 3; int c = bb[x];
          int r = (p[0] * w00 + p[3] * w10 + q[0] * w01 + q[3] * w11 >> 8) * gain >> 12, g = (p[1] * w00 + p[4] * w10 + q[1] * w01 + q[4] * w11 >> 8) * gain >> 12, l = (p[2] * w00 + p[5] * w10 + q[2] * w01 + q[5] * w11 >> 8) * gain >> 12;
          o[x] = Add(c, r, g, l);
        } } }
      } }
      if (gA == null) for (int y = 0; y < nh; y++) Marshal.Copy(cloud, y * nw, (IntPtr)(f + (ny + y) * W + nx), nw);
      if (dx0 != null) DrawDust(f, t, stir, R2);
      foreach (var s in stars) {
        if (s.R > 0) {
          s.X = s.Px + camX * s.Z - s.W / 2; s.Y = s.Py + camY * s.Z - s.H / 2; s.B = s.Dim * (1 + .28f * s.Pz / (60 + Math.Abs(s.Pz))); s.Rw = s.Rh = 0;
          if (s.X < -20 || s.Y < -20 || s.X > W + 4 || s.Y > H + 4) continue; int cy = Math.Max(0, Math.Min(H - 1, (int)s.Y + s.H / 2)); if (s.X > ol[cy] && s.X + s.W < or_[cy]) continue;
        } else {
        s.X -= s.V * dt; s.Y += s.V * .22f * dt; if (s.X < -s.W - 2) s.X += W + s.W + 2; if (s.Y > H) s.Y -= H + s.H; }
        float gx = 0, gy = 0; if (stir) { float ax = s.X + s.W * .5f - mx, ay = s.Y + s.H * .5f - my, dd = ax * ax + ay * ay; if (dd < R2) { float d = (float)Math.Sqrt(dd), z = 1 - d / Reach, p = Push * force * z * (2 - z); if (d < 1) { ax = (float)Math.Cos(s.Ph); ay = (float)Math.Sin(s.Ph); d = 1; } gx = ax / d * p; gy = ay / d * p; } }
        if (gx != 0 || gy != 0 || s.Ox != 0 || s.Oy != 0) {
          float hd = dt / 3; for (int j = 0; j < 3; j++) { s.Vx += ((gx - s.Ox) * 70 - s.Vx * 9) * hd; s.Vy += ((gy - s.Oy) * 70 - s.Vy * 9) * hd; s.Ox += s.Vx * hd; s.Oy += s.Vy * hd; }
          float en = Math.Abs(s.Vx) + Math.Abs(s.Vy); if (en < .4f && gx == 0 && gy == 0 && Math.Abs(s.Ox) + Math.Abs(s.Oy) < .15f) s.Ox = s.Oy = s.Vx = s.Vy = 0; energy = Math.Max(energy, en);
        }
        float qx = s.X + s.Ox, qy = s.Y + s.Oy, lit = Math.Min(.7f, (Math.Abs(s.Ox) + Math.Abs(s.Oy)) / 30);
        int x0 = (int)Math.Floor(qx), y0 = (int)Math.Floor(qy); int fx = (int)((qx - x0) * 256), fy = (int)((qy - y0) * 256);
        int g = (int)(256 * s.B * (1 + lit + k * s.Amp * (.6 * Math.Sin(t * s.Sp * .55 + s.Ph) + .4 * Math.Sin(t * s.Sp * .213 + s.Ph * 2.7) - .3)));
        int X0 = Math.Max(0, x0), Y0 = Math.Max(0, y0), X1 = Math.Min(W, x0 + s.W + 1), Y1 = Math.Min(H, y0 + s.H + 1);
        s.Rx = X0; s.Ry = Y0; s.Rw = Math.Max(0, X1 - X0); s.Rh = Math.Max(0, Y1 - Y0);
        fixed (byte* p = s.P) for (int y = Y0; y < Y1; y++) for (int x = X0; x < X1; x++) {
          int i = y * W + x, a = m[i]; if (a == 0) continue; int u = x - x0, v = y - y0, r = 0, e = 0, l = 0;
          for (int j = 0; j < 4; j++) { int uu = u - (j & 1), vv = v - (j >> 1); if (uu < 0 || vv < 0 || uu >= s.W || vv >= s.H) continue; int wt = ((j & 1) == 1 ? fx : 256 - fx) * ((j >> 1) == 1 ? fy : 256 - fy) >> 8; byte* z = p + (vv * s.W + uu) * 3; r += z[0] * wt; e += z[1] * wt; l += z[2] * wt; }
          int h = g * a / 255; f[i] = Add(f[i], (r >> 8) * h >> 8, (e >> 8) * h >> 8, (l >> 8) * h >> 8);
        }
      }
      stirred = energy > 3; if (cat != null) { if (relics.Count > 0) { DrawRelics(f, b, t, dt); foreach (var q in relics) if (q.Rw > 0) { old.Add(q.Rx); old.Add(q.Ry); old.Add(q.Rw); old.Add(q.Rh); } } DrawBlast(f, t); DrawFlares(f, t); } DrawMeteors(f, m, t, dt); if (cat != null) DrawCat(f, t); DrawButton(f, t, dt);
    }
  }
  static int Add(int c, int r, int g, int b) { r += (c >> 16) & 255; g += (c >> 8) & 255; b += c & 255; if ((uint)r > 255) r = r < 0 ? 0 : 255; if ((uint)g > 255) g = g < 0 ? 0 : 255; if ((uint)b > 255) b = b < 0 ? 0 : 255; return (r << 16) | (g << 8) | b; }
}

unsafe class Surface : NativeWindow {
  public IntPtr Mem; readonly int w, h;
  public Surface(IntPtr parent, IntPtr below, int w, int h, IntPtr mem) {
    this.w = w; this.h = h; Mem = mem;
    CreateHandle(new CreateParams { Parent = parent, Style = 0x40000000, ExStyle = 0x80000 | 0x20 | 0x08000000, X = -SystemInformation.VirtualScreen.X, Y = -SystemInformation.VirtualScreen.Y, Width = w, Height = h });
    Win.SetLayeredWindowAttributes(Handle, 0, 255, 2);
    Win.SetWindowPos(Handle, below, -SystemInformation.VirtualScreen.X, -SystemInformation.VirtualScreen.Y, w, h, 0x0010 | 0x0040);
  }
  public void Blit() { IntPtr d = Win.GetDC(Handle); Win.BitBlt(d, 0, 0, w, h, Mem, 0, 0, 0xCC0020); Win.ReleaseDC(Handle, d); }
  protected override void WndProc(ref Message m) {
    if (m.Msg == 0x14) { m.Result = (IntPtr)1; return; }
    if (m.Msg == 0x0F) { Blit(); Win.ValidateRect(Handle, IntPtr.Zero); return; }
    if (m.Msg == 0x84) { m.Result = (IntPtr)(-1); return; }
    base.WndProc(ref m);
  }
}

unsafe class App : ApplicationContext {
  const int Frame = 45, Fast = 31; public static bool Demo, Force, Boom, Open; readonly string file; Scene scene; Surface surf; IntPtr mem; int* bits; double t; readonly Stopwatch sw = new Stopwatch(); double last, lastCheck = -9;
  readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer(); readonly NotifyIcon tray = new NotifyIcon(); bool holding, wasDown, tidy, user, locked, sleeping, over; Win.PT old; double moved = -9; readonly MenuItem mp;
  public App(string f) {
    file = f; Build();
    mp = new MenuItem("Pause", delegate { user = !user; mp.Checked = user; lastCheck = -9; });
    var ma = new MenuItem("Start with Windows"); ma.Checked = Auto(0); ma.Click += delegate { Auto(ma.Checked ? -1 : 1); ma.Checked = Auto(0); };
    tray.ContextMenu = new ContextMenu(new[] { mp, ma, new MenuItem("Exit", delegate { ExitThread(); }) });
    using (var b = new Bitmap(16, 16)) { using (var g = Graphics.FromImage(b)) { g.SmoothingMode = SmoothingMode.AntiAlias; g.FillPolygon(Brushes.Moccasin, new[] { new PointF(8, 0), new PointF(10, 6), new PointF(16, 8), new PointF(10, 10), new PointF(8, 16), new PointF(6, 10), new PointF(0, 8), new PointF(6, 6) }); } tray.Icon = Icon.FromHandle(b.GetHicon()); }
    tray.Text = "Living Sky"; tray.Visible = true;
    Microsoft.Win32.SystemEvents.SessionSwitch += OnSession; Microsoft.Win32.SystemEvents.SessionEnding += OnEnd; Microsoft.Win32.SystemEvents.DisplaySettingsChanged += OnDisplay;
    sw.Start(); timer.Interval = Frame; timer.Tick += Tick; timer.Start();
  }
  static bool Auto(int set) { // 0 read, 1 enable, -1 disable
    try { using (var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run")) { if (set > 0) k.SetValue("LivingSky", "\"" + Application.ExecutablePath + "\""); else if (set < 0) k.DeleteValue("LivingSky", false); string v = k.GetValue("LivingSky") as string; return v != null && v.Trim('"').Equals(Application.ExecutablePath, StringComparison.OrdinalIgnoreCase); } } catch (Exception) { return false; }
  }
  void OnSession(object s, Microsoft.Win32.SessionSwitchEventArgs e) { if (e.Reason == Microsoft.Win32.SessionSwitchReason.SessionLock) locked = true; if (e.Reason == Microsoft.Win32.SessionSwitchReason.SessionUnlock) locked = false; lastCheck = -9; }
  void OnDisplay(object s, EventArgs e) { var b = Screen.PrimaryScreen.Bounds; if (b.Width == scene.W && b.Height == scene.H) return; if (surf != null) surf.DestroyHandle(); surf = null; Build(); }
  void Build() {
    var b = Screen.PrimaryScreen.Bounds; scene = new Scene(file, b.Width, b.Height); if (!Force) scene.Load(Mem0, ref t);
    var bi = new Win.BMI { Size = 40, W = b.Width, H = -b.Height, Planes = 1, Bits = 32 }; IntPtr p; mem = Win.CreateCompatibleDC(IntPtr.Zero); Win.SelectObject(mem, Win.CreateDIBSection(mem, ref bi, 0, out p, IntPtr.Zero, 0)); bits = (int*)p;
    scene.Reset(bits); scene.Render(bits, t, 0); Attach();
    System.Runtime.GCSettings.LargeObjectHeapCompactionMode = System.Runtime.GCLargeObjectHeapCompactionMode.CompactOnce; GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
  }
  string Mem0 { get { return Path.Combine(Path.GetDirectoryName(file), "universe.bin"); } } double savedT; void Keep(bool wait = false) { if (Force || Demo || t - savedT < 1) return; savedT = t; scene.Save(Mem0, t, wait); }
  void OnEnd(object s, Microsoft.Win32.SessionEndingEventArgs e) { Keep(true); }
  void Attach() {
    IntPtr prog = Win.FindWindow("Progman", null), r; if (prog == IntPtr.Zero) return;
    Win.SendMessageTimeout(prog, 0x052C, (IntPtr)0xD, (IntPtr)1, 0, 1000, out r);
    IntPtr view = Win.FindWindowEx(prog, IntPtr.Zero, "SHELLDLL_DefView", null), parent = prog;
    if (view == IntPtr.Zero) { // older desktop layout
      IntPtr host = IntPtr.Zero; Win.EnumWindows((h, l) => { if (Win.FindWindowEx(h, IntPtr.Zero, "SHELLDLL_DefView", null) != IntPtr.Zero) host = h; return true; }, IntPtr.Zero);
      parent = Win.FindWindowEx(IntPtr.Zero, host, "WorkerW", null); if (parent == IntPtr.Zero) return;
    }
    surf = new Surface(parent, view, scene.W, scene.H, mem); surf.Blit();
  }
  static bool Covered() {
    var wa = Screen.PrimaryScreen.WorkingArea; bool hit = false; var sb = new System.Text.StringBuilder(64);
    Win.EnumWindows((h, l) => {
      if (!Win.IsWindowVisible(h) || Win.IsIconic(h)) return true; Win.RECT r; Win.GetWindowRect(h, out r);
      if (r.L > wa.Left + 8 || r.T > wa.Top + 8 || r.R < wa.Right - 8 || r.B < wa.Bottom - 8) return true;
      if ((Win.GetWindowLong(h, -20) & 0x20) != 0) return true; int cl; if (Win.DwmGetWindowAttribute(h, 14, out cl, 4) == 0 && cl != 0) return true;
      sb.Length = 0; Win.GetClassName(h, sb, 64); string c = sb.ToString(); if (c == "Progman" || c == "WorkerW") return true;
      hit = true; return false; }, IntPtr.Zero);
    return hit;
  }
  public static string Trace; double tStart = -1, tEnd; bool tSleep;
  void Tick(object s, EventArgs e) {
    if (Trace == null) { Tick0(); return; } double a = sw.Elapsed.TotalMilliseconds; bool was = sleeping; int g = GC.CollectionCount(2); double t1 = t; Tick0(); double b = sw.Elapsed.TotalMilliseconds;
    if (tStart > 0 && (b - a > 30 || a - tStart > 130 || was != sleeping)) File.AppendAllText(Trace, (a / 1000).ToString("F1") + "s gap " + (a - tStart).ToString("F0") + " work " + (b - a).ToString("F0") + " render " + rMs.ToString("F0") + " check " + cMs.ToString("F0") + " save " + kMs.ToString("F0") + " gc " + (GC.CollectionCount(2) - g) + (sleeping ? " SLEEP" : "") + (was != sleeping ? " switched" : "") + "\r\n"); tStart = a; rMs = cMs = kMs = 0;
  }
  double rMs, cMs, kMs;
  void Tick0() {
    double now = sw.Elapsed.TotalSeconds; float dt = (float)Math.Min(.1, now - last); last = now;
    if (now - lastCheck > .5) {
      lastCheck = now; if (surf == null || !Win.IsWindow(surf.Handle)) { surf = null; Attach(); }
      double c0 = sw.Elapsed.TotalMilliseconds; sleeping = user || locked || SystemInformation.PowerStatus.PowerLineStatus == PowerLineStatus.Offline || (!Force && !Open && Covered());
      cMs = sw.Elapsed.TotalMilliseconds - c0; if (t - savedT > 120 || (sleeping && t - savedT > 15)) { c0 = sw.Elapsed.TotalMilliseconds; Keep(); kMs = sw.Elapsed.TotalMilliseconds - c0; } if (sleeping) { if (timer.Interval != 250) timer.Interval = 250; } else if (timer.Interval == 250) timer.Interval = Frame;
    }
    if (!tidy && now > 1.5) { tidy = true; System.Runtime.GCSettings.LargeObjectHeapCompactionMode = System.Runtime.GCLargeObjectHeapCompactionMode.CompactOnce; GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect(); }
    if (sleeping || surf == null) return; t += dt; if (Boom) { Boom = false; scene.Event(t, 4); scene.Group(3); }
    Win.PT c; bool on = Win.GetCursorPos(out c); if (Demo) { c.X = (int)(scene.W * (.75 + .15 * Math.Cos(t * 1.5))); c.Y = (int)(scene.H * (.5 + .3 * Math.Sin(t * 1.5))); }
    else if (on && (c.X != old.X || c.Y != old.Y)) { old = c; var sb = new System.Text.StringBuilder(64); Win.GetClassName(Win.WindowFromPoint(c), sb, 64); string n = sb.ToString(); over = n == "SysListView32" || n == "SHELLDLL_DefView" || n == "Progman" || n == "WorkerW"; moved = now; }
    { var wa = Screen.PrimaryScreen.WorkingArea; scene.PadX = wa.Right - 48; scene.PadY = wa.Bottom - 48; int dx = c.X - scene.PadX, dy = c.Y - scene.PadY; bool inside = on && dx * dx + dy * dy < 26 * 26, down = (Win.GetAsyncKeyState(SystemInformation.MouseButtonsSwapped ? 2 : 1) & 0x8000) != 0;
      if (down && !wasDown && inside && over) holding = true; if (!down) { if (holding) savedT = Math.Min(savedT, t - 200); holding = false; } wasDown = down; scene.Hold(holding, inside && over, dt); }
    bool near = Demo || (over && now - moved < 2.5); scene.Mouse(near, c.X, c.Y, dt); double r0 = sw.Elapsed.TotalMilliseconds; scene.Render(bits, t, dt); surf.Blit(); rMs = sw.Elapsed.TotalMilliseconds - r0;
    int iv = Demo || near || scene.Busy ? Fast : Frame; if (timer.Interval != iv) timer.Interval = iv;
  }
  protected override void ExitThreadCore() { timer.Stop(); Keep(true); Microsoft.Win32.SystemEvents.SessionEnding -= OnEnd; tray.Visible = false; if (surf != null) surf.DestroyHandle(); Microsoft.Win32.SystemEvents.SessionSwitch -= OnSession; Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= OnDisplay; base.ExitThreadCore(); }
}

unsafe static class Program {
  [STAThread] static void Main(string[] a) {
    Win.SetProcessDPIAware(); string f = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "sky.png");
    if (a.Length >= 2 && a[0] == "--lifefast") { var b = Screen.PrimaryScreen.Bounds; var ci = System.Globalization.CultureInfo.InvariantCulture; if (a.Length == 9) { Scene.EV = float.Parse(a[8], ci); Scene.LR = float.Parse(a[6], ci); Scene.HT = float.Parse(a[7], ci); Scene.HG = float.Parse(a[2], ci); Scene.HP = float.Parse(a[3], ci); Scene.BR = float.Parse(a[4], ci); Scene.Cool = float.Parse(a[5], ci); } var z = new Scene(f, b.Width, b.Height); string o = z.UniFast(6); var fr = new int[b.Width * b.Height]; fixed (int* p = fr) for (int k = 0; k < 3; k++) { if (k == 0) z.Reset(p); else for (int i = 0; i < 400; i++) z.Step(2); z.Render(p, 5000 * k + 50, .03f); using (var bmp = new Bitmap(b.Width, b.Height, b.Width * 4, PixelFormat.Format32bppRgb, (IntPtr)p)) bmp.Save(a[1] + k + ".png"); } File.WriteAllText(a[1], o); return; }
    if (a.Length == 2 && a[0] == "--rush") { var b = Screen.PrimaryScreen.Bounds; var s = new Scene(f, b.Width, b.Height); var fr = new int[b.Width * b.Height]; string log = ""; var sw = new Stopwatch(); s.PadX = b.Width - 48; s.PadY = b.Height - 96;
      fixed (int* p = fr) { IntPtr pp = (IntPtr)p; s.Reset(p); double t = 50, worst = 0, sum = 0, sim = 0; int n = 0, seen = 0, shot = 0; Action<string> snap = nm => { using (var bmp = new Bitmap(b.Width, b.Height, b.Width * 4, PixelFormat.Format32bppRgb, pp)) bmp.Save(Path.Combine(a[1], nm + ".png")); };
        for (int i = 0; i < 40; i++) { t += .031; s.Hold(false, false, .031f); s.Render(p, t, .031f); } snap("rush-before"); int quietFor = 0;
        for (int i = 0; i < 1900; i++) { t += .031; s.Hold(true, true, .031f); sw.Restart(); s.Render(p, t, .031f); double ms = sw.Elapsed.TotalMilliseconds; sum += ms; worst = Math.Max(worst, ms); n++; sim += .031 * s.Rush; if (s.blasts > seen) { seen = s.blasts; log += " | explosion at " + (i * .031).ToString("F0") + "s"; quietFor = 50; } if (quietFor > 0 && --quietFor == 0 && shot < 3) snap("rush-boom" + shot++); if (i == 250) snap("rush-fast"); }
        log = "held 59 s = " + (sim / 3600).ToString("F1") + " h of sky, ms/frame " + (sum / n).ToString("F1") + " worst " + worst.ToString("F0") + s.Tally().Replace("\n", " ") + log; snap("rush-end"); double back = 0; sum = worst = 0; for (int i = 0; i < 200; i++) { t += .031; s.Hold(false, false, .031f); if (s.Rush > 1) back += .031; sw.Restart(); s.Render(p, t, .031f); double ms = sw.Elapsed.TotalMilliseconds; if (i > 60) sum += ms; worst = Math.Max(worst, ms); } log += " | back to normal in " + back.ToString("F2") + " s, then ms/frame " + (sum / 139).ToString("F1") + " worst " + worst.ToString("F0") + " " + s.PairCheck(); snap("rush-after"); }
      File.WriteAllText(Path.Combine(a[1], "rush.txt"), log); return; }
    if (a.Length == 4 && a[0] == "--size") { int w = int.Parse(a[2]), h = int.Parse(a[3]); var sw = Stopwatch.StartNew(); var s = new Scene(f, w, h); long st = sw.ElapsedMilliseconds; var fr = new int[w * h]; double ms = 0; fixed (int* p = fr) { s.Reset(p); double t = 50; for (int k = 0; k < 4; k++) s.Put(k, w * (.62f + .08f * k), h * (.3f + .13f * k), 250); s.Render(p, t, .03f); sw.Restart(); for (int i = 0; i < 60; i++) { t += .045; s.Render(p, t, .045f); } ms = sw.Elapsed.TotalMilliseconds / 60; using (var bmp = new Bitmap(w, h, w * 4, PixelFormat.Format32bppRgb, (IntPtr)p)) bmp.Save(Path.Combine(a[1], "size" + w + "x" + h + ".png")); } File.WriteAllText(Path.Combine(a[1], "size" + w + "x" + h + ".txt"), w + "x" + h + " start " + st + " ms, " + ms.ToString("F1") + " ms/frame"); return; }
    if (a.Length == 2 && a[0] == "--look") {
      var b = Screen.PrimaryScreen.Bounds; var s = new Scene(f, b.Width, b.Height); var fr = new int[b.Width * b.Height]; string log = ""; var sw = Stopwatch.StartNew(); 
      fixed (int* p = fr) { s.Reset(p); for (int k = 0; k < 6; k++) { for (int i = 0; i < (k == 2 ? 15 : 700) && k > 0; i++) s.Step(1); s.Render(p, 5000 * k + 20, .03f); using (var bmp = new Bitmap(b.Width, b.Height, b.Width * 4, PixelFormat.Format32bppRgb, (IntPtr)p)) bmp.Save(Path.Combine(a[1], "look" + k + ".png")); }
        double t = 90000; s.Render(p, t, .03f); sw.Restart(); double worst = 0; for (int i = 0; i < 300; i++) { double z = sw.Elapsed.TotalMilliseconds; t += .066; s.Render(p, t, .066f); worst = Math.Max(worst, sw.Elapsed.TotalMilliseconds - z); } log += " | calm ms/frame " + (sw.Elapsed.TotalMilliseconds / 300).ToString("F2") + " worst " + worst.ToString("F1"); }
      { var mxi = new int[fr.Length]; var pr = new int[fr.Length]; double t = 99000, big = 0, sum = 0; fixed (int* p = fr) for (int i = 0; i < 600; i++) { t += .066; s.Render(p, t, .066f); if (i % 5 == 0) { s.Snap(pr, i == 0, ref big, ref sum); }
          for (int q = 0; q < fr.Length; q++) { int c = fr[q], m = mxi[q]; if ((c >> 8 & 255) > (m >> 8 & 255)) mxi[q] = c; } }
        log += new Scene(f, b.Width, b.Height).PhysTest(); log += " | gas change per refresh mean " + (sum / 119).ToString("F3") + " max " + big.ToString("F3"); fixed (int* p = mxi) using (var bmp = new Bitmap(b.Width, b.Height, b.Width * 4, PixelFormat.Format32bppRgb, (IntPtr)p)) bmp.Save(Path.Combine(a[1], "trail.png")); }
      File.WriteAllText(Path.Combine(a[1], "look.txt"), log); return; }
    if (a.Length == 2 && a[0] == "--relics") { Scene.Warm = 120; var b = Screen.PrimaryScreen.Bounds; var s = new Scene(f, b.Width, b.Height); var fr = new int[b.Width * b.Height]; var sw = new Stopwatch(); string log = "";
      fixed (int* p = fr) { s.Reset(p); double t = 50; s.Render(p, t, .03f); sw.Start(); for (int i = 0; i < 60; i++) { t += .045; s.Render(p, t, .045f); } { sw.Restart(); s.Explode(t); log += "explosion setup " + sw.Elapsed.TotalMilliseconds.ToString("F0") + " ms "; } log += "without " + (sw.Elapsed.TotalMilliseconds / 60).ToString("F2"); s.Put(0, 900, 250, 600); s.Put(1, 1180, 180, 300); s.Put(2, 1130, 470, 230); s.Put(3, 800, 520, 300); sw.Restart(); for (int i = 0; i < 60; i++) { t += .045; s.Render(p, t, .045f); } log += " with four relics " + (sw.Elapsed.TotalMilliseconds / 60).ToString("F2") + " ms/frame";
        using (var bmp = new Bitmap(b.Width, b.Height, b.Width * 4, PixelFormat.Format32bppRgb, (IntPtr)p)) bmp.Save(Path.Combine(a[1], "relics.png"));
        string m = Path.Combine(a[1], "u.bin"); sw.Restart(); s.Save(m, t); log += " | save ms " + sw.ElapsedMilliseconds + " bytes " + new FileInfo(m).Length; var z = new Scene(f, b.Width, b.Height); string z0 = z.Print(); double t2 = 0; bool ok = z.Load(m, ref t2); log += " | reload " + ok + " same " + (z.Print() == s.Print()) + " time " + (t2 == t); z.Reset(p); z.Render(p, t2, 0); using (var bmp = new Bitmap(b.Width, b.Height, b.Width * 4, PixelFormat.Format32bppRgb, (IntPtr)p)) bmp.Save(Path.Combine(a[1], "resumed.png"));
        var raw = File.ReadAllBytes(m); Array.Resize(ref raw, raw.Length / 2); File.WriteAllBytes(m, raw); string before = z.Print(); log += " | broken file refused " + !z.Load(m, ref t2) + " and sky untouched " + (z.Print() == before);
        s.Put(3, 1000, 380, 1499.5f); for (int i = 0; i < 150; i++) { t += .045; s.Render(p, t, .045f); } using (var bmp = new Bitmap(b.Width, b.Height, b.Width * 4, PixelFormat.Format32bppRgb, (IntPtr)p)) bmp.Save(Path.Combine(a[1], "merge.png")); }
      File.WriteAllText(Path.Combine(a[1], "relics.txt"), log); return; }
    if (a.Length == 2 && a[0] == "--life") { var b = Screen.PrimaryScreen.Bounds; var sw = Stopwatch.StartNew(); var s = new Scene(f, b.Width, b.Height); string o = "start ms " + sw.ElapsedMilliseconds; sw.Restart(); o += " " + s.UniTest(4) + s.Tally() + " ms/step " + (sw.Elapsed.TotalMilliseconds / 14400).ToString("F2"); File.WriteAllText(a[1], o + "\n"); return; }
    if (a.Length == 2 && a[0] == "--test") { Scene.Warm = 20;
      var b = Screen.PrimaryScreen.Bounds; var sw = Stopwatch.StartNew(); var s = new Scene(f, b.Width, b.Height); string log = "cat share " + s.CatShare + " live blocks " + s.LiveShare + " prep ms " + sw.ElapsedMilliseconds + " stars " + s.StarCount; var fr = new int[b.Width * b.Height];
      fixed (int* p = fr) { s.Reset(p); double t = 0; sw.Restart(); int n = 0;
        for (int shot = 0; shot < 3; shot++) { double end = new[] { 0, 10, 120 }[shot]; while (t < end) { t += .066; s.Render(p, t, .066f); n++; } if (shot == 0) s.Render(p, 0, 0);
          using (var bmp = new Bitmap(b.Width, b.Height, b.Width * 4, PixelFormat.Format32bppRgb, (IntPtr)p)) bmp.Save(Path.Combine(a[1], "shot" + shot + ".png")); if (shot == 1) sw.Stop(); if (shot == 1) log += " ms/frame " + (sw.Elapsed.TotalMilliseconds / n).ToString("F2"); } }
      fixed (int* p = fr) { double t = 200; s.Render(p, t, .03f); sw.Restart(); for (int i = 0; i < 60; i++) { t += .033; s.Mouse(true, b.Width * .74f, b.Height * .62f, .033f); if (i == 38) s.Launch(0, 1); s.Render(p, t, .033f); } log += " mouse+meteor ms/frame " + (sw.Elapsed.TotalMilliseconds / 60).ToString("F2");
        using (var bmp = new Bitmap(b.Width, b.Height, b.Width * 4, PixelFormat.Format32bppRgb, (IntPtr)p)) bmp.Save(Path.Combine(a[1], "mouse.png"));
        for (int i = 0; i < 90; i++) { t += .033; s.Mouse(false, 0, 0, .033f); s.Render(p, t, .033f); } using (var bmp = new Bitmap(b.Width, b.Height, b.Width * 4, PixelFormat.Format32bppRgb, (IntPtr)p)) bmp.Save(Path.Combine(a[1], "after.png")); }
      fixed (int* p = fr) { double t = 5.4 * 60; for (int q = 0; q < 4; q++) { t = 5.4 * (60 + q) + new[] { 5.3, 2.3, 0, 0 }[q]; if (q > 1) { s.Twitch(t); t += q == 2 ? .08 : .24; } s.Render(p, t, .03f); using (var bmp = new Bitmap(b.Width, b.Height, b.Width * 4, PixelFormat.Format32bppRgb, (IntPtr)p)) bmp.Save(Path.Combine(a[1], "cat" + q + ".png")); } }
      fixed (int* p = fr) for (int k = 0; k < 5; k++) { var z = new Scene(f, b.Width, b.Height); z.Reset(p); double t = 20; z.Render(p, t, .03f); if (k < 4) z.Event(t, 4); else z.Group(4); double end = t + new[] { 1.4, 5, 11, 21, 1.35 }[k]; int c = 0; sw.Restart(); while (t < end) { t += .033; z.Render(p, t, .033f); c++; } log += " | event" + k + " " + (sw.Elapsed.TotalMilliseconds / c).ToString("F1"); using (var bmp = new Bitmap(b.Width, b.Height, b.Width * 4, PixelFormat.Format32bppRgb, (IntPtr)p)) bmp.Save(Path.Combine(a[1], "ev" + k + ".png")); }
      { var z = new Scene(f, b.Width, b.Height); fixed (int* p = fr) { z.Reset(p); z.Render(p, 0, .03f); } log += " | " + z.Rates(300); }
      File.WriteAllText(Path.Combine(a[1], "log.txt"), log); return; }
    App.Demo = Array.IndexOf(a, "--demo") >= 0; App.Force = Array.IndexOf(a, "--force") >= 0; App.Boom = Array.IndexOf(a, "--boom") >= 0; App.Open = Array.IndexOf(a, "--open") >= 0; { int k = Array.IndexOf(a, "--trace"); if (k >= 0 && k + 1 < a.Length) App.Trace = a[k + 1]; }
    bool first; using (var mx = new Mutex(true, "LivingSky-instance", out first)) { if (!first) return; if (Array.IndexOf(a, "--low") >= 0) Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.BelowNormal; else Win.FullSpeed(); Application.Run(new App(f)); }
  }
}
