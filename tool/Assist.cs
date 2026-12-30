// 初代こみっくパーティー(1999年・CD2枚組)のデータを取り出すツール
// Windows に入っている C# 5 のコンパイラで動くように書いてある
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace ComiPa
{
    public class AssistException : Exception { public AssistException(string m) : base(m) { } }

    // ---- ディスク(またはコピーしたフォルダー)を見分ける ----
    public static class Disc
    {
        public const long Cp1Size = 680931226;      // CP1 の _SETUP.1
        public const long Cp2Size = 13389333;       // CP2 の _SETUP.2
        public const long Cp2OtherSize = 108286449; // CP2 の _SETUP.1 (音声なし版。使わない)
        public static string FileName(int n) { return n == 1 ? "_SETUP.1" : "_SETUP.2"; }

        static long Size(string path)
        {
            try { var f = new FileInfo(path); return f.Exists ? f.Length : -1; }
            catch (Exception) { return -1; }
        }

        // フォルダーと、その1つ下のフォルダーから探す
        static IEnumerable<string> Folders(string root)
        {
            yield return root;
            string[] subs;
            try { subs = Directory.GetDirectories(root); } catch (Exception) { yield break; }
            foreach (var s in subs) yield return s;
        }

        public static string FindIn(string root, int n)
        {
            foreach (var d in Folders(root))
            {
                var p = Path.Combine(d, FileName(n));
                if (Size(p) == (n == 1 ? Cp1Size : Cp2Size)) return p;
            }
            return null;
        }

        // 見つからなかった理由
        public static string Why(string root, int n)
        {
            foreach (var d in Folders(root))
            {
                long s = Size(Path.Combine(d, FileName(n)));
                if (s < 0) continue;
                if (n == 1 && s == Cp2OtherSize) return "この _SETUP.1 は CP2 のものです。CP1 の _SETUP.1 が必要です。";
                long want = n == 1 ? Cp1Size : Cp2Size;
                if (s < want) return FileName(n) + " が途中までしかありません(コピーの途中で止まったようです)。";
                return FileName(n) + " の大きさが、確認した版と違います(" + s.ToString("N0") + " バイト)。";
            }
            return "この場所に CP" + n + " の " + FileName(n) + " がありません。";
        }

        public static List<string> CdDrives()
        {
            return DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.CDRom).Select(d => d.Name).OrderBy(x => x).ToList();
        }

        public static bool Ready(string drive) { try { return new DriveInfo(drive).IsReady; } catch (Exception) { return false; } }
    }

    public class Found { public string Path, Note; public bool Ok { get { return Path != null; } } }

    // ---- PKWARE DCL の展開 ----
    // Mark Adler 氏の blast を C# に書き直し、変更したもの (altered version, not the original software)
    /* blast.h -- interface for blast.c
  Copyright (C) 2003, 2012, 2013 Mark Adler
  version 1.3, 24 Aug 2013

  This software is provided 'as-is', without any express or implied
  warranty.  In no event will the author be held liable for any damages
  arising from the use of this software.

  Permission is granted to anyone to use this software for any purpose,
  including commercial applications, and to alter it and redistribute it
  freely, subject to the following restrictions:

  1. The origin of this software must not be misrepresented; you must not
     claim that you wrote the original software. If you use this software
     in a product, an acknowledgment in the product documentation would be
     appreciated but is not required.
  2. Altered source versions must be plainly marked as such, and must not be
     misrepresented as being the original software.
  3. This notice may not be removed or altered from any source distribution.

  Mark Adler    madler@alumni.caltech.edu
     */
    class Huffman
    {
        public readonly int[] Count = new int[14]; public readonly int[] Symbol;
        public Huffman(int[] rep)
        {
            var len = new List<int>();
            foreach (int r in rep) for (int i = 0; i <= r >> 4; i++) len.Add(r & 15);
            Symbol = new int[len.Count];
            foreach (int l in len) Count[l]++;
            var offs = new int[15];
            for (int i = 1; i < 14; i++) offs[i + 1] = offs[i] + Count[i];
            for (int s = 0; s < len.Count; s++) if (len[s] != 0) Symbol[offs[len[s]]++] = s;
        }
    }

    class Blast
    {
        static readonly Huffman Lit = new Huffman(new[] { 11,124,8,7,28,7,188,13,76,4,10,8,12,10,12,10,8,23,8,9,7,6,7,8,7,6,55,8,23,24,12,11,7,9,11,12,6,7,22,5,7,24,6,11,9,6,7,22,7,11,38,7,9,8,25,11,8,11,9,12,8,12,5,38,5,38,5,11,7,5,6,21,6,10,53,8,7,24,10,27,44,253,253,253,252,252,252,13,12,45,12,45,12,61,12,45,44,173 });
        static readonly Huffman Len = new Huffman(new[] { 2, 35, 36, 53, 38, 23 });
        static readonly Huffman Dist = new Huffman(new[] { 2, 20, 53, 230, 247, 151, 248 });
        static readonly int[] Base = { 3, 2, 4, 5, 6, 7, 8, 9, 10, 12, 16, 24, 40, 72, 136, 264 };
        static readonly int[] Extra = { 0, 0, 0, 0, 0, 0, 0, 0, 1, 2, 3, 4, 5, 6, 7, 8 };
        readonly Func<int> next; int bitBuf, bitCnt;
        Blast(Func<int> next) { this.next = next; }

        int Bits(int n)
        {
            while (bitCnt < n) { bitBuf |= next() << bitCnt; bitCnt += 8; }
            int v = bitBuf & ((1 << n) - 1); bitBuf >>= n; bitCnt -= n; return v;
        }
        int Decode(Huffman h)
        {
            int code = 0, first = 0, index = 0;
            for (int l = 1; l < 14; l++)
            {
                code |= Bits(1) ^ 1; int c = h.Count[l];
                if (code < first + c) return h.Symbol[index + code - first];
                index += c; first = (first + c) << 1; code <<= 1;
            }
            throw new InvalidDataException("展開できないデータです。");
        }
        public static void Run(Func<int> next, Action<byte[], int> write)
        {
            var b = new Blast(next);
            int lit = b.Bits(8), dict = b.Bits(8);
            if (lit > 1 || dict < 4 || dict > 6) throw new InvalidDataException("展開できないデータです。");
            const int W = 1 << 16; var win = new byte[W]; int pos = 0; long total = 0;
            while (true)
            {
                if (b.Bits(1) == 1)
                {
                    int s = b.Decode(Len), n = Base[s] + b.Bits(Extra[s]);
                    if (n == 519) break;
                    int k = n == 2 ? 2 : dict, d = (b.Decode(Dist) << k) + b.Bits(k) + 1;
                    if (d > total) throw new InvalidDataException("展開できないデータです。");
                    for (; n > 0; n--)
                    {
                        win[pos] = win[(pos - d) & (W - 1)]; pos++; total++;
                        if (pos == W) { write(win, W); pos = 0; }
                    }
                }
                else
                {
                    win[pos++] = (byte)(lit == 1 ? b.Decode(Lit) : b.Bits(8)); total++;
                    if (pos == W) { write(win, W); pos = 0; }
                }
            }
            if (pos > 0) write(win, pos);
        }
    }

    // ---- 取り出し ----
    public class Extractor
    {
        public Func<int, string> GetDisc;          // 必要なディスクのファイルの場所を返す(入れ替えを待つ)
        public Action<string> Say = delegate { };
        public Action<int> Progress = delegate { }; // 0-1000
        public volatile bool Cancel;
        const long AllBytes = Disc.Cp1Size + Disc.Cp2Size;

        class Entry { public string Name; public long Size, Packed, Offset; public int StartVol, EndVol; public DateTime Time; }

        FileStream cur; string curPath; int curVol; long curToc, curPos; byte[] buf = new byte[1 << 20]; int bufLen, bufPos; long done;

        void Check() { if (Cancel) throw new OperationCanceledException(); }

        void OpenVolume(int vol)
        {
            CloseVolume();
            curPath = GetDisc(vol); Check();
            Reopen();
            var h = ReadAt(0, 255);
            if (BitConverter.ToUInt32(h, 0) != 0x8C655D13) throw new AssistException("CP" + vol + " の " + Disc.FileName(vol) + " の中身が違います。コピーし直すか、CDから直接読んでください。");
            curToc = BitConverter.ToUInt32(h, 41); curVol = vol;
        }
        void Reopen() { if (cur != null) cur.Dispose(); cur = null; cur = new FileStream(curPath, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, FileOptions.SequentialScan); }
        void CloseVolume() { if (cur != null) cur.Dispose(); cur = null; bufLen = bufPos = 0; }

        // 読めないときは、間をおいて3回まで試す
        int ReadRetry(long pos, byte[] b, int count)
        {
            for (int t = 1; ; t++)
            {
                Check();
                try { if (cur == null) Reopen(); cur.Position = pos; return cur.Read(b, 0, count); }
                catch (Exception e)
                {
                    if (!(e is IOException || e is UnauthorizedAccessException)) throw;
                    if (t == 3) throw new AssistException("ディスクを読み取れませんでした(" + curPath + " の " + (pos / 1048576) + "MB付近)。\n\n盤面の汚れをふき取って入れ直し、もう一度試してください。読み取り中はディスクを取り出さないでください。\n\n" + e.Message);
                    Say("読み取りをやり直しています..."); Thread.Sleep(1500);
                }
            }
        }
        byte[] ReadAt(long pos, int count)
        {
            var b = new byte[count]; int got = 0;
            while (got < count)
            {
                var part = new byte[count - got]; int n = ReadRetry(pos + got, part, part.Length);
                if (n <= 0) throw new AssistException("データが途中で終わっています: " + curPath);
                Buffer.BlockCopy(part, 0, b, got, n); got += n;
            }
            return b;
        }
        void Seek(long pos) { curPos = pos; bufLen = bufPos = 0; }

        int NextByte()
        {
            if (bufPos == bufLen)
            {
                if (curPos >= curToc)
                {
                    if (curVol != 1) throw new AssistException("データが途中で終わっています。");
                    OpenVolume(2); Seek(255);       // voice.pak は2枚目へ続く
                    Say("CP2 を読んでいます...");
                }
                bufLen = ReadRetry(curPos, buf, (int)Math.Min(buf.Length, curToc - curPos)); bufPos = 0;
                if (bufLen <= 0) throw new AssistException("データが途中で終わっています: " + curPath);
                curPos += bufLen; done += bufLen;
                Progress((int)Math.Min(1000, done * 1000 / AllBytes));
            }
            return buf[bufPos++];
        }

        List<Entry> ReadToc()
        {
            var b = ReadAt(curToc, (int)(cur.Length - curToc));
            int n = BitConverter.ToUInt16(b, 0), e = BitConverter.ToUInt16(b, 2);
            var list = new List<Entry>();
            for (int i = 0; i < n; i++)
            {
                int d = BitConverter.ToUInt16(b, e + 15), t = BitConverter.ToUInt16(b, e + 17);
                list.Add(new Entry
                {
                    EndVol = b[e], Size = BitConverter.ToUInt32(b, e + 3), Packed = BitConverter.ToUInt32(b, e + 7), Offset = BitConverter.ToUInt32(b, e + 11),
                    StartVol = b[e + 28], Name = Encoding.ASCII.GetString(b, e + 30, b[e + 29]),
                    Time = new DateTime(1980 + (d >> 9), (d >> 5) & 15, d & 31, t >> 11, (t >> 5) & 63, Math.Min(59, (t & 31) * 2))
                });
                e += BitConverter.ToUInt16(b, e + 23);
            }
            return list;
        }

        // manifest: 名前(小文字) → SHA-256。空なら照合せず、結果を返すだけ
        public Dictionary<string, string> Run(string outDir, Dictionary<string, string> manifest)
        {
            if (Directory.Exists(outDir) || File.Exists(outDir)) throw new AssistException("同じ名前のフォルダーがもうあります: " + outDir);
            string work = outDir + ".作成中";
            for (int i = 2; Directory.Exists(work); i++) work = outDir + ".作成中" + i;
            var hashes = new Dictionary<string, string>();
            Directory.CreateDirectory(work);
            bool ok = false; var made = new List<string>();
            try
            {
                done = 0; OpenVolume(1);
                Say("CP1 を読んでいます...(数分かかります)");
                var toc = ReadToc();
                if (manifest.Count > 0)
                {
                    var names = toc.Select(x => x.Name.ToLowerInvariant()).ToList();
                    if (names.Count != manifest.Count || names.Any(x => !manifest.ContainsKey(x))) throw new AssistException("中に入っているファイルの一覧が、確認した版と違います。この版には対応していません。");
                }
                foreach (var en in toc)
                {
                    if (en.Name != Path.GetFileName(en.Name) || en.Name.Length == 0) throw new AssistException("ファイル名が正しくありません。");
                    if (en.StartVol != curVol) OpenVolume(en.StartVol);
                    Seek(en.Offset);
                    string path = Path.Combine(work, en.Name); long written = 0; made.Add(path);
                    using (var sha = SHA256.Create())
                    {
                        using (var f = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1 << 20))
                        {
                            Blast.Run(NextByte, delegate(byte[] w, int n) { f.Write(w, 0, n); sha.TransformBlock(w, 0, n, null, 0); written += n; });
                        }
                        sha.TransformFinalBlock(new byte[0], 0, 0);
                        string hash = BitConverter.ToString(sha.Hash).Replace("-", ""), want;
                        hashes[en.Name.ToLowerInvariant()] = hash;
                        if (written != en.Size || (manifest.TryGetValue(en.Name.ToLowerInvariant(), out want) && want != hash))
                            throw new AssistException(en.Name + " の中身が、確認した版と一致しませんでした。\n\nディスクの読み取りに失敗しているか、コピーが壊れている可能性があります。盤面をふいて、もう一度試してください。");
                    }
                    File.SetLastWriteTime(path, en.Time);
                }
                CloseVolume(); Check();
                Directory.Move(work, outDir); ok = true; Progress(1000);
                return hashes;
            }
            finally
            {
                CloseVolume();
                if (!ok) // 自分で作ったファイルだけを片付ける
                {
                    foreach (var p in made) try { File.Delete(p); } catch (Exception) { }
                    try { Directory.Delete(work, false); } catch (Exception) { }
                }
            }
        }
    }

    // ---- 仕上げ(起動用ファイルとショートカット) ----
    public static class Finish
    {
        public static void Launcher(string toolDir, string gameDir)
        {
            File.Copy(Path.Combine(toolDir, "launch.ps1"), Path.Combine(gameDir, "起動.ps1"), true);
        }
        public static string Shortcut(string gameDir, string folder)
        {
            string lnk = Path.Combine(folder, "こみっくパーティー(1999年版).lnk");
            for (int i = 2; File.Exists(lnk); i++) lnk = Path.Combine(folder, "こみっくパーティー(1999年版) " + i + ".lnk");
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            dynamic s = shell.CreateShortcut(lnk);
            s.TargetPath = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe");
            s.Arguments = "-NoProfile -WindowStyle Hidden -ExecutionPolicy Bypass -File \"" + Path.Combine(gameDir, "起動.ps1") + "\"";
            s.WorkingDirectory = gameDir; s.WindowStyle = 7; s.IconLocation = Path.Combine(gameDir, "Comic.exe") + ",0";
            s.Save();
            return lnk;
        }
    }

    // ---- 画面 ----
    public class MainForm : Form
    {
        [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
        const string AppTitle = "初代こみっくパーティー かんたん準備";
        static readonly Color Good = Color.FromArgb(0, 112, 0), Bad = Color.FromArgb(176, 0, 0), Plain = Color.FromArgb(70, 70, 70);

        readonly string toolDir; readonly Dictionary<string, string> manifest;
        readonly string[] manual = new string[3]; readonly Label[] status = new Label[3]; readonly Button[] pick = new Button[3];
        Label outLabel, outNote, message; Button outButton, start, play; CheckBox shortcut; ProgressBar bar;
        volatile Found[] found = { null, new Found(), new Found() };
        volatile bool closing, running, waiting2; string outDir, finishedDir; Extractor job; bool outOk;
        readonly AutoResetEvent rescan = new AutoResetEvent(false);

        public static void Open(string toolDir, Dictionary<string, string> manifest)
        {
            SetProcessDPIAware(); Application.EnableVisualStyles();
            Application.Run(new MainForm(toolDir, manifest));
        }

        public MainForm(string toolDir, Dictionary<string, string> manifest)
        {
            this.toolDir = toolDir; this.manifest = manifest;
            Text = AppTitle; Font = new Font("Yu Gothic UI", 10f); AutoScaleMode = AutoScaleMode.Dpi;
            FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = false; AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink;
            StartPosition = FormStartPosition.CenterScreen;
            var t = new TableLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 1, Padding = new Padding(16) };
            Controls.Add(t);
            t.Controls.Add(Text1("CD2枚からゲームのデータを取り出して、遊べる状態にします。\nCDの中身は変更しません。CDドライブは1台で大丈夫です。"));
            for (int i = 1; i <= 2; i++)
            {
                int n = i;
                status[n] = Note(); pick[n] = Btn("フォルダーを選ぶ"); pick[n].Click += delegate { Pick(n); };
                t.Controls.Add(Box(n + ". " + (n == 1 ? "1枚目のCD(CP1)" : "2枚目のCD(CP2)"), status[n], pick[n]));
            }
            outLabel = Note(); outNote = Note(); outButton = Btn("変える"); outButton.Click += delegate { PickOut(); };
            var two = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, Margin = Padding.Empty };
            two.Controls.Add(outLabel); two.Controls.Add(outNote);
            t.Controls.Add(Box("3. ゲームを入れる場所", two, outButton));
            shortcut = new CheckBox { Text = "デスクトップにショートカットを作る", Checked = true, AutoSize = true, Margin = new Padding(6, 8, 3, 8) };
            t.Controls.Add(shortcut);
            message = Text1(""); message.Font = new Font(Font.FontFamily, 11f, FontStyle.Bold); message.MinimumSize = new Size(S(640), S(48)); t.Controls.Add(message);
            bar = new ProgressBar { Maximum = 1000, Dock = DockStyle.Fill, Height = S(20) }; t.Controls.Add(bar);
            var row = new FlowLayoutPanel { AutoSize = true, Anchor = AnchorStyles.None, Margin = new Padding(0, 12, 0, 0) };
            start = Btn("はじめる"); start.Click += delegate { if (finishedDir != null) System.Diagnostics.Process.Start("explorer.exe", "\"" + finishedDir + "\""); else Start(); };
            play = Btn("ゲームを起動"); play.Visible = false; play.Click += delegate { Play(); };
            row.Controls.Add(play); row.Controls.Add(start); t.Controls.Add(row);
            outDir = FreeName(@"C:\Games\ComicParty1999");
            FormClosing += OnClose;
            Shown += delegate { new Thread(ScanLoop) { IsBackground = true }.Start(); };
            RefreshView();
        }

        float scale = 0; int S(int v) { if (scale == 0) using (var g = Graphics.FromHwnd(IntPtr.Zero)) scale = g.DpiX / 96f; return (int)(v * scale); }
        Label Text1(string s) { return new Label { Text = s, AutoSize = true, MaximumSize = new Size(S(660), 0), Margin = new Padding(3, 3, 3, 8) }; }
        Label Note() { return new Label { AutoSize = true, MaximumSize = new Size(S(490), 0), MinimumSize = new Size(S(490), S(22)), Margin = new Padding(3) }; }
        Button Btn(string s) { return new Button { Text = s, AutoSize = true, MinimumSize = new Size(S(130), S(32)) }; }
        Control Box(string title, Control left, Control right)
        {
            var g = new GroupBox { Text = title, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Fill, Padding = new Padding(8) };
            var p = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Fill };
            right.Anchor = AnchorStyles.Right; p.Controls.Add(left, 0, 0); p.Controls.Add(right, 1, 0); g.Controls.Add(p); return g;
        }

        // CDドライブを定期的に見る。取り出し中は、読み取りの邪魔をしないよう、入れ替え待ちのときだけ見る
        void ScanLoop()
        {
            while (!closing)
            {
                if (finishedDir == null && (!running || waiting2))
                {
                    var f = new[] { null, Look(1), Look(2) };
                    if (!running || waiting2) { found = f; try { BeginInvoke((Action)RefreshView); } catch (InvalidOperationException) { } }
                }
                rescan.WaitOne(1500);
            }
        }

        Found Look(int n)
        {
            if (manual[n] != null)
            {
                var p = Disc.FindIn(manual[n], n);
                return new Found { Path = p, Note = p != null ? "✓ 見つかりました: " + p : "→ " + Disc.Why(manual[n], n) };
            }
            var drives = Disc.CdDrives(); var ready = drives.Where(Disc.Ready).ToList();
            foreach (var d in ready) { var p = Disc.FindIn(d, n); if (p != null) return new Found { Path = p, Note = "✓ " + d + " に入っています。" }; }
            // 手順書どおりに手作業でコピーした人のため
            foreach (var d in new[] { @"C:\comipa\disc1" }) { var p = Directory.Exists(d) ? Disc.FindIn(d, n) : null; if (p != null) return new Found { Path = p, Note = "✓ コピー済みのファイルを使います: " + p }; }
            string note;
            if (drives.Count == 0) note = "→ CDドライブが見つかりません。USBのドライブをつなぐか、「フォルダーを選ぶ」でCDの中身をコピーしたフォルダーを選んでください。";
            else if (ready.Count == 0) note = n == 1 ? "→ CP1 をCDドライブ(" + string.Join(" ", drives) + ")に入れてください。" : "CP1 のあとで使います。今は用意するだけで大丈夫です。";
            else if (ready.Any(d => Disc.FindIn(d, 3 - n) != null)) note = n == 1 ? "→ いま入っているのは2枚目(CP2)です。1枚目(CP1)に入れ替えてください。" : "CP1 のあとで使います。入れ替えるときに案内します。";
            else note = n == 1 ? "→ いま入っているディスク(" + string.Join(" ", ready) + ")は、初代こみっくパーティーの CP1 ではないようです。" : "CP1 のあとで使います。";
            return new Found { Note = note };
        }

        void RefreshView()
        {
            if (finishedDir != null) return;
            for (int n = 1; n <= 2; n++)
            {
                var f = found[n]; if (running && n == 1) continue;
                status[n].Text = f.Note ?? "調べています..."; status[n].ForeColor = f.Ok ? Good : f.Note != null && f.Note.StartsWith("→") ? Bad : Plain;
            }
            if (running) return;
            string note; outOk = CheckOut(outDir, out note);
            outLabel.Text = outDir; outNote.Text = (outOk ? "✓ " : "→ ") + note; outNote.ForeColor = outOk ? Good : Bad;
            start.Enabled = found[1].Ok && outOk;
            Tell(start.Enabled ? "準備ができました。「はじめる」を押してください。" : !found[1].Ok ? "1枚目のCD(CP1)を入れてください。入れると、自動で見つかります。" : "ゲームを入れる場所を変えてください。", Plain);
        }
        void Tell(string s, Color c) { message.Text = s; message.ForeColor = c; }

        static string FreeName(string p) { string r = p; for (int i = 2; Directory.Exists(r) || File.Exists(r); i++) r = p + "_" + i; return r; }

        public static bool CheckOut(string path, out string note)
        {
            if (Directory.Exists(path) || File.Exists(path)) { note = "同じ名前のフォルダーがもうあります。「変える」で別の場所を選んでください。"; return false; }
            foreach (var f in new[] { Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.Windows })
                if ((path + "\\").StartsWith(Environment.GetFolderPath(f) + "\\", StringComparison.OrdinalIgnoreCase)) { note = "この場所ではセーブできないことがあります。C:\\Games など別の場所にしてください。"; return false; }
            try
            {
                var d = new DriveInfo(Path.GetPathRoot(path));
                if (d.DriveType == DriveType.CDRom) { note = "CDには書き込めません。"; return false; }
                if (d.AvailableFreeSpace < 750L * 1024 * 1024) { note = "空き容量が足りません(約750MB必要です)。"; return false; }
            }
            catch (Exception) { note = "この場所は使えません。"; return false; }
            note = "ここに新しく作ります(約670MB)。"; return true;
        }

        void Pick(int n)
        {
            using (var d = new FolderBrowserDialog { Description = "CP" + n + " のCDドライブか、CP" + n + " の中身(" + Disc.FileName(n) + ")をコピーしたフォルダーを選んでください。", ShowNewFolderButton = false })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                // CDドライブそのものを選んだときは、自動で探す動きに戻す(入れ替えに対応するため)
                string root = d.SelectedPath; bool cd = false;
                try { cd = new DriveInfo(root).DriveType == DriveType.CDRom && Path.GetPathRoot(root) == root; } catch (Exception) { }
                manual[n] = cd ? null : root; rescan.Set();
            }
        }
        void PickOut()
        {
            using (var d = new FolderBrowserDialog { Description = "どこに作りますか? 選んだ場所の中に、新しいフォルダーを作ります。" })
                if (d.ShowDialog(this) == DialogResult.OK) { outDir = FreeName(Path.Combine(d.SelectedPath, "ComicParty1999")); RefreshView(); }
        }

        void Start()
        {
            RefreshView(); if (running || !start.Enabled) return;
            running = true; start.Enabled = outButton.Enabled = pick[1].Enabled = shortcut.Enabled = false; bar.Value = 0;
            job = new Extractor { Say = s => Ui(delegate { Tell(s, Plain); }), Progress = v => Ui(delegate { bar.Value = v; }) };
            job.GetDisc = GetDisc; string first = found[1].Path, dir = outDir; bool link = shortcut.Checked;
            firstPath = first;
            new Thread(delegate()
            {
                string error = null, extra = "";
                try
                {
                    job.Run(dir, manifest);
                    try { Finish.Launcher(toolDir, dir); if (link) Finish.Shortcut(dir, Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)); }
                    catch (Exception e) { extra = "\n\n(起動用のファイルかショートカットは作れませんでした: " + e.Message + ")"; }
                }
                catch (OperationCanceledException) { error = ""; }
                catch (UnauthorizedAccessException e) { error = "書き込めませんでした。「ゲームを入れる場所」を変えてみてください。ウイルス対策ソフトが止めていることもあります。\n\n" + e.Message; }
                catch (Exception e) { error = e.Message; }
                Ui(delegate { Done(dir, error, extra); });
            }) { IsBackground = true }.Start();
        }
        string firstPath;
        string GetDisc(int n)
        {
            if (n == 1) return firstPath;
            var f = Look(2);
            if (!f.Ok)
            {
                waiting2 = true; found = new[] { null, found[1], new Found() };
                Ui(delegate { Tell("CP1 を取り出して、2枚目のCD(CP2)を入れてください。\n入れると、自動で続きを始めます。", Bad); System.Media.SystemSounds.Asterisk.Play(); Activate(); });
                rescan.Set();
                while (!found[2].Ok) { if (job.Cancel) throw new OperationCanceledException(); Thread.Sleep(300); }
                f = found[2]; waiting2 = false;
            }
            return f.Path;
        }

        void Done(string dir, string error, string extra)
        {
            running = false; waiting2 = false;
            if (closing) { Close(); return; }
            if (error != null)
            {
                bar.Value = 0; outButton.Enabled = pick[1].Enabled = shortcut.Enabled = true; found = new[] { null, new Found(), new Found() }; RefreshView(); rescan.Set();
                if (error != "") MessageBox.Show(this, error, AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            finishedDir = dir; pick[2].Enabled = false;
            Tell("できました! 49個のファイルがすべてそろい、中身も正しいことを確認しました。\nCP2 をドライブに入れたまま、「ゲームを起動」で遊べます。" + extra, Good);
            start.Text = "フォルダーを開く"; start.Enabled = true; play.Visible = true;
        }
        void Play()
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("powershell.exe", "-NoProfile -WindowStyle Hidden -ExecutionPolicy Bypass -File \"" + Path.Combine(finishedDir, "起動.ps1") + "\"") { UseShellExecute = false, CreateNoWindow = true });
        }
        void Ui(Action a) { try { BeginInvoke(a); } catch (InvalidOperationException) { } }
        void OnClose(object s, FormClosingEventArgs e)
        {
            if (running && !closing)
            {
                e.Cancel = true;
                if (MessageBox.Show(this, "取り出しの途中です。やめますか?\n途中まで作ったファイルは片付けます。", AppTitle, MessageBoxButtons.YesNo) != DialogResult.Yes) return;
                if (running) { closing = true; job.Cancel = true; } else Close();
                return;
            }
            closing = true; rescan.Set();
        }
    }
}
