using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using System.Web.Script.Serialization;

namespace MonitorPresetSwitcher
{
    internal static class Program
    {
        [STAThread] private static void Main() { Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false); Application.Run(new MainForm(AppConfig.LoadOrCreate())); }
    }

    public sealed class AppConfig
    {
        public List<SavedPreset> SavedPresets { get; set; }
        public AppConfig() { SavedPresets = new List<SavedPreset>(); }
        public static string ConfigPath { get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "monitor-presets.json"); } }
        public static AppConfig LoadOrCreate()
        {
            try { if (File.Exists(ConfigPath)) { AppConfig saved = new JavaScriptSerializer().Deserialize<AppConfig>(File.ReadAllText(ConfigPath)); if (saved != null) { if (saved.SavedPresets == null) saved.SavedPresets = new List<SavedPreset>(); return saved; } } }
            catch (Exception ex) { MessageBox.Show("The preset file could not be read. A fresh file will be created.\r\n\r\n" + ex.Message, "Monitor Preset Switcher", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
            AppConfig result = new AppConfig(); result.Save(); return result;
        }
        public void Save() { File.WriteAllText(ConfigPath, new JavaScriptSerializer().Serialize(this)); }
    }

    public sealed class SavedPreset
    {
        public string Name { get; set; }
        public DateTime CapturedAt { get; set; }
        public DisplayLayout Layout { get; set; }
        // Serialized active NVIDIA Mosaic/Panoramic display grids, captured by NvApiSurroundBridge.
        public string NvidiaGridData { get; set; }
        // Optional commands can launch a vendor/tool-specific surround or G-SYNC automation before layout is applied.
        public List<Command> NvidiaAutomation { get; set; }
        public SavedPreset() { NvidiaAutomation = new List<Command>(); }
        public override string ToString() { return Name; }
    }
    public sealed class Command { public string FileName { get; set; } public string Arguments { get; set; } public bool WaitForExit { get; set; } public int DelayAfterMs { get; set; } }

    public sealed class MainForm : Form
    {
        private readonly AppConfig config;
        private readonly PresetList cards = new PresetList { BackColor = Theme.Background };
        private readonly Label selectedName = Theme.Label(Theme.Text, 16, FontStyle.Bold);
        private readonly Label selectedBadge = Theme.Label(Theme.Green, 8, FontStyle.Bold);
        private readonly Label detail = Theme.Label(Theme.Muted, 9, FontStyle.Regular);
        private readonly Label status = Theme.Label(Theme.Text, 9, FontStyle.Regular);
        private readonly Panel statusDot = new Panel { BackColor = Theme.Green, Size = new Size(8, 8) };
        private readonly Button apply = Theme.Button("APPLY PRESET", Theme.Orange, Theme.Background);
        private readonly Button save = Theme.Button("+  CAPTURE CURRENT LAYOUT", Theme.DarkSurface, Theme.Text);
        private readonly Button remove = Theme.Button("Delete preset", Theme.DarkSurface, Theme.Muted);
        private readonly Button edit = Theme.Button("Advanced automation", Theme.DarkSurface, Theme.Muted);
        private SavedPreset selected;

        public MainForm(AppConfig appConfig)
        {
            config = appConfig; Text = "Monitor Preset Switcher"; ClientSize = new Size(760, 535); FormBorderStyle = FormBorderStyle.None; StartPosition = FormStartPosition.CenterScreen; BackColor = Theme.Background; DoubleBuffered = true;
            BuildChrome(); BuildContent(); RefreshCards(null); SetStatus("Ready to switch display setups.", Theme.Green);
        }
        private void BuildChrome()
        {
            Panel header = new Panel { BackColor = Theme.Surface, Dock = DockStyle.Top, Height = 76 }; Panel accent = new Panel { BackColor = Theme.Orange, Dock = DockStyle.Top, Height = 4 };
            Label title = Theme.Label(Theme.Text, 16, FontStyle.Bold); title.Text = "MONITOR PRESET SWITCHER"; title.SetBounds(24, 20, 420, 24);
            Label subtitle = Theme.Label(Theme.Muted, 8, FontStyle.Bold); subtitle.Text = "NVIDIA SURROUND  •  DISPLAY PROFILES"; subtitle.SetBounds(25, 45, 420, 16);
            Label version = Theme.Label(Theme.Muted, 8, FontStyle.Bold); version.Text = "v1.0  •  BY FALK LUDE"; version.TextAlign = ContentAlignment.MiddleRight; version.SetBounds(500, 29, 195, 18);
            Button close = Theme.Button("×", Theme.Surface, Theme.Muted); close.Font = new Font("Segoe UI", 18, FontStyle.Regular); close.SetBounds(711, 17, 34, 34); close.Click += delegate { Close(); };
            header.Controls.Add(accent); header.Controls.Add(title); header.Controls.Add(subtitle); header.Controls.Add(version); header.Controls.Add(close); header.MouseDown += DragWindow; title.MouseDown += DragWindow; subtitle.MouseDown += DragWindow; version.MouseDown += DragWindow; Controls.Add(header);
        }
        private void BuildContent()
        {
            Label heading = Theme.Label(Theme.Text, 10, FontStyle.Bold); heading.Text = "SAVED PRESETS"; heading.SetBounds(24, 98, 430, 20); Controls.Add(heading);
            Label hint = Theme.Label(Theme.Muted, 8, FontStyle.Regular); hint.Text = "Select a layout to review and apply it."; hint.SetBounds(24, 120, 430, 18); Controls.Add(hint);
            cards.SetBounds(20, 145, 466, 315); Controls.Add(cards);
            save.SetBounds(24, 468, 300, 39); save.Click += delegate { SaveCurrent(); }; Controls.Add(save);

            Panel summary = new Panel { BackColor = Theme.Surface, Location = new Point(510, 98), Size = new Size(226, 409) }; summary.Paint += Theme.DrawPanelBorder;
            Label eyebrow = Theme.Label(Theme.Orange, 8, FontStyle.Bold); eyebrow.Text = "SELECTED PROFILE"; eyebrow.SetBounds(18, 18, 180, 16);
            selectedName.SetBounds(18, 42, 190, 46); selectedName.MaximumSize = new Size(190, 46);
            selectedBadge.SetBounds(18, 90, 190, 18);
            detail.SetBounds(18, 120, 190, 82); detail.MaximumSize = new Size(190, 82);
            apply.SetBounds(18, 222, 190, 46); apply.Click += delegate { ApplySelected(); };
            edit.SetBounds(18, 282, 190, 33); edit.Click += delegate { EditAutomation(); };
            remove.SetBounds(18, 323, 190, 33); remove.Click += delegate { DeleteSelected(); };
            summary.Controls.Add(eyebrow); summary.Controls.Add(selectedName); summary.Controls.Add(selectedBadge); summary.Controls.Add(detail); summary.Controls.Add(apply); summary.Controls.Add(edit); summary.Controls.Add(remove); Controls.Add(summary);

            Panel footer = new Panel { BackColor = Theme.DarkSurface, Location = new Point(0, 519), Size = new Size(760, 16) }; statusDot.Location = new Point(24, 5); status.SetBounds(39, 0, 680, 16); footer.Controls.Add(statusDot); footer.Controls.Add(status); Controls.Add(footer);
        }
        private void RefreshCards(SavedPreset preferred)
        {
            SavedPreset previous = preferred ?? selected; cards.ClearCards();
            foreach (SavedPreset preset in config.SavedPresets) { PresetCard card = new PresetCard(preset); card.Click += delegate { SelectPreset(card.Preset); }; cards.AddCard(card); }
            SelectPreset(previous != null && config.SavedPresets.Contains(previous) ? previous : (config.SavedPresets.Count > 0 ? config.SavedPresets[0] : null));
        }
        private SavedPreset Selected { get { return selected; } }
        private void SelectPreset(SavedPreset preset)
        {
            selected = preset; foreach (PresetCard card in cards.Cards) card.Selected = card.Preset == selected; ShowDetail();
        }
        private void ShowDetail()
        {
            SavedPreset preset = Selected;
            if (preset == null) { selectedName.Text = "No profile selected"; selectedBadge.Text = ""; detail.Text = "Capture your current monitor layout to create the first profile."; apply.Enabled = remove.Enabled = edit.Enabled = false; }
            else { int pathCount = preset.Layout == null ? 0 : preset.Layout.PathCount; bool surround = PresetVisual.HasSurround(preset); selectedName.Text = preset.Name; selectedBadge.Text = surround ? "●  SURROUND + EXTRA DISPLAY" : "●  " + pathCount + " DISPLAY LAYOUT"; detail.Text = "Captured " + preset.CapturedAt.ToString("g") + "\r\n" + pathCount + " active display paths\r\nNVIDIA grid " + (String.IsNullOrEmpty(preset.NvidiaGridData) ? "not captured" : "ready"); apply.Enabled = remove.Enabled = edit.Enabled = true; }
        }
        private void SaveCurrent()
        {
            string name = InputBox.Show("Save current setup", "Name this preset:"); if (String.IsNullOrWhiteSpace(name)) return;
            try { SavedPreset existing = config.SavedPresets.Find(delegate(SavedPreset p) { return String.Equals(p.Name, name.Trim(), StringComparison.OrdinalIgnoreCase); }); if (existing != null && MessageBox.Show("A preset with that name exists. Replace it?", Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                SavedPreset preset = new SavedPreset { Name = name.Trim(), CapturedAt = DateTime.Now, Layout = DisplayConfig.Capture(), NvidiaGridData = NvApiBridge.Capture() }; if (existing != null) config.SavedPresets.Remove(existing); config.SavedPresets.Add(preset); config.Save(); RefreshCards(preset); SetStatus("Captured layout: " + preset.Name, Theme.Green); }
            catch (Exception ex) { MessageBox.Show("Could not capture the current display layout:\r\n" + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error); SetStatus("Capture failed.", Theme.Orange); }
        }
        private void ApplySelected()
        {
            SavedPreset preset = Selected; if (preset == null || preset.Layout == null) return; Toggle(false); SetStatus("Saving current layout before switch...", Theme.Orange);
            ThreadPool.QueueUserWorkItem(delegate { DisplayLayout rollback = null; string rollbackNvidia = null; bool changed = false; try { rollback = DisplayConfig.Capture(); rollbackNvidia = NvApiBridge.Capture(); RunCommands(preset.NvidiaAutomation); if (!String.IsNullOrEmpty(preset.NvidiaGridData)) { SetStatus("Switching NVIDIA Surround topology...", Theme.Orange); NvApiBridge.Apply(preset.NvidiaGridData); changed = true; DisplayConfig.WaitForActivePathCount(preset.Layout.PathCount, 30000); } SetStatus("Placing displays...", Theme.Orange); DisplayConfig.Apply(preset.Layout); changed = true; bool keep = false; Invoke((MethodInvoker)delegate { keep = DisplayConfirmation.Show(this, preset.Name, 20); }); if (!keep) { SetStatus("Reverting previous layout...", Theme.Orange); RestorePrevious(rollbackNvidia, rollback); SetStatus("Previous layout restored.", Theme.Green); } else SetStatus("Preset active: " + preset.Name, Theme.Green); }
                catch (Exception ex) { if (changed && rollback != null) { try { RestorePrevious(rollbackNvidia, rollback); } catch { } } Invoke((MethodInvoker)delegate { MessageBox.Show("Could not apply the preset:\r\n" + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error); }); SetStatus("Preset switch failed.", Theme.Orange); }
                finally { Invoke((MethodInvoker)delegate { Toggle(true); }); } });
        }
        private static void RestorePrevious(string nvidiaGrid, DisplayLayout windowsLayout) { if (!String.IsNullOrEmpty(nvidiaGrid)) { NvApiBridge.Apply(nvidiaGrid); DisplayConfig.WaitForActivePathCount(windowsLayout.PathCount, 30000); } DisplayConfig.Apply(windowsLayout); }
        private static void RunCommands(List<Command> commands) { foreach (Command command in commands) { string file = Environment.ExpandEnvironmentVariables(command.FileName ?? ""); Process p = Process.Start(new ProcessStartInfo(file, Environment.ExpandEnvironmentVariables(command.Arguments ?? "")) { UseShellExecute = true }); if (p == null) throw new InvalidOperationException("Windows could not start " + file); if (command.WaitForExit) p.WaitForExit(); if (command.DelayAfterMs > 0) Thread.Sleep(command.DelayAfterMs); } }
        private void DeleteSelected() { SavedPreset preset = Selected; if (preset != null && MessageBox.Show("Delete \"" + preset.Name + "\"?", Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes) { config.SavedPresets.Remove(preset); config.Save(); RefreshCards(null); SetStatus("Deleted preset.", Theme.Muted); } }
        private void EditAutomation() { if (Selected == null) return; config.Save(); Process.Start(new ProcessStartInfo("notepad.exe", "\"" + AppConfig.ConfigPath + "\"") { UseShellExecute = true }); SetStatus("Save the file, then restart to load changes.", Theme.Muted); }
        private void Toggle(bool enabled) { cards.Enabled = apply.Enabled = save.Enabled = remove.Enabled = edit.Enabled = enabled; }
        private void SetStatus(string value, Color color) { if (InvokeRequired) { Invoke((MethodInvoker)delegate { SetStatus(value, color); }); return; } status.Text = value; statusDot.BackColor = color; }
        private void DragWindow(object sender, MouseEventArgs e) { if (e.Button == MouseButtons.Left) { ReleaseCapture(); SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero); } }
        [DllImport("user32.dll")] static extern bool ReleaseCapture(); [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
    }

    internal static class Theme
    {
        public static readonly Color Background = Color.FromArgb(10, 12, 12);
        public static readonly Color Surface = Color.FromArgb(22, 26, 26);
        public static readonly Color DarkSurface = Color.FromArgb(16, 19, 19);
        public static readonly Color Card = Color.FromArgb(29, 34, 34);
        public static readonly Color Text = Color.FromArgb(240, 244, 242);
        public static readonly Color Muted = Color.FromArgb(151, 161, 157);
        public static readonly Color Orange = Color.FromArgb(244, 134, 31);
        public static readonly Color Green = Color.FromArgb(118, 185, 0);
        public static Label Label(Color color, float size, FontStyle style) { return new Label { AutoSize = false, ForeColor = color, BackColor = Color.Transparent, Font = new Font("Segoe UI", size, style), TextAlign = ContentAlignment.MiddleLeft }; }
        public static Button Button(string text, Color backColor, Color foreColor)
        {
            Button button = new Button { Text = text, BackColor = backColor, ForeColor = foreColor, FlatStyle = FlatStyle.Flat, FlatAppearance = { BorderSize = 0, MouseOverBackColor = Lighten(backColor, 12), MouseDownBackColor = Lighten(backColor, -12) }, Font = new Font("Segoe UI", 8.5f, FontStyle.Bold), Cursor = Cursors.Hand, TabStop = false };
            button.Paint += delegate(object sender, PaintEventArgs e) { Button b = (Button)sender; using (GraphicsPath path = Rounded(new Rectangle(0, 0, b.Width - 1, b.Height - 1), 6)) { b.Region = new Region(path); } };
            return button;
        }
        public static void DrawPanelBorder(object sender, PaintEventArgs e) { using (Pen pen = new Pen(Color.FromArgb(48, 58, 57))) e.Graphics.DrawRectangle(pen, 0, 0, ((Control)sender).Width - 1, ((Control)sender).Height - 1); }
        public static GraphicsPath Rounded(Rectangle rectangle, int radius) { GraphicsPath path = new GraphicsPath(); int diameter = radius * 2; path.AddArc(rectangle.X, rectangle.Y, diameter, diameter, 180, 90); path.AddArc(rectangle.Right - diameter, rectangle.Y, diameter, diameter, 270, 90); path.AddArc(rectangle.Right - diameter, rectangle.Bottom - diameter, diameter, diameter, 0, 90); path.AddArc(rectangle.X, rectangle.Bottom - diameter, diameter, diameter, 90, 90); path.CloseFigure(); return path; }
        static Color Lighten(Color color, int delta) { return Color.FromArgb(Math.Max(0, Math.Min(255, color.R + delta)), Math.Max(0, Math.Min(255, color.G + delta)), Math.Max(0, Math.Min(255, color.B + delta))); }
    }

    internal sealed class PresetCard : Control
    {
        public SavedPreset Preset { get; private set; }
        private bool selected;
        public bool Selected { get { return selected; } set { selected = value; Invalidate(); } }
        public PresetCard(SavedPreset preset) { Preset = preset; Size = new Size(438, 95); Margin = new Padding(0, 0, 0, 10); Cursor = Cursors.Hand; DoubleBuffered = true; }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e); e.Graphics.SmoothingMode = SmoothingMode.AntiAlias; Rectangle bounds = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath shape = Theme.Rounded(bounds, 8)) { using (SolidBrush background = new SolidBrush(selected ? Color.FromArgb(37, 47, 42) : Theme.Card)) e.Graphics.FillPath(background, shape); using (Pen border = new Pen(selected ? Theme.Green : Color.FromArgb(49, 58, 57), selected ? 2 : 1)) e.Graphics.DrawPath(border, shape); }
            if (selected) { using (SolidBrush stripe = new SolidBrush(Theme.Green)) e.Graphics.FillRectangle(stripe, 0, 12, 4, Height - 24); }
            int displayCount = Preset.Layout == null ? 0 : Preset.Layout.PathCount; bool surround = PresetVisual.HasSurround(Preset); DrawMonitors(e.Graphics, new Rectangle(18, 19, 110, 58), surround, displayCount);
            TextRenderer.DrawText(e.Graphics, Preset.Name ?? "Unnamed preset", new Font("Segoe UI", 10.5f, FontStyle.Bold), new Rectangle(145, 18, 255, 23), Theme.Text, TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter);
            string badge = surround ? "SURROUND + EXTRA" : displayCount + " DISPLAY LAYOUT"; TextRenderer.DrawText(e.Graphics, badge, new Font("Segoe UI", 7.5f, FontStyle.Bold), new Rectangle(145, 44, 200, 16), surround ? Theme.Green : Theme.Orange, TextFormatFlags.VerticalCenter);
            string timestamp = Preset.CapturedAt == DateTime.MinValue ? "Saved preset" : "Captured " + Preset.CapturedAt.ToString("g"); TextRenderer.DrawText(e.Graphics, timestamp, new Font("Segoe UI", 8f), new Rectangle(145, 64, 250, 16), Theme.Muted, TextFormatFlags.VerticalCenter);
        }
        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); Invalidate(); }
        private static void DrawMonitors(Graphics graphics, Rectangle area, bool surround, int displayCount)
        {
            using (Pen pen = new Pen(Color.FromArgb(116, 130, 125), 1.4f)) using (SolidBrush fill = new SolidBrush(Color.FromArgb(44, 52, 50)))
            {
                if (surround) { Rectangle baseScreen = new Rectangle(area.X, area.Y + 26, 104, 26); graphics.FillRectangle(fill, baseScreen); graphics.DrawRectangle(pen, baseScreen); graphics.DrawLine(pen, area.X + 35, baseScreen.Y, area.X + 35, baseScreen.Bottom); graphics.DrawLine(pen, area.X + 69, baseScreen.Y, area.X + 69, baseScreen.Bottom); Rectangle extra = new Rectangle(area.X + 38, area.Y, 30, 22); graphics.FillRectangle(fill, extra); graphics.DrawRectangle(new Pen(Theme.Green, 1.5f), extra); }
                else if (displayCount <= 2) { for (int i = 0; i < Math.Max(1, displayCount); i++) { Rectangle screen = new Rectangle(area.X + i * 54, area.Y + 16, 49, 31); graphics.FillRectangle(fill, screen); graphics.DrawRectangle(new Pen(Theme.Orange, 1.5f), screen); } }
                else { for (int i = 0; i < displayCount; i++) { int row = i / 3, column = i % 3; Rectangle screen = new Rectangle(area.X + column * 35, area.Y + 8 + row * 29, 32, 24); graphics.FillRectangle(fill, screen); graphics.DrawRectangle(i == displayCount - 1 ? new Pen(Theme.Orange, 1.5f) : pen, screen); } }
            }
        }
    }

    internal static class PresetVisual
    {
        // NvApiSurroundBridge stores: magic, structure size, grid count, then NV_MOSAIC_GRID_TOPO records.
        // In each record rows and columns are the second and third 32-bit fields.
        public static bool HasSurround(SavedPreset preset)
        {
            if (preset == null || String.IsNullOrEmpty(preset.NvidiaGridData)) return false;
            try
            {
                byte[] data = Convert.FromBase64String(preset.NvidiaGridData); if (data.Length < 12) return false;
                int size = BitConverter.ToInt32(data, 4), count = BitConverter.ToInt32(data, 8); if (size < 20 || count < 1 || data.Length < 12 + size * count) return false;
                for (int i = 0; i < count; i++) { int start = 12 + i * size; int rows = BitConverter.ToInt32(data, start + 4), columns = BitConverter.ToInt32(data, start + 8); if (rows > 1 || columns > 1) return true; }
            }
            catch (FormatException) { }
            return false;
        }
    }

    internal sealed class PresetList : Panel
    {
        private const int CardHeight = 95, Gap = 10, ScrollbarWidth = 12;
        private readonly List<PresetCard> cards = new List<PresetCard>();
        private int scrollPosition, dragStartY, dragStartScroll;
        private bool dragging;
        public IEnumerable<PresetCard> Cards { get { return cards; } }
        public PresetList() { DoubleBuffered = true; SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true); }
        public void ClearCards() { foreach (PresetCard card in cards) card.Dispose(); cards.Clear(); scrollPosition = 0; Invalidate(); }
        public void AddCard(PresetCard card) { cards.Add(card); card.MouseWheel += delegate(object sender, MouseEventArgs e) { OnMouseWheel(e); }; Controls.Add(card); LayoutCards(); }
        private int ContentHeight { get { return cards.Count == 0 ? 0 : cards.Count * (CardHeight + Gap) - Gap; } }
        private int MaximumScroll { get { return Math.Max(0, ContentHeight - ClientSize.Height); } }
        private void LayoutCards() { int width = Math.Max(1, ClientSize.Width - ScrollbarWidth - 5); for (int i = 0; i < cards.Count; i++) cards[i].SetBounds(0, i * (CardHeight + Gap) - scrollPosition, width, CardHeight); Invalidate(); }
        private void SetScroll(int value) { scrollPosition = Math.Max(0, Math.Min(MaximumScroll, value)); LayoutCards(); }
        protected override void OnResize(EventArgs e) { base.OnResize(e); SetScroll(scrollPosition); }
        protected override void OnMouseWheel(MouseEventArgs e) { base.OnMouseWheel(e); SetScroll(scrollPosition - Math.Sign(e.Delta) * 75); }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e); if (MaximumScroll <= 0) return;
            Rectangle track = new Rectangle(Width - ScrollbarWidth, 0, ScrollbarWidth, Height); using (SolidBrush trackBrush = new SolidBrush(Theme.DarkSurface)) e.Graphics.FillRectangle(trackBrush, track);
            Rectangle thumb = ThumbRectangle(); using (GraphicsPath shape = Theme.Rounded(thumb, 5)) using (SolidBrush thumbBrush = new SolidBrush(Theme.Orange)) e.Graphics.FillPath(thumbBrush, shape);
        }
        private Rectangle ThumbRectangle()
        {
            int height = Math.Max(32, (int)((float)Height * Height / Math.Max(ContentHeight, 1))); int range = Math.Max(1, Height - height); int y = (int)((float)scrollPosition / MaximumScroll * range); return new Rectangle(Width - ScrollbarWidth + 2, y + 2, ScrollbarWidth - 4, height - 4);
        }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (MaximumScroll > 0 && e.X >= Width - ScrollbarWidth) { dragging = true; dragStartY = e.Y; dragStartScroll = scrollPosition; Capture = true; } }
        protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); if (!dragging) return; Rectangle thumb = ThumbRectangle(); int range = Math.Max(1, Height - Math.Max(1, thumb.Height + 4)); SetScroll(dragStartScroll + (e.Y - dragStartY) * MaximumScroll / range); }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); dragging = false; Capture = false; }
    }

    public static class InputBox
    {
        public static string Show(string title, string prompt)
        {
            Form box = new Form { Text = title, ClientSize = new Size(410, 145), FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent, MaximizeBox = false, MinimizeBox = false, BackColor = Theme.Surface, ForeColor = Theme.Text };
            Label label = Theme.Label(Theme.Text, 10, FontStyle.Bold); label.Text = prompt; label.SetBounds(20, 17, 365, 24);
            TextBox input = new TextBox { Left = 20, Top = 48, Width = 370, BackColor = Theme.Background, ForeColor = Theme.Text, BorderStyle = BorderStyle.FixedSingle, Font = new Font("Segoe UI", 10f) };
            Button ok = Theme.Button("SAVE", Theme.Orange, Theme.Background); ok.SetBounds(214, 96, 85, 32); ok.DialogResult = DialogResult.OK;
            Button cancel = Theme.Button("CANCEL", Theme.DarkSurface, Theme.Muted); cancel.SetBounds(305, 96, 85, 32); cancel.DialogResult = DialogResult.Cancel;
            box.Controls.Add(label); box.Controls.Add(input); box.Controls.Add(ok); box.Controls.Add(cancel); box.AcceptButton = ok; box.CancelButton = cancel; return box.ShowDialog() == DialogResult.OK ? input.Text : null;
        }
    }

    public static class DisplayConfirmation
    {
        public static bool Show(IWin32Window owner, string presetName, int seconds)
        {
            Form dialog = new Form { Text = "Confirm display setup", ClientSize = new Size(460, 245), FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterScreen, TopMost = true, MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = true, BackColor = Theme.Surface, ForeColor = Theme.Text };
            Label eyebrow = Theme.Label(Theme.Orange, 8, FontStyle.Bold); eyebrow.Text = "DISPLAY PROFILE APPLIED"; eyebrow.SetBounds(28, 24, 380, 16);
            Label message = Theme.Label(Theme.Text, 13, FontStyle.Bold); message.Text = "Keep \"" + presetName + "\"?"; message.SetBounds(28, 48, 400, 29);
            Label countdown = Theme.Label(Theme.Green, 28, FontStyle.Bold); countdown.TextAlign = ContentAlignment.MiddleCenter; countdown.SetBounds(28, 84, 404, 43);
            Label explanation = Theme.Label(Theme.Muted, 9, FontStyle.Regular); explanation.Text = "The previous layout returns automatically if unconfirmed."; explanation.TextAlign = ContentAlignment.MiddleCenter; explanation.SetBounds(28, 127, 404, 23);
            Button revert = Theme.Button("REVERT NOW", Theme.DarkSurface, Theme.Muted); revert.SetBounds(84, 175, 135, 40); revert.DialogResult = DialogResult.Cancel;
            Button keep = Theme.Button("KEEP SETTINGS", Theme.Green, Theme.Background); keep.SetBounds(227, 175, 150, 40); keep.DialogResult = DialogResult.OK;
            int remaining = seconds; countdown.Text = remaining + " seconds";
            System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 1000 };
            timer.Tick += delegate { remaining--; countdown.Text = Math.Max(remaining, 0) + " seconds"; if (remaining <= 0) { timer.Stop(); dialog.DialogResult = DialogResult.Cancel; dialog.Close(); } };
            dialog.Controls.Add(eyebrow); dialog.Controls.Add(message); dialog.Controls.Add(countdown); dialog.Controls.Add(explanation); dialog.Controls.Add(keep); dialog.Controls.Add(revert); dialog.AcceptButton = keep; dialog.CancelButton = revert; dialog.FormClosed += delegate { timer.Stop(); }; timer.Start();
            return dialog.ShowDialog(owner) == DialogResult.OK;
        }
    }

    public static class NvApiBridge
    {
        private static string ExecutablePath { get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "NvApiSurroundBridge.exe"); } }
        public static string Capture()
        {
            string output = Run("capture");
            if (!output.StartsWith("OK ") || output.Length < 10) throw new InvalidOperationException("NVIDIA driver API did not return a display topology. " + output);
            return output.Substring(3).Trim();
        }
        public static void Apply(string gridData)
        {
            string output = Run("apply \"" + gridData + "\"");
            if (output != "OK") throw new InvalidOperationException("NVIDIA driver API could not apply the saved topology. " + output);
        }
        private static string Run(string arguments)
        {
            if (!File.Exists(ExecutablePath)) throw new InvalidOperationException("NvApiSurroundBridge.exe is missing beside MonitorPresetSwitcher.exe.");
            ProcessStartInfo start = new ProcessStartInfo(ExecutablePath, arguments) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
            using (Process process = Process.Start(start))
            {
                string standardOutput = process.StandardOutput.ReadToEnd().Trim(); string standardError = process.StandardError.ReadToEnd().Trim(); process.WaitForExit();
                if (process.ExitCode != 0) throw new InvalidOperationException(String.IsNullOrEmpty(standardOutput) ? standardError : standardOutput);
                return standardOutput;
            }
        }
    }

    public sealed class DisplayLayout { public int PathCount { get; set; } public int ModeCount { get; set; } public byte[][] Paths { get; set; } public byte[][] Modes { get; set; } public string[] TargetIdentities { get; set; } }
    public static class DisplayConfig
    {
        const uint QDC_ONLY_ACTIVE_PATHS = 2;
        const uint SDC_APPLY = 0x80, SDC_USE_SUPPLIED_DISPLAY_CONFIG = 0x20, SDC_SAVE_TO_DATABASE = 0x200, SDC_ALLOW_CHANGES = 0x400;
        [DllImport("user32.dll")] static extern int GetDisplayConfigBufferSizes(uint flags, out uint paths, out uint modes);
        [DllImport("user32.dll")] static extern int QueryDisplayConfig(uint flags, ref uint paths, [Out] DISPLAYCONFIG_PATH_INFO[] pathArray, ref uint modes, [Out] DISPLAYCONFIG_MODE_INFO[] modeArray, IntPtr topology);
        [DllImport("user32.dll")] static extern int SetDisplayConfig(uint paths, DISPLAYCONFIG_PATH_INFO[] pathArray, uint modes, DISPLAYCONFIG_MODE_INFO[] modeArray, uint flags);
        [DllImport("user32.dll")] static extern int DisplayConfigGetDeviceInfo(ref DISPLAYCONFIG_TARGET_DEVICE_NAME requestPacket);
        [StructLayout(LayoutKind.Sequential)] struct LUID { public uint LowPart; public int HighPart; }
        [StructLayout(LayoutKind.Sequential)] struct RATIONAL { public uint Numerator; public uint Denominator; }
        [StructLayout(LayoutKind.Sequential)] struct SOURCE { public LUID AdapterId; public uint Id; public uint ModeInfoIdx; public uint StatusFlags; }
        [StructLayout(LayoutKind.Sequential)] struct TARGET { public LUID AdapterId; public uint Id; public uint ModeInfoIdx; public uint OutputTechnology; public uint Rotation; public uint Scaling; public RATIONAL RefreshRate; public uint ScanLineOrdering; public int TargetAvailable; public uint StatusFlags; }
        [StructLayout(LayoutKind.Sequential)] struct DISPLAYCONFIG_PATH_INFO { public SOURCE SourceInfo; public TARGET TargetInfo; public uint Flags; }
        [StructLayout(LayoutKind.Sequential)] struct DISPLAYCONFIG_MODE_INFO { public uint InfoType; public uint Id; public LUID AdapterId; [MarshalAs(UnmanagedType.ByValArray, SizeConst = 48)] public byte[] Info; }
        [StructLayout(LayoutKind.Sequential)] struct DISPLAYCONFIG_DEVICE_INFO_HEADER { public uint Type; public uint Size; public LUID AdapterId; public uint Id; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct DISPLAYCONFIG_TARGET_DEVICE_NAME { public DISPLAYCONFIG_DEVICE_INFO_HEADER Header; public uint Flags; public uint OutputTechnology; public ushort EdidManufactureId; public ushort EdidProductCodeId; public uint ConnectorInstance; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string MonitorFriendlyDeviceName; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string MonitorDevicePath; }
        public static DisplayLayout Capture()
        {
            uint pc, mc; Check(GetDisplayConfigBufferSizes(QDC_ONLY_ACTIVE_PATHS, out pc, out mc)); DISPLAYCONFIG_PATH_INFO[] paths = new DISPLAYCONFIG_PATH_INFO[pc]; DISPLAYCONFIG_MODE_INFO[] modes = NewModes(mc);
            Check(QueryDisplayConfig(QDC_ONLY_ACTIVE_PATHS, ref pc, paths, ref mc, modes, IntPtr.Zero)); Array.Resize(ref paths, (int)pc); Array.Resize(ref modes, (int)mc);
            string[] identities = new string[paths.Length]; for (int i = 0; i < paths.Length; i++) identities[i] = TargetIdentity(paths[i].TargetInfo);
            return new DisplayLayout { PathCount = (int)pc, ModeCount = (int)mc, Paths = ToBytes(paths), Modes = ToBytes(modes), TargetIdentities = identities };
        }
        public static void Apply(DisplayLayout layout)
        {
            if (layout.Paths == null || layout.Modes == null) throw new InvalidOperationException("This preset has no display layout.");
            // Windows target and adapter IDs are transient. Rebuild the configuration from the paths that exist now,
            // then transfer only the saved desktop positions to their current matching displays.
            DisplayLayout current = Capture();
            if (current.PathCount != layout.PathCount) throw new InvalidOperationException("Windows currently exposes " + current.PathCount + " display path(s), but this preset requires " + layout.PathCount + ".");
            DISPLAYCONFIG_PATH_INFO[] savedPaths = FromPathBytes(layout.Paths), currentPaths = FromPathBytes(current.Paths);
            DISPLAYCONFIG_MODE_INFO[] savedModes = FromModeBytes(layout.Modes), currentModes = FromModeBytes(current.Modes);
            bool[] used = new bool[currentPaths.Length]; int matches = 0;
            for (int savedIndex = 0; savedIndex < savedPaths.Length; savedIndex++)
            {
                int currentIndex = FindCurrentPath(layout, current, savedPaths, currentPaths, savedModes, currentModes, savedIndex, used);
                if (currentIndex >= 0) { used[currentIndex] = true; CopyDesktopPosition(savedPaths[savedIndex], currentPaths[currentIndex], savedModes, currentModes); matches++; }
            }
            if (matches == 0) throw new InvalidOperationException("The saved displays could not be matched to the current display topology.");
            Check(SetDisplayConfig((uint)currentPaths.Length, currentPaths, (uint)currentModes.Length, currentModes, SDC_APPLY | SDC_USE_SUPPLIED_DISPLAY_CONFIG | SDC_SAVE_TO_DATABASE | SDC_ALLOW_CHANGES));
        }
        static int FindCurrentPath(DisplayLayout savedLayout, DisplayLayout currentLayout, DISPLAYCONFIG_PATH_INFO[] savedPaths, DISPLAYCONFIG_PATH_INFO[] currentPaths, DISPLAYCONFIG_MODE_INFO[] savedModes, DISPLAYCONFIG_MODE_INFO[] currentModes, int savedIndex, bool[] used)
        {
            string savedIdentity = savedLayout.TargetIdentities != null && savedIndex < savedLayout.TargetIdentities.Length ? savedLayout.TargetIdentities[savedIndex] : null;
            if (!String.IsNullOrEmpty(savedIdentity) && currentLayout.TargetIdentities != null)
                for (int i = 0; i < currentPaths.Length; i++) if (!used[i] && i < currentLayout.TargetIdentities.Length && String.Equals(savedIdentity, currentLayout.TargetIdentities[i], StringComparison.OrdinalIgnoreCase)) return i;
            uint width = SourceWidth(savedPaths[savedIndex], savedModes), height = SourceHeight(savedPaths[savedIndex], savedModes);
            if (width != 0 && height != 0)
                for (int i = 0; i < currentPaths.Length; i++) if (!used[i] && SourceWidth(currentPaths[i], currentModes) == width && SourceHeight(currentPaths[i], currentModes) == height) return i;
            for (int i = 0; i < currentPaths.Length; i++) if (!used[i]) return i; // Legacy presets have no stable identity; preserve their order as a final fallback.
            return -1;
        }
        static void CopyDesktopPosition(DISPLAYCONFIG_PATH_INFO savedPath, DISPLAYCONFIG_PATH_INFO currentPath, DISPLAYCONFIG_MODE_INFO[] savedModes, DISPLAYCONFIG_MODE_INFO[] currentModes)
        {
            if (savedPath.SourceInfo.ModeInfoIdx == UInt32.MaxValue || currentPath.SourceInfo.ModeInfoIdx == UInt32.MaxValue || savedPath.SourceInfo.ModeInfoIdx >= savedModes.Length || currentPath.SourceInfo.ModeInfoIdx >= currentModes.Length) return;
            int savedModeIndex = (int)savedPath.SourceInfo.ModeInfoIdx, currentModeIndex = (int)currentPath.SourceInfo.ModeInfoIdx;
            DISPLAYCONFIG_MODE_INFO savedMode = savedModes[savedModeIndex], currentMode = currentModes[currentModeIndex];
            if (savedMode.InfoType != 1 || currentMode.InfoType != 1 || savedMode.Info == null || currentMode.Info == null) return;
            Buffer.BlockCopy(savedMode.Info, 12, currentMode.Info, 12, 8); // DISPLAYCONFIG_SOURCE_MODE.position (X,Y); retain freshly enumerated size and pixel format.
            currentModes[currentModeIndex] = currentMode;
        }
        static uint SourceWidth(DISPLAYCONFIG_PATH_INFO path, DISPLAYCONFIG_MODE_INFO[] modes) { return SourceModeValue(path, modes, 0); }
        static uint SourceHeight(DISPLAYCONFIG_PATH_INFO path, DISPLAYCONFIG_MODE_INFO[] modes) { return SourceModeValue(path, modes, 4); }
        static uint SourceModeValue(DISPLAYCONFIG_PATH_INFO path, DISPLAYCONFIG_MODE_INFO[] modes, int offset) { if (path.SourceInfo.ModeInfoIdx == UInt32.MaxValue || path.SourceInfo.ModeInfoIdx >= modes.Length) return 0; int index = (int)path.SourceInfo.ModeInfoIdx; if (modes[index].InfoType != 1 || modes[index].Info == null) return 0; return BitConverter.ToUInt32(modes[index].Info, offset); }
        static string TargetIdentity(TARGET target)
        {
            DISPLAYCONFIG_TARGET_DEVICE_NAME name = new DISPLAYCONFIG_TARGET_DEVICE_NAME(); name.Header.Type = 2; name.Header.Size = (uint)Marshal.SizeOf(typeof(DISPLAYCONFIG_TARGET_DEVICE_NAME)); name.Header.AdapterId = target.AdapterId; name.Header.Id = target.Id;
            if (DisplayConfigGetDeviceInfo(ref name) == 0 && !String.IsNullOrWhiteSpace(name.MonitorDevicePath)) return name.MonitorDevicePath.Trim().ToUpperInvariant();
            return "FALLBACK:" + (name.MonitorFriendlyDeviceName ?? "").Trim().ToUpperInvariant() + ":" + target.OutputTechnology + ":" + target.RefreshRate.Numerator + "/" + target.RefreshRate.Denominator;
        }
        public static void WaitForActivePathCount(int expectedPaths, int timeoutMilliseconds)
        {
            Stopwatch watch = Stopwatch.StartNew();
            while (watch.ElapsedMilliseconds < timeoutMilliseconds)
            {
                uint paths, modes;
                if (GetDisplayConfigBufferSizes(QDC_ONLY_ACTIVE_PATHS, out paths, out modes) == 0 && paths == expectedPaths) return;
                Thread.Sleep(250);
            }
            throw new InvalidOperationException("Windows did not enumerate the expected " + expectedPaths + " active display path(s) after the NVIDIA topology changed.");
        }
        static DISPLAYCONFIG_MODE_INFO[] NewModes(uint count) { DISPLAYCONFIG_MODE_INFO[] items = new DISPLAYCONFIG_MODE_INFO[count]; for (int i = 0; i < items.Length; i++) items[i].Info = new byte[48]; return items; }
        static byte[][] ToBytes(DISPLAYCONFIG_PATH_INFO[] values) { byte[][] output = new byte[values.Length][]; for (int i = 0; i < values.Length; i++) output[i] = StructToBytes(values[i]); return output; }
        static byte[][] ToBytes(DISPLAYCONFIG_MODE_INFO[] values) { byte[][] output = new byte[values.Length][]; for (int i = 0; i < values.Length; i++) output[i] = StructToBytes(values[i]); return output; }
        static DISPLAYCONFIG_PATH_INFO[] FromPathBytes(byte[][] bytes) { DISPLAYCONFIG_PATH_INFO[] output = new DISPLAYCONFIG_PATH_INFO[bytes.Length]; for (int i = 0; i < bytes.Length; i++) output[i] = BytesToStruct<DISPLAYCONFIG_PATH_INFO>(bytes[i]); return output; }
        static DISPLAYCONFIG_MODE_INFO[] FromModeBytes(byte[][] bytes) { DISPLAYCONFIG_MODE_INFO[] output = new DISPLAYCONFIG_MODE_INFO[bytes.Length]; for (int i = 0; i < bytes.Length; i++) output[i] = BytesToStruct<DISPLAYCONFIG_MODE_INFO>(bytes[i]); return output; }
        static byte[] StructToBytes<T>(T value) { int length = Marshal.SizeOf(typeof(T)); IntPtr p = Marshal.AllocHGlobal(length); try { Marshal.StructureToPtr(value, p, false); byte[] b = new byte[length]; Marshal.Copy(p, b, 0, length); return b; } finally { Marshal.FreeHGlobal(p); } }
        static T BytesToStruct<T>(byte[] b) { IntPtr p = Marshal.AllocHGlobal(b.Length); try { Marshal.Copy(b, 0, p, b.Length); return (T)Marshal.PtrToStructure(p, typeof(T)); } finally { Marshal.FreeHGlobal(p); } }
        static void Check(int result) { if (result != 0) throw new InvalidOperationException("Windows display configuration error " + result + ". Connect the same monitors used when this preset was saved, then try again."); }
    }
}
