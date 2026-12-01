// ============================================================
//  奶娃 · 上班鼓励器  v1.0
//  形象：LIN4RUN / naiwa-desktop-pet 的奶娃帧素材（.nwp 解包）
//  音效：原版笑声.wav / cry.wav（同源）
//  技术：UpdateLayeredWindow 透明异形窗口 + WS_EX_NOACTIVATE 不抢焦点
// ============================================================
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Media;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace NaiwaPet
{
    public enum Mood { Idle, Happy, Laugh, Surprised, Sleep, Rest, Cheer, Dance, Walk }

    // ---------------------------------------------------------- P/Invoke
    static class Native
    {
        [StructLayout(LayoutKind.Sequential)]
        public struct POINT { public int X; public int Y; public POINT(int x, int y) { X = x; Y = y; } }
        [StructLayout(LayoutKind.Sequential)]
        public struct SIZE { public int cx; public int cy; public SIZE(int w, int h) { cx = w; cy = h; } }
        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        public struct BLENDFUNCTION { public byte BlendOp; public byte BlendFlags; public byte SourceConstantAlpha; public byte AlphaFormat; }
        [StructLayout(LayoutKind.Sequential)]
        public struct RECT { public int Left; public int Top; public int Right; public int Bottom; }
        [StructLayout(LayoutKind.Sequential)]
        public struct BITMAPINFOHEADER
        {
            public uint biSize;
            public int biWidth;
            public int biHeight;
            public ushort biPlanes;
            public ushort biBitCount;
            public uint biCompression;
            public uint biSizeImage;
            public int biXPelsPerMeter;
            public int biYPelsPerMeter;
            public uint biClrUsed;
            public uint biClrImportant;
        }

        public const int ULW_ALPHA = 0x00000002;
        public const byte AC_SRC_OVER = 0x00;
        public const byte AC_SRC_ALPHA = 0x01;

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref POINT pptDst, ref SIZE psize,
            IntPtr hdcSrc, ref POINT pptSrc, int crKey, ref BLENDFUNCTION pblend, int dwFlags);

        [DllImport("user32.dll")] public static extern IntPtr GetDC(IntPtr hWnd);
        [DllImport("user32.dll")] public static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);
        [DllImport("gdi32.dll")] public static extern IntPtr CreateCompatibleDC(IntPtr hdc);
        [DllImport("gdi32.dll")] public static extern bool DeleteDC(IntPtr hdc);
        [DllImport("gdi32.dll")] public static extern IntPtr SelectObject(IntPtr hdc, IntPtr h);
        [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr h);
        // 直接建 DIB 段，绕开 GetHbitmap 的 DDB 转换（那一步会触发 GDI halftone 抖动，在画面上表现为棋盘格）
        [DllImport("gdi32.dll")] public static extern IntPtr CreateDIBSection(IntPtr hdc, ref BITMAPINFOHEADER pbmi, uint usage, out IntPtr ppvBits, IntPtr hSection, uint offset);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT r);
        [DllImport("user32.dll")] public static extern bool DestroyIcon(IntPtr hIcon);
        [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    }

    // ---------------------------------------------------------- 设置
    class AppSettings
    {
        public float Scale = 1.15f;
        public float Opacity = 1.0f;
        public bool ShowCountdown = true;
        public string WorkStart = "10:00";
        public string WorkEnd = "22:00";
        public int RestMinutes = 45;
        public bool AutoStart = false;
        public bool HideOnFullscreen = true;
        public bool SoundOn = true;
        public int X = -99999;
        public int Y = -99999;
        public string FirstDate = "";
        public string TodayDate = "";
        public string TodayStart = "";

        readonly string _path;
        public AppSettings(string path) { _path = path; Load(); }

        public void Load()
        {
            try
            {
                if (!File.Exists(_path)) return;
                foreach (string raw in File.ReadAllLines(_path, Encoding.UTF8))
                {
                    int i = raw.IndexOf('=');
                    if (i <= 0) continue;
                    string k = raw.Substring(0, i).Trim();
                    string v = raw.Substring(i + 1).Trim();
                    switch (k)
                    {
                        case "Scale": float.TryParse(v, out Scale); break;
                        case "Opacity": float.TryParse(v, out Opacity); break;
                        case "ShowCountdown": ShowCountdown = v == "1"; break;
                        case "WorkStart": WorkStart = v; break;
                        case "WorkEnd": WorkEnd = v; break;
                        case "RestMinutes": int.TryParse(v, out RestMinutes); break;
                        case "AutoStart": AutoStart = v == "1"; break;
                        case "HideOnFullscreen": HideOnFullscreen = v == "1"; break;
                        case "SoundOn": SoundOn = v == "1"; break;
                        case "X": int.TryParse(v, out X); break;
                        case "Y": int.TryParse(v, out Y); break;
                        case "FirstDate": FirstDate = v; break;
                        case "TodayDate": TodayDate = v; break;
                        case "TodayStart": TodayStart = v; break;
                    }
                }
                if (Scale < 0.6f || Scale > 2.0f) Scale = 1.0f;
                if (Opacity < 0.3f || Opacity > 1.0f) Opacity = 1.0f;
            }
            catch { }
        }

        public void Save()
        {
            try
            {
                var sb = new StringBuilder();
                sb.AppendLine("Scale=" + Scale.ToString("0.00"));
                sb.AppendLine("Opacity=" + Opacity.ToString("0.00"));
                sb.AppendLine("ShowCountdown=" + (ShowCountdown ? "1" : "0"));
                sb.AppendLine("WorkStart=" + WorkStart);
                sb.AppendLine("WorkEnd=" + WorkEnd);
                sb.AppendLine("RestMinutes=" + RestMinutes);
                sb.AppendLine("AutoStart=" + (AutoStart ? "1" : "0"));
                sb.AppendLine("HideOnFullscreen=" + (HideOnFullscreen ? "1" : "0"));
                sb.AppendLine("SoundOn=" + (SoundOn ? "1" : "0"));
                sb.AppendLine("X=" + ((int)X));
                sb.AppendLine("Y=" + ((int)Y));
                sb.AppendLine("FirstDate=" + FirstDate);
                sb.AppendLine("TodayDate=" + TodayDate);
                sb.AppendLine("TodayStart=" + TodayStart);
                File.WriteAllText(_path, sb.ToString(), Encoding.UTF8);
            }
            catch { }
        }
    }

    // ---------------------------------------------------------- 鼓励语料
    static class Lines
    {
        public static readonly List<string> Pool = new List<string>();

        static readonly string[] Builtin = new string[]
        {
            "今天也是元气满满的一天呀",
            "你已经比昨天更熟练一点点了",
            "坐直一点，肩膀放下来",
            "喝口水吧，嗓子要保护好",
            "做不完的活，明天还在等你",
            "别在这儿较劲，先歇一分钟",
            "眼睛离屏幕远一点，眨两下",
            "今天挣的钱是实打实的",
            "慢一点也没关系，别急",
            "站起来走两步，血要流动",
            "你已经坚持很久了，真棒",
            "深呼吸三次，把肩松下来",
            "这点事，难不倒你",
            "还有一会儿就下班啦",
            "老板不在，节奏你自己定",
            "写完这段就奖励自己一口水",
            "腰挺直，腿别翘",
            "今天也是按时上班的好孩子",
            "你写得挺好的，别怀疑自己",
            "累了就趴一会儿，我帮你看着"
        };

        public static void Init(string dir)
        {
            Pool.Clear();
            Pool.AddRange(Builtin);
            try
            {
                string extra = Path.Combine(dir, "鼓励语.txt");
                if (File.Exists(extra))
                {
                    foreach (string l in File.ReadAllLines(extra, Encoding.UTF8))
                    {
                        string t = l.Trim();
                        if (t.Length > 0 && !t.StartsWith("#")) Pool.Add(t);
                    }
                }
            }
            catch { }
        }

        static readonly Random Rnd = new Random();
        public static string Pick()
        {
            if (Pool.Count == 0) return "今天也一起加油";
            return Pool[Rnd.Next(Pool.Count)];
        }
    }

    // ---------------------------------------------------------- 音效
    static class Sound
    {
        static SoundPlayer _laugh, _cry;
        static string _dancePath;
        static bool _on = true;
        static bool _danceOpen;

        // SoundPlayer 只认 wav，mp3 交给 winmm 的 MCI
        [DllImport("winmm.dll", CharSet = CharSet.Unicode)]
        static extern int mciSendString(string command, IntPtr ret, int retlen, IntPtr hwnd);

        public static void Init(string dir, bool on)
        {
            _on = on;
            try
            {
                string l = Path.Combine(dir, "sound\\laugh.wav");
                if (File.Exists(l)) { _laugh = new SoundPlayer(l); _laugh.Load(); }
            }
            catch { }
            try
            {
                string c = Path.Combine(dir, "sound\\cry.wav");
                if (File.Exists(c)) { _cry = new SoundPlayer(c); _cry.Load(); }
            }
            catch { }
            try
            {
                string d = Path.Combine(dir, "sound\\dance.mp3");
                if (File.Exists(d)) _dancePath = d;
            }
            catch { }
        }

        public static void SetOn(bool on) { _on = on; if (!on) StopAll(); }

        public static void PlayLaugh() { if (!_on || _laugh == null) return; try { _laugh.Play(); } catch { } }
        public static void PlayCry() { if (!_on || _cry == null) return; try { _cry.Play(); } catch { } }

        public static void PlayDance()
        {
            if (!_on || _dancePath == null) return;
            try
            {
                CloseDance();
                if (mciSendString("open \"" + _dancePath + "\" type mpegvideo alias naiwaDance", IntPtr.Zero, 0, IntPtr.Zero) != 0) return;
                _danceOpen = true;
                mciSendString("play naiwaDance", IntPtr.Zero, 0, IntPtr.Zero);
            }
            catch { }
        }

        public static void CloseDance()
        {
            if (!_danceOpen) return;
            try { mciSendString("close naiwaDance", IntPtr.Zero, 0, IntPtr.Zero); } catch { }
            _danceOpen = false;
        }

        public static void StopAll()
        {
            try { if (_laugh != null) _laugh.Stop(); } catch { }
            try { if (_cry != null) _cry.Stop(); } catch { }
            CloseDance();
        }
    }

    // ---------------------------------------------------------- 帧序列
    class FrameSeq
    {
        readonly string _dir;
        readonly int _srcW, _srcH;
        readonly int _dispW, _dispH;
        public readonly int Count;
        public readonly float Fps;
        readonly Dictionary<int, Bitmap> _cache = new Dictionary<int, Bitmap>();
        readonly List<int> _order = new List<int>();
        const int MaxCache = 130;

        public FrameSeq(string dir, int srcW, int srcH, int dispH, float fps)
        {
            _dir = dir;
            _srcW = srcW;
            _srcH = srcH;
            _dispH = dispH;
            _dispW = Math.Max(1, (int)Math.Round((double)srcW * dispH / srcH));
            Count = Directory.Exists(dir) ? Directory.GetFiles(dir, "*.png").Length : 0;
            if (Count > 0) Fps = fps;
        }

        public void SetFps(float f) { }

        public int DispW { get { return _dispW; } }
        public int DispH { get { return _dispH; } }

        string FramePath(int idx)
        {
            string a = Path.Combine(_dir, string.Format("{0:0000}.png", idx));
            if (File.Exists(a)) return a;
            string b = Path.Combine(_dir, string.Format("{0:00}.png", idx));
            if (File.Exists(b)) return b;
            return a;
        }

        public Bitmap Get(int idx)
        {
            if (Count <= 0) return null;
            idx = ((idx % Count) + Count) % Count;
            if (_cache.ContainsKey(idx))
            {
                _order.Remove(idx);
                _order.Add(idx);
                return _cache[idx];
            }

            Bitmap bmp = LoadScaled(idx);
            if (bmp == null) return null;
            _cache[idx] = bmp;
            _order.Add(idx);
            while (_order.Count > MaxCache)
            {
                int old = _order[0];
                _order.RemoveAt(0);
                Bitmap ob = _cache[old];
                _cache.Remove(old);
                if (ob != null) { try { ob.Dispose(); } catch { } }
            }
            return bmp;
        }

        // 面积平均降采样（Box filter）：每个目标像素覆盖的源像素做 alpha 加权平均。
        // 源图带高频噪点，双三次缩小会与像素网格干涉出摩尔纹（棋盘格），面积平均相当于低通滤波，可彻底消除。
        static Bitmap DownscaleArea(Image src, int dw, int dh)
        {
            Bitmap dst = new Bitmap(dw, dh, PixelFormat.Format32bppArgb);
            using (Bitmap sbit = new Bitmap(src))
            {
                BitmapData sd = sbit.LockBits(new Rectangle(0, 0, sbit.Width, sbit.Height),
                    ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                BitmapData dd = dst.LockBits(new Rectangle(0, 0, dw, dh),
                    ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
                try
                {
                    int sw = sbit.Width, sh = sbit.Height;
                    int sstride = sd.Stride, dstride = dd.Stride;
                    byte[] sbuf = new byte[sstride * sh];
                    byte[] dbuf = new byte[dstride * dh];
                    Marshal.Copy(sd.Scan0, sbuf, 0, sbuf.Length);

                    for (int y = 0; y < dh; y++)
                    {
                        int y0 = y * sh / dh;
                        int y1 = (y + 1) * sh / dh;
                        if (y1 <= y0) y1 = y0 + 1;
                        for (int x = 0; x < dw; x++)
                        {
                            int x0 = x * sw / dw;
                            int x1 = (x + 1) * sw / dw;
                            if (x1 <= x0) x1 = x0 + 1;
                            long sumA = 0, sumR = 0, sumG = 0, sumB = 0;
                            int n = 0;
                            for (int yy = y0; yy < y1; yy++)
                            {
                                int row = yy * sstride;
                                for (int xx = x0; xx < x1; xx++)
                                {
                                    int i = row + xx * 4;
                                    int a = sbuf[i + 3];
                                    sumA += a;
                                    sumB += (long)sbuf[i] * a;
                                    sumG += (long)sbuf[i + 1] * a;
                                    sumR += (long)sbuf[i + 2] * a;
                                    n++;
                                }
                            }
                            int di = y * dstride + x * 4;
                            if (sumA <= 0)
                            {
                                dbuf[di] = 0; dbuf[di + 1] = 0; dbuf[di + 2] = 0; dbuf[di + 3] = 0;
                            }
                            else
                            {
                                dbuf[di] = (byte)(sumB / sumA);
                                dbuf[di + 1] = (byte)(sumG / sumA);
                                dbuf[di + 2] = (byte)(sumR / sumA);
                                dbuf[di + 3] = (byte)(sumA / n);
                            }
                        }
                    }
                    Marshal.Copy(dbuf, 0, dd.Scan0, dbuf.Length);
                }
                finally
                {
                    dst.UnlockBits(dd);
                    sbit.UnlockBits(sd);
                }
            }
            return dst;
        }

        Bitmap LoadScaled(int idx)
        {
            try
            {
                string p = FramePath(idx);
                using (Image src = Image.FromFile(p))
                {
                    // 放大场景（比如 dance 素材只有 128x186）不能先减半，否则细节直接丢一半；
                    // 只有缩小才走「减半 → 双三次微调」的防摩尔纹路径。
                    if (_dispW >= src.Width || _dispH >= src.Height)
                    {
                        Bitmap big = new Bitmap(_dispW, _dispH, PixelFormat.Format32bppArgb);
                        using (Graphics g = Graphics.FromImage(big))
                        {
                            g.CompositingMode = CompositingMode.SourceCopy;
                            g.CompositingQuality = CompositingQuality.HighQuality;
                            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                            g.SmoothingMode = SmoothingMode.HighQuality;
                            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                            g.DrawImage(src, new Rectangle(0, 0, _dispW, _dispH));
                        }
                        return big;
                    }

                    int mw = Math.Max(1, src.Width / 2);
                    int mh = Math.Max(1, src.Height / 2);
                    Bitmap mid = DownscaleArea(src, mw, mh);
                    Bitmap fin = new Bitmap(_dispW, _dispH, PixelFormat.Format32bppArgb);
                    using (Graphics g = Graphics.FromImage(fin))
                    {
                        g.CompositingMode = CompositingMode.SourceCopy;
                        g.CompositingQuality = CompositingQuality.HighQuality;
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.SmoothingMode = SmoothingMode.HighQuality;
                        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        g.DrawImage(mid, new Rectangle(0, 0, _dispW, _dispH));
                    }
                    mid.Dispose();
                    return fin;
                }
            }
            catch { return null; }
        }

        // 预加载若干帧（启动时避免首帧空白）
        public void Preload(int n)
        {
            for (int i = 0; i < Math.Min(n, Count); i++) Get(i);
        }

        public void Clear()
        {
            foreach (var b in _cache.Values) { try { b.Dispose(); } catch { } }
            _cache.Clear();
            _order.Clear();
        }
    }

    // ---------------------------------------------------------- UI 绘制
    static class Ui
    {
        static readonly Color PanelBg = Color.FromArgb(244, 255, 253, 247);
        static readonly Color PanelEdge = Color.FromArgb(255, 232, 205, 160);
        static readonly Color TextInk = Color.FromArgb(255, 78, 58, 40);

        static Font MkFont(float px, FontStyle st)
        {
            try { return new Font("Microsoft YaHei UI", px, st, GraphicsUnit.Pixel); }
            catch { }
            try { return new Font("Microsoft YaHei", px, st, GraphicsUnit.Pixel); }
            catch { return new Font(FontFamily.GenericSansSerif, px, st, GraphicsUnit.Pixel); }
        }

        public static GraphicsPath RoundRect(RectangleF r, float rad)
        {
            var p = new GraphicsPath();
            if (rad <= 0.5f) { p.AddRectangle(r); return p; }
            float d = rad * 2f;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void Pill(Graphics g, float cx, float y, float s, string text)
        {
            using (var f = MkFont(12 * s, FontStyle.Bold))
            {
                SizeF sz = g.MeasureString(text, f);
                float w = sz.Width + 26 * s;
                float h = 24 * s;
                var r = new RectangleF(cx - w / 2, y, w, h);
                using (var gp = RoundRect(r, h / 2))
                    using (var b = new SolidBrush(Color.FromArgb(174, 52, 42, 34)))
                        g.FillPath(b, gp);
                using (var b = new SolidBrush(Color.FromArgb(255, 255, 246, 230)))
                {
                    var sf = new StringFormat();
                    sf.Alignment = StringAlignment.Center;
                    sf.LineAlignment = StringAlignment.Center;
                    g.DrawString(text, f, b, r, sf);
                    sf.Dispose();
                }
            }
        }

        public static void Bubble(Graphics g, RectangleF r, float s, string text, float tailX, float tailY)
        {
            using (var gp = new GraphicsPath())
            {
                gp.AddPath(RoundRect(r, 12 * s), true);
                gp.AddPolygon(new PointF[]
                {
                    new PointF(r.X - 1, r.Y + r.Height * 0.40f),
                    new PointF(r.X - 1, r.Y + r.Height * 0.70f),
                    new PointF(tailX, tailY)
                });
                using (var b = new SolidBrush(Color.FromArgb(242, 255, 253, 246))) g.FillPath(b, gp);
                using (var pen = new Pen(PanelEdge, 1.4f * s)) g.DrawPath(pen, gp);
            }

            using (var f = MkFont(13 * s, FontStyle.Regular))
            using (var b = new SolidBrush(TextInk))
            {
                var sf = new StringFormat();
                sf.Alignment = StringAlignment.Near;
                sf.LineAlignment = StringAlignment.Center;
                g.DrawString(text, f, b,
                    new RectangleF(r.X + 14 * s, r.Y + 8 * s, r.Width - 28 * s, r.Height - 16 * s), sf);
                sf.Dispose();
            }
        }

        public static void Sign(Graphics g, float x, float y, float s, string text)
        {
            float w = 110 * s, h = 46 * s;
            var r = new RectangleF(x, y - h - 4 * s, w, h);
            using (var pen = new Pen(Color.FromArgb(255, 198, 158, 116), 3f * s))
                g.DrawLine(pen, x + 10 * s, y - 2 * s, x + 14 * s, y - h + 10 * s);
            using (var gp = RoundRect(r, 10 * s))
            {
                using (var b = new SolidBrush(PanelBg)) g.FillPath(b, gp);
                using (var pen = new Pen(PanelEdge, 1.6f * s)) g.DrawPath(pen, gp);
            }
            using (var f = MkFont(13 * s, FontStyle.Bold))
            using (var b = new SolidBrush(Color.FromArgb(255, 158, 92, 52)))
            {
                var sf = new StringFormat();
                sf.Alignment = StringAlignment.Center;
                sf.LineAlignment = StringAlignment.Center;
                sf.FormatFlags = StringFormatFlags.NoWrap;
                g.DrawString(text, f, b, r, sf);
                sf.Dispose();
            }
        }

        public static void Confetti(Graphics g, float cx, float cy, float s, float t)
        {
            Color[] cols = new Color[]
            {
                Color.FromArgb(255, 255, 138, 128), Color.FromArgb(255, 255, 204, 102),
                Color.FromArgb(255, 130, 202, 240), Color.FromArgb(255, 168, 220, 160),
                Color.FromArgb(255, 220, 170, 240)
            };
            for (int i = 0; i < 16; i++)
            {
                float phase = i * 0.7f;
                float px = cx + (float)Math.Sin(phase + t * 1.4f) * (92 * s);
                float py = cy - 150 * s + ((i * 41 + t * 150) % (240 * s));
                using (var b = new SolidBrush(cols[i % cols.Length]))
                    g.FillRectangle(b, px, py, 6 * s, 4.2f * s);
            }
        }

        public static string Wrap(Graphics g, string text, Font f, float maxW)
        {
            if (string.IsNullOrEmpty(text)) return "";
            var sb = new StringBuilder();
            float lineW = 0f;
            foreach (char c in text)
            {
                if (c == '\n') { sb.Append('\n'); lineW = 0f; continue; }
                float cw = g.MeasureString(c.ToString(), f).Width;
                if (lineW + cw > maxW) { sb.Append('\n'); lineW = 0f; }
                sb.Append(c);
                lineW += cw;
            }
            return sb.ToString();
        }
    }

    // ---------------------------------------------------------- 主窗体
    class PetForm : Form
    {
        // 基准布局（scale=1）
        const float BASE_W = 480f;
        const float BASE_H = 442f;
        const float BODY_H = 362f;     // 人物显示高度
        const float BODY_CX = 136f;    // 人物水平中心
        const float BODY_BOTTOM = 424f;// 人物脚底基线

        readonly AppSettings _st;
        readonly string _dir;
        readonly Timer _tm;

        float _scale;
        int _W, _H;
        Bitmap _bmp;

        FrameSeq _seqIdle, _seqLaugh, _seqRest, _seqSad, _seqWalk, _seqDance;

        float _t;
        Mood _mood = Mood.Idle;
        float _moodEnd;
        float _shake;

        float _posX, _posY;
        float _vy;
        bool _dragging;
        int _dragOffX, _dragOffY;
        readonly List<float> _histT = new List<float>();
        readonly List<float> _histY = new List<float>();

        float _bubbleUntil;
        string _bubble;
        string _sign;
        string _countdown;
        string _lastMinute = "";
        bool _celebrated;
        float _lastRestAt;
        float _idleSince;
        bool _fsHidden;
        string _todayStr = "";

        float _lastClickAt = -99;
        int _lastClickX, _lastClickY;

        // 动画游标
        float _idleCursor;
        float _laughCursor;
        const int LaughStart = 79;
        int _restFrame = -1;
        float _walkCursor, _danceCursor;
        int _walkDir = 1;
        float _lastWalkAt;
        readonly Random _rnd = new Random();

        NotifyIcon _tray;
        ContextMenuStrip _menu;
        IntPtr _iconHandle = IntPtr.Zero;

        public PetForm(AppSettings st, string dir)
        {
            _st = st;
            _dir = dir;
            _scale = _st.Scale;
            RecalcSize();

            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            BackColor = Color.Magenta;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.Opaque, true);

            Lines.Init(_dir);
            Sound.Init(_dir, _st.SoundOn);
            LoadAssets();
            CheckToday();

            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            if (_st.X < -1000 || _st.Y < -1000 || _st.X > wa.Right - 60 || _st.Y > wa.Bottom - 60)
            {
                _posX = wa.Right - _W - 24;
                _posY = wa.Bottom - _H;
            }
            else
            {
                _posX = _st.X;
                _posY = _st.Y;
            }

            Location = new Point((int)_posX, (int)_posY);
            Size = new Size(_W, _H);

            BuildMenu();
            BuildTray();

            _lastRestAt = (float)(DateTime.Now - DateTime.Today).TotalSeconds;

            _tm = new Timer();
            _tm.Interval = 40;
            _tm.Tick += OnTick;
        }

        void LoadAssets()
        {
            int dh = (int)(BODY_H * _scale);
            _seqIdle = new FrameSeq(Path.Combine(_dir, "assets\\idle"), 358, 618, dh, 12.5f);
            _seqLaugh = new FrameSeq(Path.Combine(_dir, "assets\\laugh"), 426, 618, dh, 30f);
            _seqRest = new FrameSeq(Path.Combine(_dir, "assets\\rest"), 410, 618, dh, 20f);
            _seqSad = new FrameSeq(Path.Combine(_dir, "assets\\sad"), 454, 618, dh, 1f);
            _seqWalk = new FrameSeq(Path.Combine(_dir, "assets\\walk"), 426, 618, dh, 10f);
            // dance 素材原生只有 128x186，按 0.62 显示高度画，放大倍数小一点才不会糊
            _seqDance = new FrameSeq(Path.Combine(_dir, "assets\\dance"), 128, 186, (int)(dh * 0.62f), 15f);
            try { _seqIdle.Preload(20); } catch { }
        }

        void RecalcSize()
        {
            _W = (int)(BASE_W * _scale);
            _H = (int)(BASE_H * _scale);
            if (_bmp != null) { _bmp.Dispose(); _bmp = null; }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x00080000; // WS_EX_LAYERED
                cp.ExStyle |= 0x00000080; // WS_EX_TOOLWINDOW
                cp.ExStyle |= 0x08000000; // WS_EX_NOACTIVATE
                return cp;
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x0021) { m.Result = (IntPtr)3; return; }
            base.WndProc(ref m);
        }

        protected override void OnPaintBackground(PaintEventArgs e) { }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Say("我是奶娃，今天也一起上班吧", 4.5f);
            _tm.Start();
            string[] argv = Environment.GetCommandLineArgs();
            if (argv.Length > 1 && argv[1] == "--dance") SetMood(Mood.Dance, 9.0f);
            if (argv.Length > 1 && argv[1] == "--walk") SetMood(Mood.Walk, 9.0f);
            Render();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            _st.X = (int)_posX;
            _st.Y = (int)_posY;
            _st.Scale = _scale;
            _st.Save();
            _tm.Stop();
            Sound.StopAll();
            if (_tray != null) { _tray.Visible = false; _tray.Dispose(); }
            if (_iconHandle != IntPtr.Zero) Native.DestroyIcon(_iconHandle);
            base.OnFormClosing(e);
        }

        // ---------------- 主循环 ----------------
        void OnTick(object sender, EventArgs e)
        {
            float dt = 0.04f;
            _t += dt;

            StepAnim(dt);
            StepPhysics();
            StepMood();
            StepTime();
            StepFullscreen();

            if (_t - _idleSince > 420f && _mood == Mood.Idle) SetMood(Mood.Sleep, 0);

            Render();
        }

        void StepAnim(float dt)
        {
            _idleCursor += dt * 12.5f;
            if (_seqIdle != null && _seqIdle.Count > 0)
                _idleCursor %= _seqIdle.Count;

            if (_mood == Mood.Laugh && _seqLaugh != null && _seqLaugh.Count > 0)
            {
                // 从大笑开始的那一帧起播，30fps
                _laughCursor += dt * 30f;
                float endIdx = _seqLaugh.Count - 1;
                if (LaughStart + _laughCursor > endIdx) _laughCursor = endIdx - LaughStart;
            }
            else
            {
                _laughCursor = 0f;
            }

            if (_mood == Mood.Walk && _seqWalk != null && _seqWalk.Count > 0)
            {
                _walkCursor += dt * 10f;
                _walkCursor %= _seqWalk.Count;
            }
            else _walkCursor = 0f;

            if (_mood == Mood.Dance && _seqDance != null && _seqDance.Count > 0)
            {
                _danceCursor += dt * 15f;
                _danceCursor %= _seqDance.Count;
            }
            else _danceCursor = 0f;
        }

        void StepPhysics()
        {
            if (_dragging) return;
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            float floor = wa.Bottom - _H;

            if (_vy != 0f || _posY < floor - 0.5f)
            {
                _vy += 0.9f;
                _posY += _vy;
                if (_posY >= floor)
                {
                    _posY = floor;
                    if (Math.Abs(_vy) > 5f)
                    {
                        _vy = -_vy * 0.30f;
                        SetMood(Mood.Surprised, 0.5f);
                    }
                    else
                    {
                        _vy = 0f;
                        if (_mood == Mood.Surprised) SetMood(Mood.Happy, 0.9f);
                    }
                }
            }

            if (_posX < wa.Left - _W + 90) _posX = wa.Left - _W + 90;
            if (_posX > wa.Right - 90) _posX = wa.Right - 90;
        }

        void StepMood()
        {
            if (_moodEnd > 0f && _t > _moodEnd)
            {
                _moodEnd = 0f;
                SetMood(Mood.Idle, 0);
                _idleSince = _t;
            }

            // 散步时横向挪动，碰到屏幕边缘掉头
            if (_mood == Mood.Walk && !_dragging)
            {
                Rectangle wa = Screen.PrimaryScreen.WorkingArea;
                _posX += _walkDir * 55f * 0.04f;
                float leftLim = wa.Left - _W + 90;
                float rightLim = wa.Right - 90;
                if (_posX <= leftLim) { _posX = leftLim; _walkDir = 1; }
                if (_posX >= rightLim) { _posX = rightLim; _walkDir = -1; }
                Location = new Point((int)_posX, (int)_posY);
            }
        }

        void StepFullscreen()
        {
            if (!_st.HideOnFullscreen) { _fsHidden = false; return; }
            bool full = false;
            IntPtr fg = Native.GetForegroundWindow();
            if (fg != IntPtr.Zero && fg != Handle)
            {
                Native.RECT r;
                if (Native.GetWindowRect(fg, out r))
                {
                    Rectangle scr = Screen.PrimaryScreen.Bounds;
                    int w = r.Right - r.Left, h = r.Bottom - r.Top;
                    if (w >= scr.Width - 4 && h >= scr.Height - 4) full = true;
                }
            }
            if (full != _fsHidden) _fsHidden = full;
        }

        void StepTime()
        {
            DateTime now = DateTime.Now;
            string key = now.ToString("yyyyMMddHHmm");
            if (key == _lastMinute) return;
            _lastMinute = key;

            CheckToday();
            UpdateCountdown(now);

            // 整点：冒一句鼓励 + 跳一段（dance.mp3 由 SetMood 负责播放）
            if (now.Minute == 0)
            {
                Say(Lines.Pick(), 7.0f);
                if (_mood == Mood.Idle || _mood == Mood.Happy)
                    SetMood(Mood.Dance, 7.0f);
            }

            // 闲时溜达：每 7 分钟有一次机会，40% 概率走 4 秒半
            if (_mood == Mood.Idle && _t - _lastWalkAt > 420f && _rnd.Next(100) < 40)
            {
                _lastWalkAt = _t;
                _walkDir = _rnd.Next(2) == 0 ? -1 : 1;
                SetMood(Mood.Walk, 4.5f);
            }

            // 久坐提醒
            if (_st.RestMinutes > 0 && _mood != Mood.Rest)
            {
                float passed = (float)(now - DateTime.Today).TotalSeconds - _lastRestAt;
                if (_lastRestAt > 0 && passed > _st.RestMinutes * 60)
                {
                    SetMood(Mood.Rest, 0);
                    _sign = "起来动动";
                    TrayTip("该起来动动了", "坐太久啦，站起来走两步，喝口水，肩膀放松一下。");
                }
            }

            // 下班庆祝
            DateTime end = DayTime(_st.WorkEnd);
            if (!_celebrated && now >= end && now < end.AddMinutes(20))
            {
                _celebrated = true;
                SetMood(Mood.Cheer, 9.0f);
                Say("到点啦，今天也辛苦你了！", 9.0f);
                TrayTip("下班啦", "今天的班已经上完了，收拾一下，早点回去。");
            }
        }

        DateTime DayTime(string hm)
        {
            DateTime d = DateTime.Today;
            string[] p = hm.Split(':');
            int h = 0, m = 0;
            if (p.Length >= 1) int.TryParse(p[0], out h);
            if (p.Length >= 2) int.TryParse(p[1], out m);
            if (h < 0 || h > 23) h = 0;
            if (m < 0 || m > 59) m = 0;
            return d.AddHours(h).AddMinutes(m);
        }

        void UpdateCountdown(DateTime now)
        {
            if (!_st.ShowCountdown) { _countdown = null; return; }
            DateTime start = DayTime(_st.WorkStart);
            DateTime end = DayTime(_st.WorkEnd);
            if (end <= start) end = end.AddDays(1);

            if (now < start) _countdown = "距开工 " + Fmt(start - now);
            else if (now >= end) _countdown = "已下班 · 辛苦了";
            else _countdown = "距下班 " + Fmt(end - now);
        }

        string Fmt(TimeSpan t)
        {
            if (t.TotalDays >= 1) return string.Format("{0}天{1}小时", (int)t.TotalDays, t.Hours);
            return string.Format("{0}:{1:00}", (int)t.TotalHours, t.Minutes);
        }

        void CheckToday()
        {
            string d = DateTime.Now.ToString("yyyy-MM-dd");
            if (_st.FirstDate == "") _st.FirstDate = d;
            if (_st.TodayDate != d)
            {
                _st.TodayDate = d;
                _st.TodayStart = DateTime.Now.ToString("HH:mm");
                _celebrated = false;
                _lastRestAt = (float)(DateTime.Now - DateTime.Today).TotalSeconds;
            }
            if (_todayStr != d) { _todayStr = d; _celebrated = false; }
        }

        int DayCount()
        {
            try
            {
                DateTime f = DateTime.Parse(_st.FirstDate);
                return (int)(DateTime.Today - f.Date).TotalDays + 1;
            }
            catch { return 1; }
        }

        // ---------------- 状态 ----------------
        void SetMood(Mood m, float dur)
        {
            _mood = m;
            _moodEnd = dur > 0f ? _t + dur : 0f;
            if (m != Mood.Rest) _sign = null;
            if (m == Mood.Laugh) _laughCursor = 0f;
            if (m == Mood.Sleep) _restFrame = 0;
            if (m == Mood.Walk) { _walkCursor = 0f; _lastWalkAt = _t; }
            if (m == Mood.Dance) Sound.PlayDance();
            if (m != Mood.Dance) Sound.CloseDance();
        }

        void Say(string text, float sec)
        {
            _bubble = text;
            _bubbleUntil = _t + sec;
            if (_mood == Mood.Sleep) SetMood(Mood.Idle, 0);
        }

        void TrayTip(string title, string text)
        {
            if (_tray == null || !_tray.Visible) return;
            try { _tray.ShowBalloonTip(4000, title, text, ToolTipIcon.None); }
            catch { }
        }

        void DoLaugh()
        {
            SetMood(Mood.Laugh, 11.5f);
            Sound.PlayLaugh();
            Say(Lines.Pick(), 4.0f);
        }

        // ---------------- 绘制 ----------------
        void Render()
        {
            if (_bmp == null) _bmp = new Bitmap(_W, _H, PixelFormat.Format32bppArgb);

            float s = _scale;
            using (Graphics g = Graphics.FromImage(_bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
                g.Clear(Color.Transparent);

                float cx = BODY_CX * s;
                float bottom = BODY_BOTTOM * s;

                // 地面阴影
                using (var b = new SolidBrush(Color.FromArgb(26, 70, 60, 45)))
                    g.FillEllipse(b, cx - 82 * s, bottom - 10 * s, 164 * s, 18 * s);

                // 帧
                Bitmap frame = PickFrame();
                if (frame != null)
                {
                    Rectangle dst = new Rectangle(
                        (int)(cx - frame.Width / 2f),
                        (int)(bottom - frame.Height),
                        frame.Width, frame.Height);
                    // 帧已是最终显示尺寸，1:1 直贴。若仍走 HighQualityBicubic，
                    // GDI+ 会对齐到亚像素重采样，产生规律细纹；这里临时切成最近邻。
                    InterpolationMode oldIm = g.InterpolationMode;
                    PixelOffsetMode oldPo = g.PixelOffsetMode;
                    g.InterpolationMode = InterpolationMode.NearestNeighbor;
                    g.PixelOffsetMode = PixelOffsetMode.None;
                    g.DrawImage(frame, dst);
                    g.InterpolationMode = oldIm;
                    g.PixelOffsetMode = oldPo;
                }

                // 举牌
                if (_mood == Mood.Rest && !string.IsNullOrEmpty(_sign))
                    Ui.Sign(g, cx + 118 * s, bottom - 268 * s, s, _sign);

                // 倒计时
                if (!string.IsNullOrEmpty(_countdown) && _mood != Mood.Rest)
                    Ui.Pill(g, cx, 14 * s, s, _countdown);

                // 气泡
                if (_t < _bubbleUntil && !string.IsNullOrEmpty(_bubble))
                {
                    using (var f = new Font("Microsoft YaHei UI", 13 * s, FontStyle.Regular, GraphicsUnit.Pixel))
                    {
                        string wrapped = Ui.Wrap(g, _bubble, f, 170 * s);
                        SizeF sz = g.MeasureString(wrapped, f);
                        float w = 198 * s;
                        float h = Math.Max(52 * s, sz.Height + 24 * s);
                        Ui.Bubble(g, new RectangleF(268 * s, 86 * s, w, h), s,
                            wrapped, cx + 84 * s, bottom - 246 * s);
                    }
                }

                // 撒花
                if (_mood == Mood.Cheer) Ui.Confetti(g, cx, bottom - 200 * s, s, _t);
            }

            byte alpha = _fsHidden ? (byte)0 : (byte)(_st.Opacity * 255);
            PushLayered(_bmp, (int)_posX, (int)_posY, alpha);
        }

        Bitmap PickFrame()
        {
            switch (_mood)
            {
                case Mood.Laugh:
                    if (_seqLaugh != null && _seqLaugh.Count > 0)
                        return _seqLaugh.Get(LaughStart + (int)_laughCursor);
                    break;
                case Mood.Sleep:
                    if (_seqRest != null && _seqRest.Count > 0)
                        return _seqRest.Get(_restFrame < 0 ? 0 : _restFrame);
                    break;
                case Mood.Surprised:
                    if (_seqSad != null && _seqSad.Count > 0)
                        return _seqSad.Get(0);
                    break;
                case Mood.Walk:
                    if (_seqWalk != null && _seqWalk.Count > 0)
                        return _seqWalk.Get((int)_walkCursor);
                    break;
                case Mood.Dance:
                    if (_seqDance != null && _seqDance.Count > 0)
                        return _seqDance.Get((int)_danceCursor);
                    break;
            }
            if (_seqIdle != null && _seqIdle.Count > 0)
                return _seqIdle.Get((int)_idleCursor);
            return null;
        }

        void PushLayered(Bitmap bmp, int x, int y, byte alpha)
        {
            if (bmp == null || !IsHandleCreated) return;
            IntPtr screenDc = Native.GetDC(IntPtr.Zero);
            IntPtr memDc = Native.CreateCompatibleDC(screenDc);
            IntPtr dib = IntPtr.Zero;
            IntPtr oldBmp = IntPtr.Zero;
            try
            {
                int w = bmp.Width, h = bmp.Height;

                Native.BITMAPINFOHEADER bi = new Native.BITMAPINFOHEADER();
                bi.biSize = 40;
                bi.biWidth = w;
                bi.biHeight = -h;          // 负高度 = 自上而下的行序
                bi.biPlanes = 1;
                bi.biBitCount = 32;
                bi.biCompression = 0;      // BI_RGB
                bi.biSizeImage = (uint)(w * h * 4);

                IntPtr bits;
                dib = Native.CreateDIBSection(IntPtr.Zero, ref bi, 0, out bits, IntPtr.Zero, 0);
                if (dib == IntPtr.Zero) return;

                // 逐行预乘 alpha 后写入 DIB：UpdateLayeredWindow 要求 premultiplied alpha
                BitmapData bd = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                try
                {
                    int rowBytes = w * 4;
                    byte[] row = new byte[rowBytes];
                    long srcBase = bd.Scan0.ToInt64();
                    long dstBase = bits.ToInt64();
                    for (int yy = 0; yy < h; yy++)
                    {
                        Marshal.Copy(new IntPtr(srcBase + (long)yy * bd.Stride), row, 0, rowBytes);
                        for (int xx = 0, i = 0; xx < w; xx++, i += 4)
                        {
                            int a = row[i + 3];
                            if (a == 0) { row[i] = 0; row[i + 1] = 0; row[i + 2] = 0; }
                            else if (a != 255)
                            {
                                row[i] = (byte)((row[i] * a + 127) / 255);
                                row[i + 1] = (byte)((row[i + 1] * a + 127) / 255);
                                row[i + 2] = (byte)((row[i + 2] * a + 127) / 255);
                            }
                        }
                        Marshal.Copy(row, 0, new IntPtr(dstBase + (long)yy * rowBytes), rowBytes);
                    }
                }
                finally { bmp.UnlockBits(bd); }

                oldBmp = Native.SelectObject(memDc, dib);

                Native.SIZE size = new Native.SIZE(w, h);
                Native.POINT src = new Native.POINT(0, 0);
                Native.POINT dst = new Native.POINT(x, y);
                Native.BLENDFUNCTION bf = new Native.BLENDFUNCTION();
                bf.BlendOp = Native.AC_SRC_OVER;
                bf.BlendFlags = 0;
                bf.SourceConstantAlpha = alpha;
                bf.AlphaFormat = Native.AC_SRC_ALPHA;

                Native.UpdateLayeredWindow(Handle, screenDc, ref dst, ref size, memDc, ref src, 0, ref bf, Native.ULW_ALPHA);
            }
            finally
            {
                try
                {
                    if (dib != IntPtr.Zero)
                    {
                        Native.SelectObject(memDc, oldBmp);
                        Native.DeleteObject(dib);
                    }
                    Native.DeleteDC(memDc);
                    Native.ReleaseDC(IntPtr.Zero, screenDc);
                }
                catch { }
            }
        }

        // ---------------- 鼠标 ----------------
        bool InBody(int x, int y)
        {
            float cx = BODY_CX * _scale;
            float bottom = BODY_BOTTOM * _scale;
            float halfW = 96 * _scale;
            float top = bottom - 340 * _scale;
            return x > cx - halfW && x < cx + halfW && y > top && y < bottom;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;

            _dragging = true;
            _dragOffX = Cursor.Position.X - (int)_posX;
            _dragOffY = Cursor.Position.Y - (int)_posY;
            _histT.Clear(); _histY.Clear();
            _vy = 0f;
            Capture = true;

            if (_mood == Mood.Rest || _mood == Mood.Sleep) SetMood(Mood.Happy, 1.2f);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!_dragging) return;

            _posX = Cursor.Position.X - _dragOffX;
            _posY = Cursor.Position.Y - _dragOffY;

            _histT.Add(_t);
            _histY.Add(Cursor.Position.Y);
            while (_histT.Count > 0 && _t - _histT[0] > 0.18f)
            {
                _histT.RemoveAt(0); _histY.RemoveAt(0);
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left) return;

            bool wasDragging = _dragging;
            _dragging = false;
            Capture = false;

            if (_histT.Count >= 2)
            {
                float dt = _histT[_histT.Count - 1] - _histT[0];
                if (dt > 0.012f)
                {
                    float delt = (_histY[_histY.Count - 1] - _histY[0]) / (dt / 0.04f);
                    if (Math.Abs(delt) > 2f) _vy = Math.Max(-26f, Math.Min(26f, delt));
                }
            }

            if (wasDragging && Math.Abs(_vy) < 2f)
            {
                if (_t - _lastClickAt < 0.42f
                    && Math.Abs(e.X - _lastClickX) < 46 && Math.Abs(e.Y - _lastClickY) < 46)
                {
                    _lastClickAt = -99;
                    if (InBody(e.X, e.Y))
                    {
                        DoLaugh();
                    }
                    else
                    {
                        SetMood(Mood.Cheer, 4.0f);
                        Say("摸摸头也不涨工资，但还是谢谢你", 3.5f);
                    }
                    return;
                }
                _lastClickAt = _t;
                _lastClickX = e.X;
                _lastClickY = e.Y;
                SetMood(Mood.Happy, 1.0f);
            }
        }

        // ---------------- 托盘 & 菜单 ----------------
        void BuildTray()
        {
            using (Bitmap ib = new Bitmap(32, 32, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(ib))
                {
                    g.Clear(Color.Transparent);
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    if (_seqIdle != null && _seqIdle.Count > 0)
                    {
                        Bitmap fr = _seqIdle.Get(0);
                        if (fr != null) g.DrawImage(fr, new Rectangle(0, 0, 32, 32));
                    }
                }
                _iconHandle = ib.GetHicon();
                _tray = new NotifyIcon();
                _tray.Icon = Icon.FromHandle(_iconHandle);
                _tray.Text = "奶娃 · 上班鼓励器";
                _tray.Visible = true;
                _tray.ContextMenuStrip = _menu;
                _tray.DoubleClick += delegate
                {
                    Rectangle wa = Screen.PrimaryScreen.WorkingArea;
                    _posX = wa.Right - _W - 24;
                    _posY = wa.Bottom - _H;
                    _vy = 0;
                    SetMood(Mood.Happy, 1.2f);
                };
            }
        }

        void BuildMenu()
        {
            _menu = new ContextMenuStrip();
            _menu.Opening += delegate { RefreshMenu(); };
            ContextMenuStrip = _menu;
        }

        void RefreshMenu()
        {
            _menu.Items.Clear();

            string today = _st.TodayStart;
            string worked = "";
            try
            {
                DateTime s0 = DateTime.Parse(DateTime.Today.ToString("yyyy-MM-dd") + " " + today);
                TimeSpan ts = DateTime.Now - s0;
                if (ts.TotalMinutes > 0) worked = string.Format("{0}小时{1:00}分", (int)ts.TotalHours, ts.Minutes);
            }
            catch { }

            var head = new ToolStripMenuItem("今天上班 " + today + (worked == "" ? "" : " · 已上 " + worked));
            head.Enabled = false;
            _menu.Items.Add(head);

            var days = new ToolStripMenuItem("陪伴第 " + DayCount() + " 天");
            days.Enabled = false;
            _menu.Items.Add(days);
            _menu.Items.Add(new ToolStripSeparator());

            var sizeMenu = new ToolStripMenuItem("大小");
            AddSize(sizeMenu, "小", 0.8f);
            AddSize(sizeMenu, "中", 1.15f);
            AddSize(sizeMenu, "大", 1.45f);
            _menu.Items.Add(sizeMenu);

            var opMenu = new ToolStripMenuItem("透明度");
            AddOpacity(opMenu, "不透明", 1.0f);
            AddOpacity(opMenu, "85%", 0.85f);
            AddOpacity(opMenu, "70%", 0.70f);
            AddOpacity(opMenu, "55%", 0.55f);
            _menu.Items.Add(opMenu);

            var cd = new ToolStripMenuItem("显示下班倒计时");
            cd.Checked = _st.ShowCountdown;
            cd.Click += delegate { _st.ShowCountdown = !_st.ShowCountdown; _st.Save(); UpdateCountdown(DateTime.Now); };
            _menu.Items.Add(cd);

            var danceIt = new ToolStripMenuItem("跳一段");
            danceIt.Click += delegate { SetMood(Mood.Dance, 7.0f); Say("跳两下，活动活动", 5.0f); };
            _menu.Items.Add(danceIt);

            var snd = new ToolStripMenuItem("声音");
            snd.Checked = _st.SoundOn;
            snd.Click += delegate
            {
                _st.SoundOn = !_st.SoundOn;
                _st.Save();
                Sound.SetOn(_st.SoundOn);
            };
            _menu.Items.Add(snd);

            var restMenu = new ToolStripMenuItem("久坐提醒");
            AddRest(restMenu, "30 分钟", 30);
            AddRest(restMenu, "45 分钟", 45);
            AddRest(restMenu, "60 分钟", 60);
            AddRest(restMenu, "关闭", 0);
            _menu.Items.Add(restMenu);

            var workMenu = new ToolStripMenuItem("工作时间");
            var ws = new ToolStripMenuItem("上班时间：" + _st.WorkStart);
            ws.Click += delegate
            {
                string r = Ask("上班时间", "几点开始上班？（格式 09:00）", _st.WorkStart);
                if (r != null && ValidTime(r)) { _st.WorkStart = r; _st.Save(); UpdateCountdown(DateTime.Now); }
            };
            var we = new ToolStripMenuItem("下班时间：" + _st.WorkEnd);
            we.Click += delegate
            {
                string r = Ask("下班时间", "几点下班？（格式 18:00）", _st.WorkEnd);
                if (r != null && ValidTime(r)) { _st.WorkEnd = r; _st.Save(); _celebrated = false; UpdateCountdown(DateTime.Now); }
            };
            workMenu.DropDownItems.Add(ws);
            workMenu.DropDownItems.Add(we);
            _menu.Items.Add(workMenu);

            _menu.Items.Add(new ToolStripSeparator());

            var laugh = new ToolStripMenuItem("让它笑一个");
            laugh.Click += delegate { DoLaugh(); };
            _menu.Items.Add(laugh);

            var talk = new ToolStripMenuItem("跟我说句话");
            talk.Click += delegate { Say(Lines.Pick(), 5.0f); if (_mood == Mood.Idle) SetMood(Mood.Happy, 1.5f); };
            _menu.Items.Add(talk);

            var home = new ToolStripMenuItem("回到右下角");
            home.Click += delegate
            {
                Rectangle wa = Screen.PrimaryScreen.WorkingArea;
                _posX = wa.Right - _W - 24;
                _posY = wa.Bottom - _H;
                _vy = 0;
            };
            _menu.Items.Add(home);

            var fs = new ToolStripMenuItem("全屏时自动隐藏");
            fs.Checked = _st.HideOnFullscreen;
            fs.Click += delegate
            {
                _st.HideOnFullscreen = !_st.HideOnFullscreen;
                _st.Save();
                if (!_st.HideOnFullscreen) _fsHidden = false;
            };
            _menu.Items.Add(fs);

            var boot = new ToolStripMenuItem("开机自动启动");
            boot.Checked = _st.AutoStart;
            boot.Click += delegate { ToggleAutoStart(); };
            _menu.Items.Add(boot);

            _menu.Items.Add(new ToolStripSeparator());
            var exit = new ToolStripMenuItem("退出");
            exit.Click += delegate { Close(); };
            _menu.Items.Add(exit);
        }

        void AddSize(ToolStripMenuItem parent, string label, float v)
        {
            var it = new ToolStripMenuItem(label);
            it.Checked = Math.Abs(_scale - v) < 0.01f;
            it.Click += delegate
            {
                float oldH = _H;
                _scale = v;
                _st.Scale = v;
                RecalcSize();
                LoadAssets();
                Size = new Size(_W, _H);
                Rectangle wa = Screen.PrimaryScreen.WorkingArea;
                _posY += oldH - _H;
                if (_posY < wa.Top) _posY = wa.Top;
                _st.Save();
                Render();
            };
            parent.DropDownItems.Add(it);
        }

        void AddOpacity(ToolStripMenuItem parent, string label, float v)
        {
            var it = new ToolStripMenuItem(label);
            it.Checked = Math.Abs(_st.Opacity - v) < 0.01f;
            it.Click += delegate { _st.Opacity = v; _st.Save(); Render(); };
            parent.DropDownItems.Add(it);
        }

        void AddRest(ToolStripMenuItem parent, string label, int v)
        {
            var it = new ToolStripMenuItem(label);
            it.Checked = _st.RestMinutes == v;
            it.Click += delegate
            {
                _st.RestMinutes = v;
                _st.Save();
                _lastRestAt = (float)(DateTime.Now - DateTime.Today).TotalSeconds;
                if (_mood == Mood.Rest) SetMood(Mood.Idle, 0);
            };
            parent.DropDownItems.Add(it);
        }

        static bool ValidTime(string s)
        {
            string[] p = s.Split(':');
            int h, m;
            if (p.Length != 2) return false;
            if (!int.TryParse(p[0], out h) || !int.TryParse(p[1], out m)) return false;
            return h >= 0 && h <= 23 && m >= 0 && m <= 59;
        }

        void ToggleAutoStart()
        {
            _st.AutoStart = !_st.AutoStart;
            _st.Save();
            try
            {
                string key = "Software\\Microsoft\\Windows\\CurrentVersion\\Run";
                using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(key, true))
                {
                    if (_st.AutoStart) k.SetValue("NaiwaPet", "\"" + Application.ExecutablePath + "\"");
                    else k.DeleteValue("NaiwaPet", false);
                }
            }
            catch { }
        }

        string Ask(string title, string label, string def)
        {
            using (var f = new Form())
            {
                f.Text = title;
                f.FormBorderStyle = FormBorderStyle.FixedDialog;
                f.StartPosition = FormStartPosition.CenterScreen;
                f.MinimizeBox = false;
                f.MaximizeBox = false;
                f.ClientSize = new Size(310, 128);
                f.TopMost = true;
                f.Font = new Font("Microsoft YaHei UI", 9f);

                var lb = new Label();
                lb.Text = label;
                lb.SetBounds(16, 16, 280, 20);
                f.Controls.Add(lb);

                var tb = new TextBox();
                tb.Text = def;
                tb.SetBounds(16, 42, 278, 26);
                f.Controls.Add(tb);

                var ok = new Button();
                ok.Text = "确定";
                ok.DialogResult = DialogResult.OK;
                ok.SetBounds(148, 82, 72, 28);
                f.Controls.Add(ok);

                var cc = new Button();
                cc.Text = "取消";
                cc.DialogResult = DialogResult.Cancel;
                cc.SetBounds(226, 82, 72, 28);
                f.Controls.Add(cc);

                f.AcceptButton = ok;
                f.CancelButton = cc;

                if (f.ShowDialog() == DialogResult.OK) return tb.Text.Trim();
                return null;
            }
        }
    }

    // ---------------------------------------------------------- 入口
    static class Program
    {
        [STAThread]
        static void Main()
        {
            try { Native.SetProcessDPIAware(); }
            catch { }

            bool created;
            using (var mutex = new System.Threading.Mutex(true, "NaiwaPet_SingleInstance_v1", out created))
            {
                if (!created)
                {
                    MessageBox.Show("奶娃已经在桌面上了，找右下角的小图标。", "奶娃 · 上班鼓励器");
                    return;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);

                string dir = Path.GetDirectoryName(Application.ExecutablePath);
                AppSettings st = new AppSettings(Path.Combine(dir, "settings.ini"));
                Application.Run(new PetForm(st, dir));
            }
        }
    }
}
