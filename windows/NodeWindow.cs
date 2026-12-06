using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;

static class Program {
    [STAThread]
    static void Main(string[] args) {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        bool first;
        using (var mutex = new System.Threading.Mutex(true, @"Local\CellCloudNodeDesktop", out first))
        using (var showRequest = new System.Threading.EventWaitHandle(false, System.Threading.EventResetMode.AutoReset, @"Local\CellCloudNodeDesktop.Show")) {
            if (first) Application.Run(new NodeWindow(Array.IndexOf(args, "--start") >= 0, showRequest));
            else showRequest.Set();
        }
    }
}

sealed class Palette {
    public Color Canvas, Ink, Surface, GuideSurface, Input, ButtonSurface, Muted, Teal, Rule, AccentText, TealHover, ButtonHover, ButtonDown;

    public static Palette Dark() {
        return new Palette {
            Canvas = Color.FromArgb(18, 18, 20), Ink = Color.FromArgb(232, 233, 224),
            Surface = Color.FromArgb(32, 32, 32), GuideSurface = Color.FromArgb(24, 25, 27),
            Input = Color.Black, ButtonSurface = Color.FromArgb(42, 43, 45),
            Muted = Color.FromArgb(174, 178, 169), Teal = Color.FromArgb(111, 199, 186),
            Rule = Color.FromArgb(75, 78, 73), AccentText = Color.FromArgb(18, 45, 40),
            TealHover = Color.FromArgb(138, 216, 204), ButtonHover = Color.FromArgb(52, 53, 56),
            ButtonDown = Color.FromArgb(35, 36, 38)
        };
    }

    public static Palette Light() {
        return new Palette {
            Canvas = Color.FromArgb(244, 245, 242), Ink = Color.FromArgb(23, 25, 26),
            Surface = Color.FromArgb(255, 255, 255), GuideSurface = Color.FromArgb(236, 238, 234),
            Input = Color.FromArgb(255, 255, 255), ButtonSurface = Color.FromArgb(230, 232, 227),
            Muted = Color.FromArgb(88, 95, 88), Teal = Color.FromArgb(20, 126, 114),
            Rule = Color.FromArgb(210, 214, 206), AccentText = Color.FromArgb(255, 255, 255),
            TealHover = Color.FromArgb(27, 147, 132), ButtonHover = Color.FromArgb(218, 221, 215),
            ButtonDown = Color.FromArgb(201, 205, 198)
        };
    }
}

sealed class DarkButton : Button {
    public Color DisabledText = Color.FromArgb(150, 154, 147);

    protected override void OnPaint(PaintEventArgs e) {
        if (Enabled) { base.OnPaint(e); return; }
        var g = e.Graphics;
        using (var fill = new SolidBrush(BackColor)) g.FillRectangle(fill, ClientRectangle);
        var border = FlatAppearance.BorderColor;
        if (!border.IsEmpty && FlatAppearance.BorderSize > 0)
            using (var pen = new Pen(border)) g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
        var flags = TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis;
        if (TextAlign == ContentAlignment.MiddleLeft) flags |= TextFormatFlags.Left;
        else if (TextAlign == ContentAlignment.MiddleRight) flags |= TextFormatFlags.Right;
        else flags |= TextFormatFlags.HorizontalCenter;
        var area = ClientRectangle;
        area.X += Padding.Left;
        area.Width = Math.Max(0, area.Width - Padding.Horizontal);
        TextRenderer.DrawText(g, Text, Font, area, DisabledText, flags);
    }
}

sealed class ScrollView : Panel {
    public readonly Control Body;
    public bool LightTheme;
    int offset;
    bool dragging;
    int dragStart, dragOrigin;

    public ScrollView(Control body) {
        Body = body;
        BackColor = Color.Transparent;
        DoubleBuffered = true;
        Controls.Add(body);
        body.Location = Point.Empty;
        body.SizeChanged += (s, e) => { Clamp(); Invalidate(); };
    }

    int Max { get { return Math.Max(0, Body.Height - ClientSize.Height); } }

    public void ScrollTo(int value) {
        offset = Math.Max(0, Math.Min(Max, value));
        Body.Top = -offset;
        Invalidate();
    }

    void Clamp() {
        if (offset > Max) { offset = Max; Body.Top = -offset; }
    }

    protected override void OnResize(EventArgs e) {
        base.OnResize(e);
        Body.Width = Math.Max(0, ClientSize.Width - 12);
        Clamp();
        Invalidate();
    }

    protected override void OnMouseWheel(MouseEventArgs e) {
        ScrollTo(offset - e.Delta * 3 / 4);
        base.OnMouseWheel(e);
    }

    public void WireWheel() { WireWheel(Body); }

    void WireWheel(Control control) {
        control.MouseWheel += (s, e) => ScrollTo(offset - e.Delta * 3 / 4);
        foreach (Control child in control.Controls) WireWheel(child);
    }

    protected override void OnPaint(PaintEventArgs e) {
        base.OnPaint(e);
        if (Max <= 0) return;
        int width = 6, x = ClientSize.Width - width - 3, top = 4, height = ClientSize.Height - 8;
        if (height <= 10) return;
        var trackColor = LightTheme ? Color.FromArgb(222, 225, 219) : Color.FromArgb(24, 28, 31);
        var barColor = LightTheme ? Color.FromArgb(150, 156, 148) : Color.FromArgb(76, 84, 88);
        using (var track = new SolidBrush(trackColor)) e.Graphics.FillRectangle(track, x, top, width, height);
        int thumb = Math.Max(28, (int)((long)height * ClientSize.Height / Math.Max(1, Body.Height)));
        int y = top + (int)((long)(height - thumb) * offset / Math.Max(1, Max));
        using (var bar = new SolidBrush(barColor)) e.Graphics.FillRectangle(bar, x, y, width, thumb);
    }

    protected override void OnMouseDown(MouseEventArgs e) {
        if (Max > 0 && e.X >= ClientSize.Width - 16) {
            dragging = true;
            dragStart = e.Y;
            dragOrigin = offset;
            Capture = true;
        }
        base.OnMouseDown(e);
    }

    protected override void OnMouseMove(MouseEventArgs e) {
        if (dragging) {
            int height = ClientSize.Height - 8;
            int thumb = Math.Max(28, (int)((long)height * ClientSize.Height / Math.Max(1, Body.Height)));
            int range = Math.Max(1, height - thumb);
            ScrollTo(dragOrigin + (e.Y - dragStart) * Max / range);
        }
        base.OnMouseMove(e);
    }

    protected override void OnMouseUp(MouseEventArgs e) {
        dragging = false;
        Capture = false;
        base.OnMouseUp(e);
    }
}

sealed class NodeWindow : Form {
    const string Guide = "https://kaspacell.cloud/?operator-guide=1#nodes";
    const string Repository = "https://github.com/bananaishere/Kaspa-CellCloud-Storage-Node";
    Palette palette = Palette.Dark();
    bool lightTheme;
    Color Canvas { get { return palette.Canvas; } }
    Color Ink { get { return palette.Ink; } }
    Color Surface { get { return palette.Surface; } }
    Color GuideSurface { get { return palette.GuideSurface; } }
    Color Input { get { return palette.Input; } }
    Color ButtonSurface { get { return palette.ButtonSurface; } }
    Color Muted { get { return palette.Muted; } }
    Color Teal { get { return palette.Teal; } }
    Color Rule { get { return palette.Rule; } }
    Color AccentText { get { return palette.AccentText; } }
    readonly bool pt = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "pt";
    readonly string home, settings;
    readonly JavaScriptSerializer json = new JavaScriptSerializer();
    readonly ComboBox mode = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
    readonly DarkButton privateChoice = new DarkButton(), publicChoice = new DarkButton();
    TableLayoutPanel publicFields;
    readonly TextBox name = new TextBox(), domain = new TextBox(), folder = new TextBox();
    readonly NumericUpDown quota = new NumericUpDown { Minimum = 1, Maximum = 1024, Value = 1 };
    readonly NumericUpDown port = new NumericUpDown { Minimum = 1024, Maximum = 65535, Value = 8080 };
    readonly NumericUpDown mailPort = new NumericUpDown { Minimum = 1024, Maximum = 65535, Value = 8081 };
    readonly CheckBox uploads = new CheckBox { AutoSize = true }, startup = new CheckBox { AutoSize = true };
    readonly CheckBox mailEnabled = new CheckBox { AutoSize = true };
    readonly Button start = new DarkButton(), stop = new DarkButton(), check = new DarkButton(), register = new DarkButton();
    readonly Button checkMail = new DarkButton(), registerMail = new DarkButton();
    readonly DarkButton themeButton = new DarkButton();
    readonly ListBox publications = new ListBox { Height = 150, IntegralHeight = false, Dock = DockStyle.Fill, BorderStyle = BorderStyle.FixedSingle };
    readonly Button refreshPublications = new DarkButton(), removePublication = new DarkButton();
    readonly Label publicationsHint = new Label { AutoSize = true };
    readonly FlowLayoutPanel mailActions = new FlowLayoutPanel { AutoSize = true, Margin = Padding.Empty };
    readonly Label mailHint = new Label { AutoSize = true, MaximumSize = new Size(780, 0), Margin = new Padding(0, 8, 0, 0) };
    readonly Label publicHint = new Label { AutoSize = true, MaximumSize = new Size(820, 0) };
    readonly Button moveToTray = new DarkButton();
    readonly Label status = new Label { AutoSize = true, MaximumSize = new Size(520, 0) };
    readonly Label connectionBadge = new Label();
    readonly TextBox details = new TextBox { ReadOnly = true, Multiline = true, ScrollBars = ScrollBars.Vertical, Height = 62 };
    readonly NotifyIcon tray = new NotifyIcon();
    readonly ContextMenuStrip trayMenu = new ContextMenuStrip();
    readonly ToolStripMenuItem trayStop = new ToolStripMenuItem(), trayExit = new ToolStripMenuItem();
    readonly Timer showTimer = new Timer { Interval = 250 };
    readonly Timer themeTimer = new Timer { Interval = 150 };
    readonly Icon brandIcon;
    readonly Image brandImage;
    TableLayoutPanel controlBody;
    Process node, proxy;
    string payload, publicProfile, mailProfile;
    bool working, closing;

    string L(string portuguese, string english) { return pt ? portuguese : english; }

    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr handle);
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] static extern int SetWindowTheme(IntPtr hwnd, string subApp, string subId);

    void ThemeLate(Control control) {
        Action apply = () => ThemeNative(control);
        if (control.IsHandleCreated) apply(); else control.HandleCreated += (s, e) => apply();
    }

    static void Darken(Control control) {
        Action apply = () => { try { SetWindowTheme(control.Handle, "DarkMode_Explorer", null); } catch { } };
        if (control.IsHandleCreated) apply(); else control.HandleCreated += (s, e) => apply();
    }

    void ThemeNative(Control control) {
        try { SetWindowTheme(control.Handle, lightTheme ? "Explorer" : "DarkMode_Explorer", null); } catch { }
    }

    static Color Map(Color value, Palette from, Palette to) {
        if (value.IsEmpty) return value;
        if (value == from.Canvas) return to.Canvas;
        if (value == from.Ink) return to.Ink;
        if (value == from.Surface) return to.Surface;
        if (value == from.GuideSurface) return to.GuideSurface;
        if (value == from.Input) return to.Input;
        if (value == from.ButtonSurface) return to.ButtonSurface;
        if (value == from.Muted) return to.Muted;
        if (value == from.Teal) return to.Teal;
        if (value == from.Rule) return to.Rule;
        if (value == from.AccentText) return to.AccentText;
        if (value == from.TealHover) return to.TealHover;
        if (value == from.ButtonHover) return to.ButtonHover;
        if (value == from.ButtonDown) return to.ButtonDown;
        return value;
    }

    void ApplyTheme() {
        var previous = palette;
        palette = lightTheme ? Palette.Light() : Palette.Dark();
        ApplyTheme(this, previous, palette);
        themeButton.Text = lightTheme ? L("Tema escuro", "Dark theme") : L("Tema claro", "Light theme");
        try {
            var titleMode = lightTheme ? 0 : 1;
            DwmSetWindowAttribute(Handle, 20, ref titleMode, sizeof(int));
            DwmSetWindowAttribute(Handle, 19, ref titleMode, sizeof(int));
        } catch { }
        RefreshButtons();
        Invalidate(true);
    }

    void ApplyTheme(Control control, Palette from, Palette to) {
        if (control.BackColor != Color.Transparent) control.BackColor = Map(control.BackColor, from, to);
        control.ForeColor = Map(control.ForeColor, from, to);
        var scroll = control as ScrollView;
        if (scroll != null) scroll.LightTheme = lightTheme;
        var button = control as Button;
        if (button != null) {
            button.FlatAppearance.BorderColor = Map(button.FlatAppearance.BorderColor, from, to);
            button.FlatAppearance.MouseOverBackColor = Map(button.FlatAppearance.MouseOverBackColor, from, to);
            button.FlatAppearance.MouseDownBackColor = Map(button.FlatAppearance.MouseDownBackColor, from, to);
            var dark = button as DarkButton;
            if (dark != null) dark.DisabledText = to.Muted;
        }
        if (control is TextBox || control is ListBox || control is ComboBox || control is NumericUpDown) ThemeLate(control);
        foreach (Control child in control.Controls) ApplyTheme(child, from, to);
    }

    protected override void OnShown(EventArgs e) {
        base.OnShown(e);
        var work = Screen.FromControl(this).WorkingArea;
        var max = new Size(Math.Max(320, work.Width - 24), Math.Max(240, work.Height - 24));
        if (Width > max.Width || Height > max.Height) {
            MinimumSize = new Size(Math.Min(MinimumSize.Width, max.Width), Math.Min(MinimumSize.Height, max.Height));
            Size = new Size(Math.Min(Width, max.Width), Math.Min(Height, max.Height));
            CenterToScreen();
        }
        try {
            var titleMode = lightTheme ? 0 : 1;
            DwmSetWindowAttribute(Handle, 20, ref titleMode, sizeof(int));
            DwmSetWindowAttribute(Handle, 19, ref titleMode, sizeof(int));
        } catch { }
        foreach (var field in new Control[] { mode, name, domain, folder, quota, port, mailPort, details, publications }) StyleField(field);
    }

    protected override void OnHandleCreated(EventArgs e) {
        base.OnHandleCreated(e);
        try {
            var dark = lightTheme ? 0 : 1;
            DwmSetWindowAttribute(Handle, 20, ref dark, sizeof(int));
            DwmSetWindowAttribute(Handle, 19, ref dark, sizeof(int));
        } catch { }
    }

    public NodeWindow(bool autoStart, System.Threading.EventWaitHandle showRequest, string payloadDirectory=null, string settingsFile=null) {
        home = payloadDirectory ?? AppDomain.CurrentDomain.BaseDirectory;
        settings = settingsFile ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CellCloudNode", "desktop.json");
        try {
            using (var key = Registry.CurrentUser.OpenSubKey(@"Software\CellCloudNode"))
                lightTheme = key != null && string.Equals(Convert.ToString(key.GetValue("Theme")), "light", StringComparison.OrdinalIgnoreCase);
        } catch { }
        if (lightTheme) palette = Palette.Light();
        Text = "CellCloud Node · Testnet-10";
        ClientSize = new Size(1180, 700);
        MinimumSize = new Size(1000, 620);
        AutoScaleMode = AutoScaleMode.Dpi;
        BackColor = Canvas;
        ForeColor = Ink;
        Font = new Font("Segoe UI", 11);
        StartPosition = FormStartPosition.CenterScreen;
        using (var stream = typeof(NodeWindow).Assembly.GetManifestResourceStream("CellCloud.NodeIcon.png")) {
            if (stream != null) using(var original = Image.FromStream(stream)) brandImage = new Bitmap(original);
        }
        brandIcon = CreateBrandIcon(brandImage);
        Icon = brandIcon ?? SystemIcons.Application;
        var frame = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, BackColor = Canvas };
        frame.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 196));
        frame.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        frame.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 282));
        Controls.Add(frame);
        var main = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = Canvas, Padding = new Padding(16) };
        main.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        main.RowStyles.Add(new RowStyle(SizeType.Absolute, 84));
        main.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        frame.Controls.Add(main, 1, 0);
        var header = BuildHeader();
        main.Controls.Add(header, 0, 0);
        var cards = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 1, BackColor = Canvas, Padding = new Padding(0, 10, 0, 18), RowCount = 0 };
        cards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        var host = new Panel { BackColor = Canvas };
        host.Controls.Add(cards);
        cards.SizeChanged += (s, e) => { host.Height = cards.Height; };
        var scroll = new ScrollView(host) { Dock = DockStyle.Fill, BackColor = Canvas };
        main.Controls.Add(scroll, 0, 1);
        TableLayoutPanel startContent;
        var startCard = MakeCard(L("Começar", "Get started"), L("Três passos para ligar o nó", "Three steps to start the node"), out startContent, true);
        AddCard(cards, startCard);
        mode.Items.AddRange(new object[] { L("Privado neste computador", "Private on this computer"), L("Público da comunidade", "Public community node") });
        mode.FlatStyle = FlatStyle.Flat;
        mode.SelectedIndex = 0;
        mode.Visible = false;

        Full(startContent, Heading(L("1. ESCOLHE O MODO", "1. CHOOSE A MODE")));
        var choices = new TableLayoutPanel { AutoSize = true, Dock = DockStyle.Top, ColumnCount = 2, RowCount = 1, BackColor = Surface, Margin = new Padding(0, 4, 0, 6) };
        choices.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        choices.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        privateChoice.Text = L("Privado\nSó neste computador", "Private\nThis computer only");
        publicChoice.Text = L("Público\nPara a comunidade", "Public\nFor the community");
        foreach (var choice in new[] { privateChoice, publicChoice }) {
            StyleButton(choice, false);
            choice.AutoSize = false;
            choice.Height = 68;
            choice.Dock = DockStyle.Fill;
            choice.TextAlign = ContentAlignment.MiddleLeft;
            choice.Font = new Font("Segoe UI", 10.5f, FontStyle.Bold);
            choice.UseCompatibleTextRendering = true;
            choice.Margin = choice == privateChoice ? new Padding(0, 0, 8, 0) : new Padding(8, 0, 0, 0);
        }
        privateChoice.Click += (s, e) => mode.SelectedIndex = 0;
        publicChoice.Click += (s, e) => mode.SelectedIndex = 1;
        choices.Controls.Add(privateChoice, 0, 0);
        choices.Controls.Add(publicChoice, 1, 0);
        Full(startContent, choices);
        Full(startContent, new Label {
            Text = L("Privado: só neste PC, sem domínio. Público: aceita deploys, com domínio e WSS.", "Private: this PC only, no hostname. Public: accepts deployments, with a hostname and WSS."),
            AutoSize = true, ForeColor = Muted, MaximumSize = new Size(820, 0), Margin = new Padding(0, 0, 0, 10)
        });

        publicFields = new TableLayoutPanel { AutoSize = true, Dock = DockStyle.Top, ColumnCount = 2, BackColor = Surface, Margin = new Padding(0, 0, 0, 8) };
        publicFields.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 180));
        publicFields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        Row(publicFields, L("Nome público", "Public name"), name);
        Row(publicFields, L("Domínio público", "Public hostname"), domain);
        Full(publicFields, new Label {
            Text = L("Só o domínio. Ex.: kaspanode.duckdns.org. A app acrescenta wss:// e /peer.",
                "Hostname only. E.g. kaspanode.duckdns.org. The app adds wss:// and /peer."),
            AutoSize = true, ForeColor = Muted, MaximumSize = new Size(780, 0), Margin = new Padding(0, 2, 0, 8)
        });
        uploads.Text = L("Aceitar uploads da comunidade por carteira", "Accept wallet-authorized community uploads");
        uploads.ForeColor = Ink; uploads.BackColor = Surface; uploads.FlatStyle = FlatStyle.Flat;
        Full(publicFields, uploads);
        Full(startContent, publicFields);

        Full(startContent, Heading(L("2. PASTA E ESPAÇO", "2. FOLDER AND SPACE")));
        folder.Text = Path.Combine(Path.GetDirectoryName(settings), "data");
        var browse = new DarkButton { Text = L("Escolher…", "Browse…"), Dock = DockStyle.Right };
        StyleButton(browse, false);
        browse.Click += (s, e) => { using(var dialog = new FolderBrowserDialog()) if(dialog.ShowDialog(this) == DialogResult.OK) folder.Text = dialog.SelectedPath; };
        var folderRow = new Panel { Height = 34, Margin = new Padding(0, 2, 0, 2) };
        folder.Dock = DockStyle.Fill;
        folderRow.Controls.Add(folder);
        folderRow.Controls.Add(browse);
        Row(startContent, L("Pasta de dados", "Data folder"), folderRow);
        Row(startContent, L("Espaço máximo (GiB)", "Storage limit (GiB)"), quota);

        Full(startContent, Heading(L("3. LIGAR", "3. START")));
        var actions = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = new Padding(0, 8, 0, 0) };
        foreach(var button in new[] { start, stop, check, register }) { StyleButton(button, button == start); actions.Controls.Add(button); }
        start.Text = L("Iniciar nó", "Start node"); stop.Text = L("Parar", "Stop");
        check.Text = L("Verificar ligação", "Check connection"); register.Text = L("Abrir registo público", "Open public registration");
        Full(startContent, actions);
        status.ForeColor = Muted;
        status.MaximumSize = new Size(820, 0);
        status.Margin = new Padding(0, 12, 0, 8);
        Full(startContent, status);
        details.Height = 74;
        Full(startContent, details);
        publicHint.Text = L("Nó público: Iniciar → Verificar ligação → Abrir registo público. Mantém a issue aberta; a app descobre o nó em cerca de 2 minutos.",
            "Public node: Start → Check connection → Open public registration. Keep the issue open; the app discovers the node in about 2 minutes.");
        publicHint.ForeColor = Muted;
        publicHint.Margin = new Padding(0, 0, 0, 8);
        Full(startContent, publicHint);
        var utilities = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = new Padding(0, 8, 0, 0) };
        var logs = new DarkButton { Text = L("Pasta do nó", "Node folder") };
        logs.Click += (s, e) => { if (Directory.Exists(folder.Text)) Open(folder.Text); };
        moveToTray.Text = L("Minimizar junto ao relógio", "Minimize to tray");
        foreach(var button in new[] { logs, moveToTray }) { StyleButton(button, false); utilities.Controls.Add(button); }
        Full(startContent, utilities);

        TableLayoutPanel advancedContent;
        var advancedCard = MakeCard(L("Avançado", "Advanced"), L("Portas, k@sMail e arranque automático", "Ports, k@sMail and autostart"), out advancedContent, false);
        AddCard(cards, advancedCard);
        Row(advancedContent, L("Porta local", "Local port"), port);
        mailEnabled.Text = L("Aceitar k@sMail (opcional)", "Accept k@sMail (optional)");
        mailEnabled.ForeColor = Ink; mailEnabled.BackColor = Surface; mailEnabled.FlatStyle = FlatStyle.Flat;
        Full(advancedContent, mailEnabled);
        Row(advancedContent, L("Porta local do correio", "Local mail port"), mailPort);
        startup.Text = L("Iniciar ao entrar no Windows", "Start when I sign into Windows");
        startup.ForeColor = Ink; startup.BackColor = Surface; startup.FlatStyle = FlatStyle.Flat;
        Full(advancedContent, startup);
        checkMail.Text = L("Verificar k@sMail", "Check k@sMail");
        registerMail.Text = L("Abrir registo de correio", "Open mail registration");
        foreach (var button in new[] { checkMail, registerMail }) { StyleButton(button, false); mailActions.Controls.Add(button); }
        mailHint.Text = L("Para mudar o k@sMail, para o nó primeiro. Iniciar → Verificar k@sMail → Abrir registo de correio. O registo só abre depois da verificação passar.",
            "Stop the node to change k@sMail. Start → Check k@sMail → Open mail registration. Registration opens only after the check succeeds.");
        mailHint.ForeColor = Muted;
        controlBody = advancedContent;

        TableLayoutPanel publicationsContent;
        var publicationsCard = MakeCard(L("Publicações", "Publications"), L("Listar e remover publicações deste nó", "List and remove publications from this node"), out publicationsContent, false);
        AddCard(cards, publicationsCard);
        publicationsHint.MaximumSize = new Size(820, 0);
        publicationsHint.ForeColor = Muted;
        publicationsHint.Text = L("Para listar ou remover, para o nó primeiro. A remoção não apaga cópias noutros nós, backups ou na Vitrine.", "Stop the node first to list or remove. Removal does not delete copies on other nodes, backups or the Showcase.");
        Full(publicationsContent, publicationsHint);
        var publicationsPanel = new Panel { Height = 160, Dock = DockStyle.Fill, BackColor = Input, Padding = new Padding(1) };
        publicationsPanel.Controls.Add(publications);
        Full(publicationsContent, publicationsPanel);
        var publicationActions = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 6, 0, 0) };
        refreshPublications.Text = L("Atualizar lista", "Refresh list");
        removePublication.Text = L("Remover publicação", "Remove publication");
        StyleButton(refreshPublications, false); StyleButton(removePublication, false);
        publicationActions.Controls.Add(refreshPublications); publicationActions.Controls.Add(removePublication);
        Full(publicationsContent, publicationActions);
        foreach(var field in new Control[] { mode, name, domain, folder, quota, port, mailPort, details, publications }) StyleField(field);
        scroll.WireWheel();
        frame.Controls.Add(BuildSidebar(scroll, startCard, publicationsCard, advancedCard), 0, 0);

        frame.Controls.Add(BuildHelpSidebar(), 2, 0);
        status.Text = L("Nó parado.", "Node stopped.");
        LoadSettings();
        using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run")) startup.Checked = key != null && key.GetValue("CellCloudNode") != null;
        startup.CheckedChanged += (s, e) => {
            using (var key = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run")) {
                if (startup.Checked) key.SetValue("CellCloudNode", Quote(Application.ExecutablePath) + " --start");
                else key.DeleteValue("CellCloudNode", false);
            }
        };
        mode.SelectedIndexChanged += (s, e) => RefreshButtons();
        port.ValueChanged += (s, e) => { if (mailPort.Value == port.Value) mailPort.Value = port.Value >= 65535 ? port.Value - 1 : port.Value + 1; };
        mailEnabled.CheckedChanged += (s, e) => RefreshButtons();
        start.Click += async (s, e) => await Run(StartNode);
        stop.Click += async (s, e) => await Run(StopNode);
        check.Click += async (s, e) => await Run(CheckNode);
        register.Click += (s, e) => Register();
        checkMail.Click += async (s,e) => await Run(CheckMailNode);
        registerMail.Click += (s,e) => RegisterMailNode();
        themeButton.Click += (s,e) => {
            lightTheme = !lightTheme;
            try {
                using (var key = Registry.CurrentUser.CreateSubKey(@"Software\CellCloudNode")) key.SetValue("Theme", lightTheme ? "light" : "dark");
            } catch { }
            ApplyTheme();
        };
        moveToTray.Click += (s,e) => HideInTray();
        refreshPublications.Click += async (s,e) => await Run(LoadPublications);
        removePublication.Click += async (s,e) => await Run(RemovePublication);
        publications.SelectedIndexChanged += (s,e) => RefreshButtons();
        SetUpTray();
        if(showRequest!=null){
            showTimer.Tick += (s,e) => { if(showRequest.WaitOne(0)) RestoreFromTray(); };
            showTimer.Start();
        }
        RefreshButtons();
        foreach (var field in new Control[] { mode, name, domain, folder, quota, port, mailPort, details, publications }) StyleField(field);
        themeTimer.Tick += (s, e) => {
            themeTimer.Stop(); themeTimer.Dispose();
            foreach (var field in new Control[] { mode, name, domain, folder, quota, port, mailPort, details, publications }) StyleField(field);
        };
        themeTimer.Start();
        ApplyTheme();
        if (autoStart) Shown += async (s, e) => { await Run(StartNode); if(node!=null) HideInTray(); };
    }

    static Icon CreateBrandIcon(Image image) {
        if (image == null) return null;
        using (var bitmap = new Bitmap(image, new Size(32, 32))) {
            var handle = bitmap.GetHicon();
            try { using(var icon = System.Drawing.Icon.FromHandle(handle)) return (Icon)icon.Clone(); }
            finally { DestroyIcon(handle); }
        }
    }

    void StyleField(Control field) {
        if (field is TextBox) ((TextBox)field).BorderStyle = BorderStyle.FixedSingle;
        if (field is NumericUpDown) ((NumericUpDown)field).BorderStyle = BorderStyle.FixedSingle;
        if (field is ComboBox) ((ComboBox)field).FlatStyle = FlatStyle.Flat;
        if (field is ListBox) ((ListBox)field).BorderStyle = BorderStyle.FixedSingle;
        field.BackColor = Input;
        field.ForeColor = Ink;
        field.Font = new Font("Segoe UI", 10.5f);
        if (field is TextBox || field is NumericUpDown) field.MinimumSize = new Size(0, 30);
        if (field is ComboBox || field is NumericUpDown) ThemeLate(field);
    }

    Label Heading(string text) {
        return new Label { Text = text, AutoSize = true, Font = new Font("Consolas", 9, FontStyle.Bold), ForeColor = Teal, Margin = new Padding(0, 20, 0, 6) };
    }

    void AddCard(TableLayoutPanel panel, Control card) {
        int row = panel.RowCount++;
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        panel.Controls.Add(card, 0, row);
    }

    void FitBody(TableLayoutPanel body) {
        if (!body.Visible) return;
        int bottom = body.Padding.Top;
        foreach (Control child in body.Controls) if (child.Visible) bottom = Math.Max(bottom, child.Bottom + child.Margin.Bottom);
        int desired = bottom + body.Padding.Bottom;
        if (desired <= body.Padding.Vertical) return;
        if (body.AutoSize) body.AutoSize = false;
        if (body.Height != desired) body.Height = desired;
    }

    TableLayoutPanel MakeCard(string title, string subtitle, out TableLayoutPanel content, bool expanded) {
        var body = new TableLayoutPanel {
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2, BackColor = Surface, Padding = new Padding(24, 12, 24, 20), Visible = expanded, Width = 600
        };
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 200));
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        var card = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 1, BackColor = Surface, Margin = new Padding(0, 0, 0, 14) };
        card.Dock = DockStyle.Top;
        card.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        var header = new DarkButton {
            Text = (expanded ? "▾  " : "▸  ") + title, TextAlign = ContentAlignment.MiddleLeft,
            FlatStyle = FlatStyle.Flat, BackColor = Surface, ForeColor = Ink,
            Font = new Font(Font.FontFamily, 11, FontStyle.Bold), Height = 46, Dock = DockStyle.Top,
            Padding = new Padding(4, 0, 0, 0), Margin = Padding.Empty
        };
        header.FlatAppearance.BorderSize = 0;
        header.FlatAppearance.MouseOverBackColor = ButtonSurface;
        header.FlatAppearance.MouseDownBackColor = Input;
        header.Click += (s, e) => {
            body.Visible = !body.Visible;
            header.Text = (body.Visible ? "▾  " : "▸  ") + title;
            body.PerformLayout();
            FitBody(body);
            card.PerformLayout();
            if (card.Parent != null) card.Parent.PerformLayout();
        };
        card.Controls.Add(header);
        card.Controls.Add(new Label { Text = subtitle, AutoSize = true, ForeColor = Muted, Margin = new Padding(24, 0, 24, 8) });
        card.Controls.Add(body);
        body.Layout += (s, e) => FitBody(body);
        card.Paint += (s, e) => { using (var pen = new Pen(Rule)) e.Graphics.DrawRectangle(pen, 0, 0, card.Width - 1, card.Height - 1); };
        content = body;
        return card;
    }

    Control BuildSidebar(ScrollView scroll, Control settings, Control publications, Control control) {
        var side = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, BackColor = GuideSurface, Padding = new Padding(18) };
        side.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        side.RowStyles.Add(new RowStyle(SizeType.Absolute, 132));
        side.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        side.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
        var brand = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, Dock = DockStyle.Top, Margin = Padding.Empty };
        if (brandImage != null) brand.Controls.Add(new PictureBox { Image = brandImage, SizeMode = PictureBoxSizeMode.Zoom, Size = new Size(46, 46), Margin = new Padding(0, 0, 0, 8) });
        brand.Controls.Add(new Label { Text = "CellCloud", ForeColor = Ink, AutoSize = true, Font = new Font(Font.FontFamily, 17, FontStyle.Bold), Margin = Padding.Empty });
        brand.Controls.Add(new Label { Text = "Testnet-10", ForeColor = Teal, AutoSize = true, Font = new Font("Consolas", 9, FontStyle.Bold), Margin = new Padding(1, 2, 0, 0) });
        side.Controls.Add(brand, 0, 0);
        var nav = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, Dock = DockStyle.Top, Margin = new Padding(0, 18, 0, 0) };
        nav.Controls.Add(NavButton(L("Visão geral", "Overview"), () => scroll.ScrollTo(0)));
        nav.Controls.Add(NavButton(L("Começar", "Get started"), () => scroll.ScrollTo(settings.Top - 8)));
        nav.Controls.Add(NavButton(L("Avançado", "Advanced"), () => scroll.ScrollTo(control.Top - 8)));
        nav.Controls.Add(NavButton(L("Publicações", "Publications"), () => scroll.ScrollTo(publications.Top - 8)));
        side.Controls.Add(nav, 0, 1);
        var foot = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, Dock = DockStyle.Bottom, Margin = Padding.Empty };
        foot.Controls.Add(new Label { Text = "v0.2.0", ForeColor = Muted, AutoSize = true, Font = new Font("Consolas", 8.5f, FontStyle.Bold), Margin = new Padding(0, 14, 0, 0) });
        foot.Controls.Add(new Label { Text = "Testnet-10", ForeColor = Muted, AutoSize = true, Font = new Font("Consolas", 8.5f, FontStyle.Bold), Margin = new Padding(0, 2, 0, 0) });
        side.Controls.Add(foot, 0, 2);
        return side;
    }

    Button NavButton(string text, Action action) {
        var button = new DarkButton {
            Text = text, AutoSize = false, Width = 158, Height = 36, TextAlign = ContentAlignment.MiddleLeft,
            FlatStyle = FlatStyle.Flat, BackColor = GuideSurface, ForeColor = Muted,
            Font = new Font("Segoe UI", 9.5f), Padding = new Padding(10, 0, 0, 0), Margin = new Padding(0, 2, 0, 2)
        };
        button.FlatAppearance.BorderSize = 0;
        button.FlatAppearance.MouseOverBackColor = ButtonSurface;
        button.FlatAppearance.MouseDownBackColor = Surface;
        button.Click += (s, e) => action();
        return button;
    }

    Control HelpAccordion(string title, string body, bool expanded) {
        var item = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 1, BackColor = GuideSurface, Margin = new Padding(0, 0, 0, 1) };
        item.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        var head = new DarkButton {
            Text = (expanded ? "▾  " : "▸  ") + title, TextAlign = ContentAlignment.MiddleLeft, FlatStyle = FlatStyle.Flat,
            BackColor = GuideSurface, ForeColor = Ink, Font = new Font(Font.FontFamily, 9.5f, FontStyle.Bold),
            Height = 34, Dock = DockStyle.Top, Padding = new Padding(2, 0, 0, 0), Margin = Padding.Empty
        };
        head.FlatAppearance.BorderSize = 0;
        head.FlatAppearance.MouseOverBackColor = ButtonSurface;
        head.FlatAppearance.MouseDownBackColor = Input;
        var text = new Label { Text = body, AutoSize = true, ForeColor = Muted, MaximumSize = new Size(236, 0), Margin = new Padding(26, 0, 4, 9), Visible = expanded };
        head.Click += (s, e) => {
            text.Visible = !text.Visible;
            head.Text = (text.Visible ? "▾  " : "▸  ") + title;
            item.PerformLayout();
        };
        item.Controls.Add(head);
        item.Controls.Add(text);
        return item;
    }

    Control BuildHelpSidebar() {
        var content = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 1, BackColor = GuideSurface, Padding = new Padding(18, 16, 4, 24) };
        content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        var side = new ScrollView(content) { Dock = DockStyle.Fill, BackColor = GuideSurface };
        content.Width = 268;
        side.Resize += (s, e) => { content.Width = Math.Max(220, side.ClientSize.Width - 22); };
        content.Controls.Add(new Label { Text = L("Como funciona", "How it works"), AutoSize = true, Font = new Font(Font.FontFamily, 16, FontStyle.Bold), ForeColor = Ink, Margin = new Padding(0, 0, 0, 2) });
        content.Controls.Add(new Label { Text = L("Do zero ao primeiro deploy.", "From zero to the first deploy."), AutoSize = true, ForeColor = Muted, Margin = new Padding(0, 0, 0, 12) });
        var actions = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, Dock = DockStyle.Top, Margin = new Padding(0, 0, 0, 10) };
        var guide = new DarkButton { Text = L("Guia passo a passo", "Step-by-step guide"), Width = 242, Height = 36 };
        StyleButton(guide, true);
        guide.Click += (s, e) => ShowWalkthrough();
        var website = new DarkButton { Text = L("Abrir página Nós ↗", "Open Nodes page ↗"), Width = 242, Height = 36 };
        StyleButton(website, false);
        website.Click += (s, e) => Open(Guide);
        actions.Controls.Add(guide); actions.Controls.Add(website);
        content.Controls.Add(actions);
        content.Controls.Add(HelpAccordion(L("1. O que é um nó", "1. What a node is"),
            L("Um nó guarda células de 128 KiB, confirma o tamanho e o SHA-256, responde a leituras e pode replicar para peers. Precisa de disco, rede e um processo sempre ligado.", "A node stores 128 KiB cells, checks size and SHA-256, answers reads and can replicate to peers. It needs disk, network and a process that stays online."), true));
        content.Controls.Add(HelpAccordion(L("2. Público ou privado", "2. Public or private"),
            L("Privado guarda só neste PC e não precisa de domínio. Público precisa de um domínio, WSS válido e portas 80/443 encaminhadas; é o modo que a app usa para deploys da comunidade.", "Private stores only on this PC and needs no hostname. Public needs a hostname, valid WSS and forwarded ports 80/443; it is the mode the app uses for community deployments."), false));
        content.Controls.Add(HelpAccordion(L("3. Instalar", "3. Install"),
            L("Usa o instalador Windows x64. Escolhe uma pasta de dados própria, uma quota e mantém a identidade. Não copies a pasta de outro nó.", "Use the Windows x64 installer. Choose a dedicated data folder, a quota and keep the identity. Do not copy another node’s folder."), false));
        content.Controls.Add(HelpAccordion(L("4. Configurar", "4. Configure"),
            L("No modo público preenche nome e domínio. A porta local do nó não deve coincidir com a do k@sMail. Ativa uploads por carteira apenas se quiseres receber deploys.", "In public mode set the name and hostname. The local node port must differ from k@sMail. Enable wallet uploads only if you want deployments."), false));
        content.Controls.Add(HelpAccordion(L("5. Ligar e verificar", "5. Start and check"),
            L("Clica Iniciar, depois Verificar ligação. Confirma o Node ID com quem te deu o endereço. Para um nó público, abre o domínio por dados móveis antes de o registares.", "Click Start, then Check connection. Confirm the Node ID with whoever gave you the address. For a public node, open the hostname over mobile data before registering it."), false));
        content.Controls.Add(HelpAccordion(L("6. Publicar", "6. Publish"),
            L("Na app, liga uma carteira Testnet-10, escolhe o ficheiro e revê o pagamento. O deploy só conta depois de 10 confirmações. A pool recebe 90%; a plataforma 10%.", "In the app, connect a Testnet-10 wallet, choose the file and review the payment. A deployment counts after 10 confirmations. The pool receives 90%; the platform 10%."), false));
        content.Controls.Add(HelpAccordion(L("7. Receber recompensas", "7. Receive rewards"),
            L("Assina um endereço de payout com payout.mjs e entrega o JSON público. As rondas usam provas PoR, uma política publicada e um pagamento manual. O relatório confirma o valor, o endereço e que o pagamento saiu da pool. Não há rendimento garantido.", "Sign a payout address with payout.mjs and submit the public JSON. Rounds use PoR proofs, a published policy and a manual payment. The report checks the amount, the address and that the payment came from the pool. There is no guaranteed income."), false));
        content.Controls.Add(HelpAccordion(L("8. Segurança", "8. Safety"),
            L("Nunca envies seed ou chave privada. Guarda o token de upload em privado. A mainnet está desativada; este piloto é só Testnet-10.", "Never send a seed or private key. Keep the upload token private. Mainnet is disabled; this pilot is Testnet-10 only."), false));
        side.WireWheel();
        return side;
    }

    Control BuildHeader() {
        var header = new TableLayoutPanel {
            Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 12), Padding = new Padding(4, 4, 4, 4),
            ColumnCount = 3, RowCount = 1, BackColor = Canvas
        };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        header.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var identity = new FlowLayoutPanel { AutoSize = true, WrapContents = false, FlowDirection = FlowDirection.TopDown, Anchor = AnchorStyles.Left };
        identity.Controls.Add(new Label { Text = L("Nó de armazenamento", "Storage node"), ForeColor = Ink, AutoSize = true, Font = new Font(Font.FontFamily, 18, FontStyle.Bold), Margin = Padding.Empty });
        identity.Controls.Add(new Label { Text = L("Configuração, estado e publicações", "Settings, status and publications"), ForeColor = Muted, AutoSize = true, Font = new Font("Consolas", 9, FontStyle.Bold), Margin = new Padding(1, 2, 0, 0) });
        header.Controls.Add(identity, 0, 0);
        connectionBadge.AutoSize = true;
        connectionBadge.Padding = new Padding(10, 5, 10, 5);
        connectionBadge.Anchor = AnchorStyles.Right;
        header.Controls.Add(connectionBadge, 1, 0);
        themeButton.Text = lightTheme ? L("Tema escuro", "Dark theme") : L("Tema claro", "Light theme");
        StyleButton(themeButton, false);
        themeButton.Font = new Font("Segoe UI", 9);
        themeButton.Anchor = AnchorStyles.Right;
        themeButton.Margin = new Padding(10, 0, 0, 0);
        header.Controls.Add(themeButton, 2, 0);
        return header;
    }

    Control BuildSideGuide() {
        var area = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, BackColor = GuideSurface, Padding = new Padding(14), Margin = Padding.Empty };
        area.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        area.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        area.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        area.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        area.RowStyles.Add(new RowStyle(SizeType.Absolute, 39));
        area.Controls.Add(new Label { Text = L("Como funciona", "How it works"), AutoSize = true, Font = new Font(Font.FontFamily, 14, FontStyle.Bold), Margin = new Padding(0, 0, 0, 8) }, 0, 0);
        var tabs = new TabControl { Dock = DockStyle.Fill, Margin = Padding.Empty, AccessibleName = L("Idioma da ajuda", "Help language") };
        tabs.TabPages.Add(SideGuidePage(true));
        tabs.TabPages.Add(SideGuidePage(false));
        tabs.SelectedIndex = pt ? 0 : 1;
        area.Controls.Add(tabs, 0, 1);
        var guide = new DarkButton { Text = L("Guia passo a passo", "Step-by-step guide"), Dock = DockStyle.Fill, Margin = new Padding(0, 7, 0, 0) };
        StyleButton(guide, true);
        guide.Click += (s,e) => ShowWalkthrough();
        area.Controls.Add(guide, 0, 2);
        var website = new DarkButton { Text = L("Abrir página Nós ↗", "Open Nodes page ↗"), Dock = DockStyle.Fill, Margin = new Padding(0, 5, 0, 0) };
        StyleButton(website, false);
        website.Click += (s,e) => Open(Guide);
        area.Controls.Add(website, 0, 3);
        return area;
    }

    TabPage SideGuidePage(bool portuguese) {
        var panel = new TabPage(portuguese ? "Português" : "English") { AutoScroll = true, BackColor = Surface };
        var content = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 1, Padding = new Padding(10, 10, 6, 4) };
        content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        panel.Controls.Add(content);
        var items = portuguese ? new[,] {
            {"Escolher o modo", "Um nó privado guarda ficheiros neste PC. Um nó público partilha espaço com a comunidade."},
            {"Ligar e verificar", "Para um nó público, configura o domínio e as portas 80 e 443. Verifica a ligação antes de registar."},
            {"Receber deploys", "Ativa os uploads por carteira. As células são repartidas automaticamente se houver dois nós compatíveis ou mais."},
            {"Deixar o nó ligado", "Fecha a janela e usa o ícone junto ao relógio para voltar a abrir, parar ou sair."}
        } : new[,] {
            {"Choose a mode", "A private node stores files on this PC. A public node shares storage with the community."},
            {"Start and check", "For a public node, set up your hostname and ports 80 and 443. Check the connection before registering."},
            {"Accept deployments", "Enable wallet-authorized uploads. CellCloud distributes cells when at least two compatible nodes are available."},
            {"Keep the node running", "Close the window and use the icon by the clock to reopen, stop or exit."}
        };
        for(var index = 0; index < items.GetLength(0); index++) {
            content.Controls.Add(new Label { Text = items[index,0], AutoSize = true, Font = new Font(Font.FontFamily, 10, FontStyle.Bold), ForeColor = Teal, Margin = new Padding(0, 2, 0, 4) });
            content.Controls.Add(new Label { Text = items[index,1], AutoSize = true, MaximumSize = new Size(238,0), ForeColor = Muted, Margin = new Padding(0, 0, 0, 10) });
        }
        return panel;
    }

    void StyleButton(Button button, bool primary) {
        button.AutoSize = true;
        button.MinimumSize = new Size(0, 38);
        button.Padding = new Padding(12, 5, 12, 5);
        button.FlatStyle = FlatStyle.Flat;
        button.UseVisualStyleBackColor = false;
        button.Font = new Font("Segoe UI Semibold", 10);
        button.BackColor = primary ? Teal : ButtonSurface;
        button.ForeColor = primary ? AccentText : Ink;
        button.FlatAppearance.BorderColor = primary ? Teal : Rule;
        button.FlatAppearance.MouseOverBackColor = primary ? palette.TealHover : palette.ButtonHover;
        button.FlatAppearance.MouseDownBackColor = primary ? Color.FromArgb(95, 179, 167) : palette.ButtonDown;
    }

    void SetUpTray() {
        tray.Icon = Icon;
        tray.ContextMenuStrip = trayMenu;
        tray.Visible = true;
        trayMenu.Items.Add(L("Abrir CellCloud Node", "Open CellCloud Node"), null, (s,e)=>RestoreFromTray());
        trayMenu.Items.Add(new ToolStripSeparator());
        trayStop.Text = L("Parar nó", "Stop node");
        trayStop.Click += async (s,e)=>await Run(StopNode);
        trayMenu.Items.Add(trayStop);
        trayExit.Text = L("Parar e sair", "Stop and exit");
        trayExit.Click += async (s,e)=>await ExitFromTray();
        trayMenu.Items.Add(trayExit);
        tray.DoubleClick += (s,e)=>RestoreFromTray();
        Resize += (s,e)=>{ if(WindowState==FormWindowState.Minimized) HideInTray(); };
    }

    void HideInTray() {
        Hide();
    }

    void RestoreFromTray() {
        Show();
        if(WindowState==FormWindowState.Minimized)WindowState=FormWindowState.Normal;
        Activate();
    }

    async Task ExitFromTray() {
        if(working)return;
        if(node!=null)await Run(StopNode);
        if(node!=null){RestoreFromTray();return;}
        closing=true;
        Close();
    }

    protected override void OnFormClosing(FormClosingEventArgs args) {
        if(!closing&&args.CloseReason==CloseReason.UserClosing&&(node!=null||working)){
            args.Cancel=true;
            HideInTray();
        }
        base.OnFormClosing(args);
    }

    protected override void OnFormClosed(FormClosedEventArgs args) {
        showTimer.Dispose();
        themeTimer.Dispose();
        tray.Visible=false;
        tray.Dispose();
        trayMenu.Dispose();
        if(node!=null)try{node.StandardInput.Close();}catch(InvalidOperationException){}
        Cleanup();
        if(brandIcon!=null)brandIcon.Dispose();
        if(brandImage!=null)brandImage.Dispose();
        base.OnFormClosed(args);
    }

    void PostNodeEvent(Action action) {
        if(!IsHandleCreated||IsDisposed||Disposing)return;
        try{BeginInvoke(action);}catch(InvalidOperationException){}
    }

    void Full(TableLayoutPanel panel, Control control) {
        int row = panel.RowCount++;
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        panel.Controls.Add(control, 0, row);
        panel.SetColumnSpan(control, 2);
        if (control is TextBox) control.Dock = DockStyle.Fill;
    }

    void Row(TableLayoutPanel panel, string label, Control field) {
        int row = panel.RowCount++;
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        panel.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left, Font = new Font("Segoe UI", 10.5f) }, 0, row);
        field.Dock = DockStyle.Fill;
        panel.Controls.Add(field, 1, row);
    }

    static void Open(string target) { Process.Start(new ProcessStartInfo(target) { UseShellExecute = true }); }
    static string Quote(string value) { return "\"" + value + "\""; }
    static string NormalizeHostname(string value) {
        var host = (value ?? "").Trim().ToLowerInvariant();
        var scheme = host.IndexOf("://", StringComparison.Ordinal);
        if (scheme >= 0) host = host.Substring(scheme + 3);
        var cut = host.IndexOfAny(new[] {'/', '?', '#'});
        if (cut >= 0) host = host.Substring(0, cut);
        return host.TrimEnd('.');
    }

    void ShowWalkthrough() {
        using (var dialog = new Form { Text = L("Guia do operador · Testnet-10", "Operator guide · Testnet-10"),
            StartPosition = FormStartPosition.CenterParent, ClientSize = new Size(700,380), MinimumSize = new Size(620,360), Font = Font,
            BackColor = Canvas, ForeColor = Ink }) {
            var tabs = new TabControl { Dock = DockStyle.Fill, BackColor = Canvas, ForeColor = Ink, DrawMode = TabDrawMode.OwnerDrawFixed, ItemSize = new Size(150, 30) };
            tabs.DrawItem += (s, e) => {
                var page = tabs.TabPages[e.Index];
                var rect = tabs.GetTabRect(e.Index);
                using (var back = new SolidBrush(e.Index == tabs.SelectedIndex ? Surface : Canvas)) e.Graphics.FillRectangle(back, rect);
                using (var text = new SolidBrush(e.Index == tabs.SelectedIndex ? Teal : Muted)) e.Graphics.DrawString(page.Text, Font, text, rect.X + 10, rect.Y + 7);
            };
            dialog.Controls.Add(tabs);
            GuidePage(tabs, L("Novo nó público", "New public node"), L(
                "1. Aponta o domínio para o teu IP público. Encaminha TCP 80 e 443 para o PC. Com dois routers, encaminha do primeiro para o IP WAN do segundo e do segundo para o PC. A porta 8080 fica local.\r\n\r\n" +
                "2. Escolhe Público da comunidade. Preenche nome, domínio e espaço. Marca Aceitar uploads da comunidade por carteira se quiseres receber deploys.\r\n\r\n" +
                "3. Usa Iniciar → Verificar ligação. Abre o domínio com dados móveis. Um 404 na raiz é normal se o HTTPS funcionar sem aviso. Em CGNAT, confirma com a operadora se a linha pode receber ligações públicas.\r\n\r\n" +
                "4. Usa Abrir registo público, submete o perfil público no GitHub e confirma o estado na página Nós. Mantém o programa ligado.",
                "1. Point the hostname at your public IP. Forward TCP 80 and 443 to the PC. With two routers, forward to the second router’s WAN IP first, then to the PC. Port 8080 stays local.\r\n\r\n" +
                "2. Choose Public community node. Set the name, hostname and storage limit. Enable wallet-authorized community uploads if you want to accept deployments.\r\n\r\n" +
                "3. Use Start → Check connection. Open the hostname over mobile data. A 404 at the root is expected if HTTPS works without a warning. If your line uses CGNAT, ask your ISP about public connections.\r\n\r\n" +
                "4. Use Open public registration, submit the public profile on GitHub and check the Nodes page. Keep the program running."), Guide);
            GuidePage(tabs, L("Já tenho um nó", "Existing node"), L(
                "1. No nó que já tens, usa Verificar ligação. Se o serviço corre no terminal, usa doctor com o ficheiro de configuração que ele já usa. Confirma a Testnet-10, o endereço WSS e o Node ID.\r\n\r\n" +
                "2. Se já registaste o nó, consulta o seu estado na página Nós, em Disponibilidade da rede. Para o primeiro registo, abre Ligar um nó público → Já tenho um nó e usa os dados públicos atuais.\r\n\r\n" +
                "3. Se quiseres aceitar deploys, ativa os uploads por carteira na configuração do teu nó e reinicia o serviço. Conserva a pasta de dados e a identidade. Uma instalação por terminal pode continuar a ser gerida por terminal.",
                "1. Use Check connection on the node you already run. If it runs in a terminal, use doctor with your service’s existing config file. Confirm Testnet-10, the WSS address and Node ID.\r\n\r\n" +
                "2. If your node is already registered, check it under Network availability. If this is the first registration, open Connect a public node → I already run a node and enter its current public details.\r\n\r\n" +
                "3. To accept deployments, enable wallet-authorized uploads in your node’s settings and restart the service. Keep the data folder and identity. A CLI installation can still be managed from the terminal."), Guide);
            GuidePage(tabs, L("Privado", "Private"), L(
                "1. Escolhe Privado neste computador. Define a pasta e o espaço.\r\n\r\n2. Usa Iniciar → Verificar ligação. Na app local, liga a carteira Testnet-10 e abre Nós → O meu nó privado. Confirma o endereço e o Node ID.\r\n\r\n3. Para autorizar uploads, abre Pasta do nó e procura private-testnet/storage/testnet-10/upload-token.private.json. Usa o token apenas na app local. Este modo funciona neste computador sem registo público.\r\n\r\nPara correr os dois modos em simultâneo, usa o programa para o nó público e o terminal para o privado. Usa pastas, Node IDs e portas diferentes.",
                "1. Choose Private on this computer. Set the folder and storage limit.\r\n\r\n2. Use Start → Check connection. In the local app, connect your Testnet-10 wallet and open Nodes → My private node. Verify the address and Node ID.\r\n\r\n3. To authorize uploads, open Node folder and find private-testnet/storage/testnet-10/upload-token.private.json. Use the token only in the local app. This mode works on this computer without public registration.\r\n\r\nTo run both modes at once, use the program for the public node and a terminal for the private node. Use separate folders, Node IDs and ports."), Guide);
            GuidePage(tabs, "k@sMail", L(
                "1. Com o nó parado, marca Aceitar k@sMail. A porta local do correio tem de ser diferente da dos ficheiros.\r\n\r\n2. Usa Iniciar → Verificar k@sMail. O programa verifica automaticamente a ligação ao endereço atual da app.\r\n\r\n3. Usa Abrir registo de correio e submete apenas o perfil público no GitHub. Aguarda a aprovação da identidade no piloto.",
                "1. With the node stopped, select Accept k@sMail. The local mail port must differ from the file port.\r\n\r\n2. Select Start → Check k@sMail. The program checks the connection to the current app address automatically.\r\n\r\n3. Choose Open mail registration and submit only the public profile on GitHub. Wait for identity approval in the pilot."), Guide);
            dialog.ShowDialog(this);
        }
    }

    void GuidePage(TabControl tabs, string title, string copy, string link) {
        var page = new TabPage(title) { Padding = new Padding(12), BackColor = Surface, ForeColor = Ink };
        var text = new TextBox { Text = copy, Multiline = true, ReadOnly = true, Dock = DockStyle.Fill, ScrollBars = ScrollBars.Vertical, BackColor = Input, ForeColor = Ink, BorderStyle = BorderStyle.FixedSingle };
        var more = new LinkLabel { Text = L("Abrir página Nós", "Open the Nodes page"), Dock = DockStyle.Bottom, Height = 24, LinkColor = Teal, ActiveLinkColor = Teal, VisitedLinkColor = Teal };
        more.LinkClicked += (s, e) => Open(link);
        page.Controls.Add(text);
        page.Controls.Add(more);
        tabs.TabPages.Add(page);
    }

    void LoadSettings() {
        if (!File.Exists(settings)) return;
        try {
            var values = json.Deserialize<Dictionary<string, object>>(File.ReadAllText(settings));
            mode.SelectedIndex = (bool)values["isPublic"] ? 1 : 0;
            name.Text = (string)values["name"]; domain.Text = NormalizeHostname((string)values["hostname"]);
            folder.Text = (string)values["folder"]; quota.Value = Convert.ToDecimal(values["quotaGiB"]);
            port.Value = Convert.ToDecimal(values["port"]); uploads.Checked = (bool)values["uploads"];
            if (values.ContainsKey("mailEnabled")) mailEnabled.Checked = (bool)values["mailEnabled"];
            if (values.ContainsKey("mailPort")) mailPort.Value = Convert.ToDecimal(values["mailPort"]);
        } catch { status.Text = L("Confirma os dados da configuração.", "Review your configuration."); }
    }

    async Task LoadPublications() {
        payload = json.Serialize(NodeSettings());
        var result = await Request("list-publications");
        publications.Items.Clear();
        object raw;
        if (result.TryGetValue("publications", out raw)) {
            var rows = raw as object[];
            if (rows == null) {
                var list = raw as System.Collections.ArrayList;
                if (list != null) rows = list.ToArray();
            }
            if (rows != null) foreach (var row in rows) {
                var item = row as Dictionary<string, object>;
                if (item == null) continue;
                object idValue;
                if (!item.TryGetValue("id", out idValue)) continue;
                var id = Convert.ToString(idValue);
                if (string.IsNullOrEmpty(id)) continue;
                object nameValue, stateValue, sizeValue, rootValue;
                var publicationName = item.TryGetValue("name", out nameValue) ? Convert.ToString(nameValue) : "";
                var state = item.TryGetValue("state", out stateValue) ? Convert.ToString(stateValue) : "";
                var size = item.TryGetValue("sizeBytes", out sizeValue) ? Convert.ToInt64(sizeValue) : 0;
                var root = item.TryGetValue("root", out rootValue) ? Convert.ToString(rootValue) : "";
                var label = publicationName + " · " + state + " · " + (size / 1048576.0).ToString("0.00") + " MiB";
                if (!string.IsNullOrEmpty(root) && root != id) label += " · " + L("raiz ", "root ") + (root.Length >= 8 ? root.Substring(0, 8) : root);
                publications.Items.Add(new PublicationItem { Id = id, Label = label });
            }
        }
        status.Text = L("Lista atualizada.", "List refreshed.");
        RefreshButtons();
    }

    async Task RemovePublication() {
        var item = publications.SelectedItem as PublicationItem;
        if (item == null) return;
        if (MessageBox.Show(this, L("Remover esta publicação e as suas revisões deste nó? O conteúdo não é apagado noutros nós, backups ou na Vitrine.", "Remove this publication and its revisions from this node? Content is not deleted on other nodes, backups or the Showcase."), Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        var request = NodeSettings();
        request["manifestId"] = item.Id;
        payload = json.Serialize(request);
        var result = await Request("remove-publication", payload);
        object value;
        var removed = result.TryGetValue("removed", out value) && Convert.ToBoolean(value);
        status.Text = removed ? L("Publicação removida.", "Publication removed.") : L("A publicação já estava removida.", "The publication was already removed.");
        await LoadPublications();
    }

    void SyncMailActions() {
        bool show = mode.SelectedIndex == 1 && mailEnabled.Checked;
        if (show && mailActions.Parent == null) { Full(controlBody, mailActions); Full(controlBody, mailHint); FitBody(controlBody); }
        if (!show && mailActions.Parent != null) {
            controlBody.Controls.Remove(mailActions);
            controlBody.Controls.Remove(mailHint);
            controlBody.PerformLayout();
            var card = controlBody.Parent;
            if (card != null) {
                card.PerformLayout();
                if (card.Parent != null) card.Parent.PerformLayout();
            }
        }
    }

    void RefreshModeButtons() {
        bool isPublic = mode.SelectedIndex == 1;
        var selected = isPublic ? publicChoice : privateChoice;
        foreach (var choice in new[] { privateChoice, publicChoice }) {
            bool on = choice == selected;
            choice.BackColor = on ? Teal : ButtonSurface;
            choice.ForeColor = on ? AccentText : Ink;
            choice.FlatAppearance.BorderColor = on ? Teal : Rule;
            choice.FlatAppearance.MouseOverBackColor = on ? palette.TealHover : palette.ButtonHover;
        }
        if (publicFields != null) publicFields.Visible = isPublic;
        if (publicHint != null) publicHint.Visible = isPublic;
    }

    void RefreshButtons() {
        RefreshModeButtons();
        bool idle = !working && node == null;
        foreach (var control in new Control[] { mode, folder.Parent, quota, port }) control.Enabled = idle;
        foreach (var control in new Control[] { name, domain, uploads }) control.Enabled = idle && mode.SelectedIndex == 1;
        start.Enabled = idle; stop.Enabled = check.Enabled = !working && node != null;
        register.Enabled = !working && node != null && publicProfile != null;
        mailEnabled.Enabled = idle && mode.SelectedIndex == 1;
        mailPort.Enabled = mailEnabled.Enabled && mailEnabled.Checked;
        SyncMailActions();
        publications.Enabled = idle;
        refreshPublications.Enabled = idle;
        removePublication.Enabled = idle && publications.SelectedItem != null;
        checkMail.Enabled = !working && node != null;
        registerMail.Enabled = !working && node != null && mailProfile != null;
        trayStop.Enabled = !working && node != null;
        trayExit.Enabled = !working;
        var state = working ? L("A processar", "Working") : node == null ? L("Nó parado", "Node stopped") : L("Em execução", "Running");
        connectionBadge.Text = state;
        connectionBadge.BackColor = !working && node != null ? Teal : ButtonSurface;
        connectionBadge.ForeColor = !working && node != null ? AccentText : Muted;
        tray.Text = "CellCloud Node · " + state;
    }

    async Task Run(Func<Task> action) {
        if(working)return;
        working = true;
        RefreshButtons();
        try { await action(); }
        catch (Exception error) { status.Text = L("Não foi possível concluir. Consulta os detalhes.", "Could not finish. Check the details."); details.Text = error.Message; }
        finally {
            if (node != null && node.HasExited) Cleanup();
            working = false;
            RefreshButtons();
        }
    }

    Process Helper(string command) {
        return Process.Start(new ProcessStartInfo(Path.Combine(home,"runtime","node.exe"), Quote(Path.Combine(home,"app","windows","operator.mjs")) + " " + command) {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true,
            RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8
        });
    }

    void Send(Process process, string request) {
        var bytes = Encoding.UTF8.GetBytes(request + "\n");
        process.StandardInput.BaseStream.Write(bytes,0,bytes.Length);
        process.StandardInput.BaseStream.Flush();
    }

    async Task<Dictionary<string, object>> Request(string command, string request = null) {
        using (var process = Helper(command)) {
            var output = process.StandardOutput.ReadToEndAsync();
            var errors = process.StandardError.ReadToEndAsync();
            Send(process, request ?? payload);
            process.StandardInput.Close();
            await Task.WhenAll(output,errors);
            process.WaitForExit();
            if (process.ExitCode != 0) throw new InvalidOperationException(errors.Result);
            return json.Deserialize<Dictionary<string, object>>(output.Result);
        }
    }

    void NormalizeMailPort() {
        if (mailPort.Value == port.Value) mailPort.Value = port.Value >= 65535 ? port.Value - 1 : port.Value + 1;
    }

    Dictionary<string, object> NodeSettings() {
        NormalizeMailPort();
        var hostname = NormalizeHostname(domain.Text);
        domain.Text = hostname;
        return new Dictionary<string, object> {
            {"isPublic", mode.SelectedIndex == 1}, {"name", name.Text.Trim()}, {"hostname", hostname},
            {"folder", folder.Text.Trim()}, {"quotaGiB", (int)quota.Value}, {"port", (int)port.Value}, {"uploads", uploads.Checked},
            {"mailEnabled", mode.SelectedIndex == 1 && mailEnabled.Checked}, {"mailPort", (int)mailPort.Value}
        };
    }

    async Task StartNode() {
        bool isPublic = mode.SelectedIndex == 1;
        payload = json.Serialize(NodeSettings());
        var prepared = await Request("prepare");
        Directory.CreateDirectory(Path.GetDirectoryName(settings));
        File.WriteAllText(settings,payload);
        status.Text = L("A iniciar…", "Starting…");
        details.Text = "";
        var child = Helper("start");
        node = child;
        child.OutputDataReceived += (s,e) => {
            if (e.Data != null && e.Data.Contains("\"event\":\"listening\"")) PostNodeEvent(() => {
                if (node == child && !working) status.Text = L("Nó a funcionar localmente. Próximo passo: Verificar ligação.", "Node running locally. Next: Check connection.");
            });
        };
        child.ErrorDataReceived += (s,e) => {
            if (e.Data != null) PostNodeEvent(() => { if (node == child) details.AppendText(e.Data + Environment.NewLine); });
        };
        child.Exited += (s,e) => PostNodeEvent(() => {
            if (node != child || working) return;
            Cleanup();
            status.Text = L("Nó parado. Consulta os detalhes se o arranque falhou.", "Node stopped. Check the details if startup failed.");
            RefreshButtons();
        });
        child.EnableRaisingEvents = true;
        child.BeginOutputReadLine();
        child.BeginErrorReadLine();
        Exception failure = null;
        try {
            Send(child, payload);
            if (isPublic) {
                string state = (string)prepared["state"];
                var info = new ProcessStartInfo(Path.Combine(home,"runtime","caddy.exe"), "run --adapter caddyfile --config " + Quote(Path.Combine(state,"Caddyfile"))) {
                    UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true
                };
                info.EnvironmentVariables["XDG_DATA_HOME"] = Path.Combine(state,"tls");
                info.EnvironmentVariables["XDG_CONFIG_HOME"] = Path.Combine(state,"proxy-config");
                proxy = Process.Start(info);
                proxy.ErrorDataReceived += (s,e) => {
                    if (e.Data != null && e.Data.Contains("\"level\":\"error\"")) PostNodeEvent(() => { if (node == child) details.AppendText(e.Data + Environment.NewLine); });
                };
                proxy.BeginErrorReadLine();
            }
            if (child.HasExited) throw new InvalidOperationException(L("O nó terminou durante o arranque.", "The node exited during startup."));
            status.Text = L("A iniciar. Usa Verificar ligação para confirmar.", "Starting. Use Check connection to confirm.");
        } catch (Exception error) { failure = error; }
        if (failure != null) {
            await StopNode();
            throw new InvalidOperationException(failure.Message, failure);
        }
    }

    async Task StopNode() {
        if (node != null && !node.HasExited) {
            var child = node;
            child.StandardInput.Close();
            if (!await Task.Run(() => child.WaitForExit(15000))) throw new InvalidOperationException(L("O nó ainda está a terminar. Tenta novamente.", "The node is still stopping. Try again."));
        }
        Cleanup();
        status.Text = L("Nó parado.", "Node stopped.");
    }

    void Cleanup() {
        publicProfile = null;
        mailProfile = null;
        if (proxy != null) {
            try { if (!proxy.HasExited) proxy.Kill(); } catch (InvalidOperationException) { }
            proxy.Dispose();
            proxy = null;
        }
        if (node != null) { node.Dispose(); node = null; }
    }

    async Task CheckNode() {
        publicProfile = null;
        var report = await Request("diagnose");
        var profile = (Dictionary<string, object>)report["profile"];
        details.Text = (string)profile["url"] + Environment.NewLine + "Node ID: " + (string)profile["nodeId"];
        if (mode.SelectedIndex == 0) {
            status.Text = L("Nó privado ligado e identidade verificada. Usa este endereço na app local.", "Private node connected and identity verified. Use this address in the local app.");
        } else if ((bool)report["publicReachable"]) {
            status.Text = L("WSS público verificado. Próximo passo: Abrir registo público e manter a issue aberta.", "Public WSS verified. Next: Open public registration and keep the issue open.");
            publicProfile = json.Serialize(profile);
        } else {
            status.Text = L("Nó ligado neste PC. WSS ainda inacessível daqui. Confirma DNS, certificado, portas e router.", "Node running on this PC. WSS is not yet reachable from here. Check DNS, certificate, ports and router.");
        }
    }

    void Register() {
        if (MessageBox.Show(this, L("O GitHub vai receber apenas o perfil público. Já confirmaste a ligação noutra rede?", "Only the public profile will be sent to GitHub. Did you verify the connection from another network?"),
            Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        var title = "[Testnet node] " + name.Text.Trim();
        var body = "CellCloud Testnet-10 node candidate\n\nPublic profile\n\n```json\n" + publicProfile + "\n```\n";
        Open(Repository + "/issues/new?title=" + Uri.EscapeDataString(title) + "&body=" + Uri.EscapeDataString(body));
        status.Text = L("Página de registo aberta. Submete a issue e mantém-na aberta; a app descobre o nó em cerca de 2 minutos.",
            "Registration page opened. Submit the issue and keep it open; the app discovers the node in about 2 minutes.");
    }

    async Task CheckMailNode() {
        mailProfile = null;
        var result = await Request("check-mail");
        if ((bool)result["publicReachable"]) {
            var profile = (Dictionary<string, object>)result["profile"];
            mailProfile = json.Serialize(profile);
            status.Text = L("Correio HTTPS verificado. Próximo passo: Abrir registo de correio e manter a issue aberta.", "Mail HTTPS verified. Next: Open mail registration and keep the issue open.");
            details.Text = (string)profile["url"] + Environment.NewLine + "Mail ID: " + (string)profile["id"];
        } else {
            status.Text = (bool)result["localReady"] ?
                L("Correio ligado no PC. A verificação HTTPS ainda não passou.", "Mail is running on this PC. The HTTPS check has not passed yet.") :
                L("O correio ainda não respondeu na porta local. Confirma a porta e volta a verificar.", "Mail has not responded on its local port. Check the port and retry.");
        }
    }

    void RegisterMailNode() {
        if (mailProfile == null) return;
        var title = "[Testnet mail] " + name.Text.Trim();
        var body = "k@sMail Testnet-10 public profile\n\n```json\n" + mailProfile + "\n```\n";
        Open(Repository + "/issues/new?title=" + Uri.EscapeDataString(title) + "&body=" + Uri.EscapeDataString(body));
        status.Text = L("Página de registo de correio aberta. Submete a issue e mantém-na aberta.",
            "Mail registration page opened. Submit the issue and keep it open.");
    }

    sealed class PublicationItem {
        public string Id;
        public string Label;
        public override string ToString() { return Label; }
    }
}
