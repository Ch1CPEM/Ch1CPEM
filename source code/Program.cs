using System;
using System.IO;
using System.Windows.Forms;
using System.Drawing;
using System.Collections.Generic;
using System.Media;
using System.Threading;
using System.Runtime.InteropServices;
//hey there! welcome to the source code section
//good luck understanding :)

class Ch1CPEM : Form
{
    private byte[] memory = new byte[65536];
    private byte[] V = new byte[16];
	private byte[] rplFlags = new byte[16];
	private byte[] audioPattern = new byte[16];
	private byte activePlane = 1;
    private ushort I = 0;
    private ushort pc = 0x200;
    private Stack<ushort> stack = new Stack<ushort>();
    private byte delayTimer = 0;
    private byte soundTimer = 0;
    private bool soundEnabled = true;
	private int soundFrequency = 440;
    private byte[] gfx = new byte[128 * 64];
    private Color[] pixelColors = new Color[128 * 64];
	private bool hiRes = false;
	private bool vipQuirks = false;
    private bool pixelGrid = false;
    private bool antiFlicker = false;
	private byte[] prevGfx = new byte[128 * 64];
	private byte[] holdTime = new byte[128 * 64];
    private bool isRecording = false;
    private FileStream aviStream;
    private BinaryWriter aviWriter;
    private List<int> aviOffsets = new List<int>();
    private int aviW, aviH, aviSkip = 0;
    private double aviAudioPhase = 0;
	private int aviGrace = 0;
    private string configPath = Path.Combine(AppContext.BaseDirectory, "ch1cpem.cfg");
    private byte[] keys = new byte[16];
	private int waitingKey = -1;
    private Random rand = new Random();
    private string currentRomPath = "";
    private int cpuCyclesPerTick = 14;
    private MenuStrip mainMenu;
    private System.Windows.Forms.Timer clockTimer;
    private ContextMenuStrip contextMenu;
    private System.Windows.Forms.Timer soundTimerControl;
    private bool isSoundPlaying = false;
    private int soundDuration = 0;
    private int frameSkip = 0;
    private int frameCounter = 0;
	private System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew();
	private double acc = 0;
    private bool isFullscreen = false;
    private FormBorderStyle oldBorderStyle;
    private Size oldSize;
    private Point oldLocation;
	private void SaveConfig()
    {
        try
        {
            File.WriteAllLines(configPath, new[]
            {
                $"pixelGrid={(pixelGrid ? 1 : 0)}",
                $"colorTheme={colorTheme}",
                $"customColor={((SolidBrush)customBrush).Color.ToArgb()}",
                $"pixelSize={pixelSize}"
            });
        }
        catch { }
    }

    private void LoadConfig()
    {
        try
        {
            if (!File.Exists(configPath)) return;
            foreach (string line in File.ReadAllLines(configPath))
            {
                string[] parts = line.Split('=');
                if (parts.Length != 2) continue;
                if (parts[0] == "pixelGrid") pixelGrid = parts[1] == "1";
                else if (parts[0] == "colorTheme" && int.TryParse(parts[1], out int t) && t >= 0 && t < themes.Length) colorTheme = t;
                else if (parts[0] == "customColor" && int.TryParse(parts[1], out int argb))
                {
                    customBrush = new SolidBrush(Color.FromArgb(argb));
                    themes[themes.Length - 1][1] = customBrush;
                }
                else if (parts[0] == "pixelSize" && int.TryParse(parts[1], out int s) && s >= 4 && s <= 30) pixelSize = s;
            }
        }
        catch { }
    }


    private byte[] fontset = new byte[]
    {
        0xF0, 0x90, 0x90, 0x90, 0xF0,
        0x20, 0x60, 0x20, 0x20, 0x70,
        0xF0, 0x10, 0xF0, 0x80, 0xF0,
        0xF0, 0x10, 0xF0, 0x10, 0xF0,
        0x90, 0x90, 0xF0, 0x10, 0x10,
        0xF0, 0x80, 0xF0, 0x10, 0xF0,
        0xF0, 0x80, 0xF0, 0x90, 0xF0,
        0xF0, 0x10, 0x20, 0x40, 0x40,
        0xF0, 0x90, 0xF0, 0x90, 0xF0,
        0xF0, 0x90, 0xF0, 0x90, 0x90,
        0xF0, 0x90, 0xF0, 0x90, 0x90,
        0xE0, 0x90, 0xE0, 0x90, 0xE0,
        0xF0, 0x80, 0x80, 0x80, 0xF0,
        0xE0, 0x90, 0x90, 0x90, 0xE0,
        0xF0, 0x80, 0xF0, 0x80, 0xF0,
        0xF0, 0x80, 0xF0, 0x80, 0x80 
    };
	private byte[] bigFontset = new byte[]
    {
        0x3C,0x7E,0xE7,0xC3,0xC3,0xC3,0xC3,0xE7,0x7E,0x3C, 0x18,0x38,0x58,0x18,0x18,0x18,0x18,0x18,0x18,0x3C,
        0x3E,0x7F,0xC3,0x06,0x0C,0x18,0x30,0x60,0xFF,0xFF, 0x3C,0x7E,0xC3,0x03,0x0E,0x0E,0x03,0xC3,0x7E,0x3C,
        0x06,0x0E,0x1E,0x36,0x66,0xC6,0xFF,0xFF,0x06,0x06, 0xFF,0xFF,0xC0,0xC0,0xFC,0xFE,0x03,0xC3,0x7E,0x3C,
        0x3E,0x7C,0xC0,0xC0,0xFC,0xFE,0xC3,0xC3,0x7E,0x3C, 0xFF,0xFF,0x03,0x06,0x0C,0x18,0x30,0x60,0x60,0x60,
        0x3C,0x7E,0xC3,0xC3,0x7E,0x7E,0xC3,0xC3,0x7E,0x3C, 0x3C,0x7E,0xC3,0xC3,0x7F,0x3F,0x03,0x03,0x3E,0x7C,
        0x18,0x3C,0x66,0xC3,0xC3,0xFF,0xFF,0xC3,0xC3,0xC3, 0xFC,0xFE,0xC3,0xC3,0xFC,0xFE,0xC3,0xC3,0xFE,0xFC,
        0x3C,0x7E,0xC3,0xC0,0xC0,0xC0,0xC0,0xC3,0x7E,0x3C, 0xFC,0xFE,0xC3,0xC3,0xC3,0xC3,0xC3,0xC3,0xFE,0xFC,
        0xFF,0xFF,0xC0,0xC0,0xFC,0xFC,0xC0,0xC0,0xFF,0xFF, 0xFF,0xFF,0xC0,0xC0,0xFC,0xFC,0xC0,0xC0,0xC0,0xC0
    };

    public Ch1CPEM()
    {
		LoadConfig();
		this.Text = "Ch1CPEM - A Chip-8 Emulator";
		this.ClientSize = new Size(64 * pixelSize, 32 * pixelSize + 24);
		this.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        this.StartPosition = FormStartPosition.CenterScreen;
        this.BackColor = Color.Black;
        this.FormBorderStyle = FormBorderStyle.FixedSingle;
        this.MaximizeBox = false;
		this.AllowDrop = true;
		this.DragEnter += (s, e) =>
		{
			if (e.Data != null && e.Data.GetDataPresent(DataFormats.FileDrop))
				e.Effect = DragDropEffects.Copy;
		};
		this.DragDrop += (s, e) =>
		{
			if (e.Data?.GetData(DataFormats.FileDrop) is string[] files && files.Length > 0)
				LoadRomFile(files[0]);
		};
        
        this.KeyPreview = true;
        this.SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.DoubleBuffer, true);

        this.KeyDown += new KeyEventHandler(OnKeyDown);
        this.KeyUp += new KeyEventHandler(OnKeyUp);

        for (int i = 0; i < pixelColors.Length; i++)
            pixelColors[i] = Color.Black;

        mainMenu = new MenuStrip();
        
        ToolStripMenuItem fileMenu = new ToolStripMenuItem("&File");
        ToolStripMenuItem openItem = new ToolStripMenuItem("&Open ROM...", null, new EventHandler(LoadRom));
        ToolStripMenuItem recentItem = new ToolStripMenuItem("&Recent ROMs");
        ToolStripMenuItem resetItem = new ToolStripMenuItem("&Reset ROM (F5)", null, (s, e) => ResetCurrentRom());
        ToolStripMenuItem exitItem = new ToolStripMenuItem("&Exit", null, (s, e) => this.Close());
        fileMenu.DropDownItems.Add(openItem);
        fileMenu.DropDownItems.Add(recentItem);
        fileMenu.DropDownItems.Add(new ToolStripSeparator());
        fileMenu.DropDownItems.Add(resetItem);
        fileMenu.DropDownItems.Add(new ToolStripSeparator());
        fileMenu.DropDownItems.Add(exitItem);
		ToolStripMenuItem assocItem = new ToolStripMenuItem("&Associate .ch8, .sc8 and .xo8 Files", null, (s, e) => RegisterFileAssociation());
        fileMenu.DropDownItems.Add(assocItem);
        fileMenu.DropDownItems.Add(new ToolStripSeparator());
        mainMenu.Items.Add(fileMenu);
        ToolStripMenuItem emulationMenu = new ToolStripMenuItem("&Emulation");
        ToolStripMenuItem pauseItem = new ToolStripMenuItem("&Pause (P)", null, (s, e) => TogglePause());
        ToolStripMenuItem speedDownItem = new ToolStripMenuItem("Speed - (F2)", null, (s, e) => { if (cpuCyclesPerTick > 1) cpuCyclesPerTick--; UpdateTitleSpeed(); });
        ToolStripMenuItem speedUpItem = new ToolStripMenuItem("Speed + (F3)", null, (s, e) => { cpuCyclesPerTick++; UpdateTitleSpeed(); });
        ToolStripMenuItem soundItem = new ToolStripMenuItem("&Sound", null, (s, e) => ToggleSound());
        ToolStripMenuItem quirksItem = new ToolStripMenuItem("&COSMAC VIP Quirks (1977)", null, (s, e) =>
        {
            vipQuirks = !vipQuirks;
            ResetCurrentRom();
        });
		quirksItem.CheckOnClick = true;
		emulationMenu.DropDownItems.Add(quirksItem);
        soundItem.Checked = true;
        soundItem.CheckOnClick = true;
        emulationMenu.DropDownItems.Add(pauseItem);
        emulationMenu.DropDownItems.Add(new ToolStripSeparator());
        emulationMenu.DropDownItems.Add(speedDownItem);
        emulationMenu.DropDownItems.Add(speedUpItem);
        emulationMenu.DropDownItems.Add(new ToolStripSeparator());
        emulationMenu.DropDownItems.Add(soundItem);

        ToolStripMenuItem frameSkipMenu = new ToolStripMenuItem("&Frame Skip");
        for (int i = 0; i <= 9; i++)
        {
            int skip = i;
            ToolStripMenuItem item = new ToolStripMenuItem(i == 0 ? "0 (Off)" : i.ToString(), null, (s, e) => SetFrameSkip(skip));
            if (i == 0) item.Checked = true;
            frameSkipMenu.DropDownItems.Add(item);
        }
        emulationMenu.DropDownItems.Add(new ToolStripSeparator());
        emulationMenu.DropDownItems.Add(frameSkipMenu);
        mainMenu.Items.Add(emulationMenu);
        if (File.Exists(configPath))
            pixelGrid = File.ReadAllText(configPath).Contains("pixelGrid=1");

        ToolStripMenuItem separatePixelsItem = new ToolStripMenuItem("&Separate Pixels", null, (s, e) =>
        {
            pixelGrid = !pixelGrid;
            SaveConfig();
            this.Invalidate();
        });
        separatePixelsItem.CheckOnClick = true;
        separatePixelsItem.Checked = pixelGrid;
        emulationMenu.DropDownItems.Add(new ToolStripSeparator());
        emulationMenu.DropDownItems.Add(separatePixelsItem);
		ToolStripMenuItem antiFlickerItem = new ToolStripMenuItem("&Anti-Flicker", null, (s, e) =>
        {
            antiFlicker = !antiFlicker;
            Array.Clear(prevGfx, 0, prevGfx.Length);
            this.Invalidate();
        });
        antiFlickerItem.CheckOnClick = true;
        emulationMenu.DropDownItems.Add(antiFlickerItem);
        ToolStripMenuItem displayMenu = new ToolStripMenuItem("&Display");
                ToolStripMenuItem colorThemeMenu = new ToolStripMenuItem("&Color Theme");
        string[] themeNames = { "Classic White", "Phosphor Green", "Amber CRT", "Game Boy DMG", "Game Boy Pocket", "Virtual Boy", "Custom Color..." };
        for (int i = 0; i < themeNames.Length; i++)
        {
            int idx = i;
            colorThemeMenu.DropDownItems.Add(themeNames[i], null, (s, e) =>
            {
                if (idx == themeNames.Length - 1)
                {
                    using var dlg = new ColorDialog();
                    if (dlg.ShowDialog() != DialogResult.OK) return;
                    customBrush = new SolidBrush(dlg.Color);
                    themes[idx][1] = customBrush;
                }
                colorTheme = idx;
                SaveConfig();
                this.Invalidate();
            });
        }

        colorThemeMenu.Checked = false;
        colorThemeMenu.CheckOnClick = true;
        ToolStripMenuItem pixelSizeItem = new ToolStripMenuItem("&Pixel Size");
        ToolStripMenuItem fullscreenItem = new ToolStripMenuItem("&Fullscreen (Alt+Enter)", null, (s, e) => ToggleFullscreen());
        
        int[] sizes = { 6, 8, 10, 12, 15 };
        foreach (int size in sizes)
        {
            ToolStripMenuItem sizeOption = new ToolStripMenuItem($"{size}px", null, (s, e) => SetPixelSize(size));
            pixelSizeItem.DropDownItems.Add(sizeOption);
        }
        
        displayMenu.DropDownItems.Add(colorThemeMenu);
        displayMenu.DropDownItems.Add(pixelSizeItem);
        displayMenu.DropDownItems.Add(new ToolStripSeparator());
        displayMenu.DropDownItems.Add(fullscreenItem);
        mainMenu.Items.Add(displayMenu);
        ToolStripMenuItem helpMenu = new ToolStripMenuItem("&Help");
        ToolStripMenuItem aboutItem = new ToolStripMenuItem("&About", null, (s, e) => ShowAbout());
        ToolStripMenuItem keyMapItem = new ToolStripMenuItem("&Key Mapping", null, (s, e) => ShowKeyMapping());
        helpMenu.DropDownItems.Add(aboutItem);
        helpMenu.DropDownItems.Add(keyMapItem);
        mainMenu.Items.Add(helpMenu);
        this.Controls.Add(mainMenu);
        this.FormClosing += (s, e) => { if (isRecording) ToggleRecording(); };
        StartAudioStream();
        this.MainMenuStrip = mainMenu;
        contextMenu = new ContextMenuStrip();
        contextMenu.Items.Add("Open ROM...", null, (s, e) => LoadRom(s, e));
        contextMenu.Items.Add("Reset", null, (s, e) => ResetCurrentRom());
        contextMenu.Items.Add(new ToolStripSeparator());
        contextMenu.Items.Add("Pause", null, (s, e) => TogglePause());
        contextMenu.Items.Add("Sound", null, (s, e) => ToggleSound());
        contextMenu.Items.Add(new ToolStripSeparator());
        contextMenu.Items.Add("Fullscreen", null, (s, e) => ToggleFullscreen());
        this.ContextMenuStrip = contextMenu;
		        mainMenu.MenuActivate += (s, e) =>
        {
            isAutoPaused = true;
            StopSound();
        };
        mainMenu.MenuDeactivate += (s, e) =>
        {
            isAutoPaused = false;
        };


        Buffer.BlockCopy(fontset, 0, memory, 0, fontset.Length);
        Buffer.BlockCopy(bigFontset, 0, memory, 0x50, bigFontset.Length);
        clockTimer = new System.Windows.Forms.Timer();
        clockTimer.Interval = 1;
        clockTimer.Tick += CpuTick;
		Application.Idle += (s, e) =>
      {
          while (AppStillIdle)
          {
              CpuTick(s, e);
              System.Threading.Thread.Sleep(1);
          }
      };
        soundTimerControl = new System.Windows.Forms.Timer();
        soundTimerControl.Interval = 50;
        soundTimerControl.Tick += (s, e) => 
        {
            if (soundDuration > 0)
                soundDuration--;
            else if (isSoundPlaying)
                StopSound();
        };
        soundTimerControl.Start();
        LoadSplashScreen();
    }

    private void LoadSplashScreen()
    {
        byte[] angryBoy = new byte[]
        {
            0x00,0xE0,0x60,0x04,0xF0,0x18,0x60,0x10,0x61,0x00,0xA2,0x68,0xD0,0x1B,0x60,0x10,
            0x61,0x0B,0xA2,0x73,0xD0,0x1B,0x60,0x10,0x61,0x16,0xA2,0x7E,0xD0,0x1A,0x60,0x18,
            0x61,0x00,0xA2,0x88,0xD0,0x1B,0x60,0x18,0x61,0x0B,0xA2,0x93,0xD0,0x1B,0x60,0x18,
            0x61,0x16,0xA2,0x9E,0xD0,0x1A,0x60,0x20,0x61,0x00,0xA2,0xA8,0xD0,0x1B,0x60,0x20,
            0x61,0x0B,0xA2,0xB3,0xD0,0x1B,0x60,0x20,0x61,0x16,0xA2,0xBE,0xD0,0x1A,0x60,0x28,
            0x61,0x00,0xA2,0xC8,0xD0,0x1B,0x60,0x28,0x61,0x0B,0xA2,0xD3,0xD0,0x1B,0x60,0x28,
            0x61,0x16,0xA2,0xDE,0xD0,0x1A,0x12,0x66,0x00,0x00,0x00,0x00,0x01,0x07,0x0E,0x18,
            0x10,0x20,0x20,0x20,0x20,0x20,0x40,0x40,0x40,0x40,0x40,0x40,0x40,0x40,0x40,0x20,
            0x20,0x20,0x10,0x18,0x0E,0x07,0x03,0x00,0x00,0x41,0x23,0x1B,0xFF,0xFB,0x08,0x10,
            0x10,0x00,0x30,0x78,0x48,0x00,0x00,0x02,0x03,0x01,0x00,0x00,0x66,0xFF,0x99,0x00,
            0x00,0x10,0x10,0x08,0x08,0xFB,0xFF,0x00,0x00,0x80,0xC0,0xC0,0xFF,0xDF,0x10,0x08,
            0x08,0x00,0x0C,0x1E,0x12,0x00,0x00,0x40,0xC0,0x80,0x00,0x00,0x66,0xFF,0x99,0x00,
            0x00,0x08,0x08,0x10,0x10,0xDF,0xFF,0x00,0x00,0x00,0x00,0x00,0x80,0xE0,0x70,0x18,
            0x08,0x04,0x04,0x04,0x04,0x04,0x02,0x02,0x02,0x02,0x02,0x02,0x02,0x02,0x02,0x04,
            0x04,0x04,0x08,0x18,0x70,0xE0,0xC0,0x00
        };
        Buffer.BlockCopy(angryBoy, 0, memory, 0x200, angryBoy.Length);
        soundFrequency = 28160;
        audioPattern = new byte[] { 0xFF, 0xFF, 0xFF, 0xFF, 0, 0, 0, 0, 0xFF, 0xFF, 0xFF, 0xFF, 0, 0, 0, 0 };
    }

    private bool isPaused = false;
	private bool isAutoPaused = false;
	
	[StructLayout(LayoutKind.Sequential)] struct NativeMessage { public IntPtr h; public uint m; public IntPtr w, l; public uint t; public Point p; }
	[DllImport("user32.dll")] static extern bool PeekMessage(out NativeMessage m, IntPtr h, uint a, uint b, uint c);
	bool AppStillIdle => !PeekMessage(out _, IntPtr.Zero, 0, 0, 0);

    private void TogglePause()
    {
        isPaused = !isPaused;
		if (isPaused) StopSound();
        this.Text = isPaused ? $"{this.Text} [PAUSED]" : this.Text.Replace(" [PAUSED]", "");
    }

    private void ToggleSound()
    {
        soundEnabled = !soundEnabled;
        if (!soundEnabled)
            StopSound();
    }

    private void ToggleColorMode()
    {
        colorTheme = (colorTheme + 1) % themes.Length;
		SaveConfig();
        Invalidate();
    }

    private int colorTheme = 0;
    private static Brush customBrush = new SolidBrush(Color.DeepPink);
    private static readonly Brush[][] themes = new Brush[][]
    {
        new Brush[] { Brushes.Black, Brushes.White, Brushes.Gray, Brushes.LightBlue },
        new Brush[] { Brushes.Black, new SolidBrush(Color.FromArgb(70, 255, 120)), Brushes.Cyan, Brushes.Yellow },
        new Brush[] { new SolidBrush(Color.FromArgb(18, 10, 0)), new SolidBrush(Color.FromArgb(255, 176, 0)), new SolidBrush(Color.FromArgb(200, 90, 0)), new SolidBrush(Color.FromArgb(255, 230, 130)) },
        new Brush[] { new SolidBrush(Color.FromArgb(155, 188, 15)), new SolidBrush(Color.FromArgb(15, 56, 15)), new SolidBrush(Color.FromArgb(48, 98, 48)), new SolidBrush(Color.FromArgb(139, 172, 15)) },
        new Brush[] { new SolidBrush(Color.FromArgb(200, 200, 200)), new SolidBrush(Color.FromArgb(25, 25, 25)), new SolidBrush(Color.FromArgb(95, 95, 95)), new SolidBrush(Color.FromArgb(150, 150, 150)) },
        new Brush[] { Brushes.Black, Brushes.Red, Brushes.DarkRed, Brushes.Coral },
        new Brush[] { Brushes.Black, customBrush, Brushes.Gray, Brushes.White }
    };
    private int pixelSize = 10;

    private void SetPixelSize(int size)
    {
        pixelSize = size;
		SaveConfig();
        if (!isFullscreen)
        {
            this.ClientSize = new Size(64 * pixelSize, 32 * pixelSize + 30);

        }
        this.Invalidate();
    }

    private void ToggleFullscreen()
    {
        isFullscreen = !isFullscreen;
        
        if (isFullscreen)
        {
            oldBorderStyle = this.FormBorderStyle;
            oldSize = this.Size;
            oldLocation = this.Location;
            
            this.FormBorderStyle = FormBorderStyle.None;
            this.WindowState = FormWindowState.Maximized;
            this.TopMost = true;
            mainMenu.Visible = false;
        }
        else
        {
            this.FormBorderStyle = oldBorderStyle;
            this.WindowState = FormWindowState.Normal;
            this.Size = oldSize;
            this.Location = oldLocation;
            this.TopMost = false;
            mainMenu.Visible = true;
        }
        
        this.Invalidate();
    }

    private void SetFrameSkip(int skip)
    {
        frameSkip = skip;
        frameCounter = 0;
        UpdateTitleSpeed();
        
        ToolStripMenuItem frameSkipMenu = (ToolStripMenuItem)((ToolStripMenuItem)mainMenu.Items[1]).DropDownItems[8];
        for (int i = 0; i < frameSkipMenu.DropDownItems.Count; i++)
        {
            ToolStripMenuItem item = (ToolStripMenuItem)frameSkipMenu.DropDownItems[i];
            item.Checked = (i == skip);
        }
    }

    private bool ShouldDrawFrame()
    {
        if (frameSkip == 0) return true;
        
        frameCounter++;
        if (frameCounter > frameSkip)
        {
            frameCounter = 0;
            return true;
        }
        return false;
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct WAVEFORMATEX { public ushort wFormatTag, nChannels; public uint nSamplesPerSec, nAvgBytesPerSec; public ushort nBlockAlign, wBitsPerSample, cbSize; }

    [StructLayout(LayoutKind.Sequential)]
    private struct WAVEHDR { public IntPtr lpData; public uint dwBufferLength, dwBytesRecorded; public IntPtr dwUser; public uint dwFlags, dwLoops; public IntPtr lpNext, reserved; }

    [DllImport("winmm.dll")] private static extern int waveOutOpen(out IntPtr hWaveOut, int uDeviceID, ref WAVEFORMATEX lpFormat, IntPtr dwCallback, IntPtr dwInstance, int dwFlags);
    [DllImport("winmm.dll")] private static extern int waveOutPrepareHeader(IntPtr hWaveOut, IntPtr lpWaveOutHdr, int uSize);
    [DllImport("winmm.dll")] private static extern int waveOutWrite(IntPtr hWaveOut, IntPtr lpWaveOutHdr, int uSize);

    private double liveAudioPhase = 0;
	private volatile int audioGrace = 0;

    private void StartAudioStream()
    {
        var t = new System.Threading.Thread(() =>
        {
            var fmt = new WAVEFORMATEX { wFormatTag = 1, nChannels = 1, nSamplesPerSec = 44100, nAvgBytesPerSec = 44100, nBlockAlign = 1, wBitsPerSample = 8 };
            if (waveOutOpen(out IntPtr hOut, -1, ref fmt, IntPtr.Zero, IntPtr.Zero, 0) != 0) return;

            int bufLen = 1024, hdrSize = Marshal.SizeOf<WAVEHDR>();
            int count = 4;
            IntPtr[] hdrs = new IntPtr[count], bufs = new IntPtr[count];
            byte[] samples = new byte[bufLen];

            for (int i = 0; i < 4; i++)
            {
                bufs[i] = Marshal.AllocHGlobal(bufLen);
                hdrs[i] = Marshal.AllocHGlobal(hdrSize);
                var h = new WAVEHDR { lpData = bufs[i], dwBufferLength = (uint)bufLen };
                Marshal.StructureToPtr(h, hdrs[i], false);
                waveOutPrepareHeader(hOut, hdrs[i], hdrSize);
                Marshal.WriteInt32(hdrs[i], 24, 3);
            }

            while (!IsDisposed)
            {
                bool queued = false;
                for (int i = 0; i < 4; i++)
                {
                    if ((Marshal.ReadInt32(hdrs[i], 24) & 1) != 0)
                    {
                        if (soundTimer > 0) audioGrace = Math.Max(audioGrace, 2);
                        if (soundEnabled && (soundTimer > 0 || audioGrace > 0) && !isPaused && !isAutoPaused)
                        {
                            if (soundTimer == 0 && audioGrace > 0) audioGrace--;
                            double step = soundFrequency / 44100.0;
                            for (int s = 0; s < bufLen; s++)
                            {
                                int bit = ((int)liveAudioPhase) & 127;
                                bool high = ((audioPattern[bit >> 3] >> (7 - (bit & 7))) & 1) != 0;
                                samples[s] = high ? (byte)0x96 : (byte)0x6A;
                                liveAudioPhase += step;
                            }
                        }
                        else
                        {
                            Array.Fill(samples, (byte)0x80);
                            liveAudioPhase = 0;
                        }
                        Marshal.Copy(samples, 0, bufs[i], bufLen);
                        Marshal.WriteInt32(hdrs[i], 24, 2);
                        waveOutWrite(hOut, hdrs[i], hdrSize);
                        queued = true;
                    }
                }
                if (!queued) System.Threading.Thread.Sleep(2);
            }
        });
        t.IsBackground = true;
        t.Priority = System.Threading.ThreadPriority.AboveNormal;
        t.Start();
    }

    private void PlaySound() { }
    private void StopSound() => liveAudioPhase = 0;


    private void LoadRom(object sender, EventArgs e)
    {
        OpenFileDialog browse = new OpenFileDialog();
        browse.Filter = "CHIP-8 / XO-CHIP ROMs (*.ch8;*.sc8;*.xo8)|*.ch8;*.sc8;*.xo8|All Files (*.*)|*.*";
        browse.Title = "Select a Chip-8 ROM to load";

        if (browse.ShowDialog() == DialogResult.OK)
            LoadRomFile(browse.FileName);
    }

    public void LoadRomFile(string path)
    {
        if (!File.Exists(path)) return;
        currentRomPath = path;
		if (string.IsNullOrEmpty(currentRomPath)) LoadConfig();

		string romName = Path.GetFileNameWithoutExtension(path);
		vipQuirks = romName.Contains("1977") || romName.Contains("1978") || romName.Contains("Astle");

        int emuIdx = 1, quirkIdx = 0;
        ((ToolStripMenuItem)((ToolStripMenuItem)mainMenu.Items[emuIdx]).DropDownItems[quirkIdx]).Checked = vipQuirks;

        ResetCurrentRom();
        AddRecentRom(currentRomPath);
    }

    private List<string> recentROMs = new List<string>();
    private void AddRecentRom(string path)
    {
        recentROMs.Remove(path);
        recentROMs.Insert(0, path);
        if (recentROMs.Count > 5)
            recentROMs.RemoveAt(recentROMs.Count - 1);
        UpdateRecentMenu();
    }

    private void UpdateRecentMenu()
    {
        int fileIdx = 0, recentIdx = 1;
        ToolStripMenuItem fileMenu = (ToolStripMenuItem)mainMenu.Items[fileIdx];
        ToolStripMenuItem recentItem = (ToolStripMenuItem)fileMenu.DropDownItems[recentIdx];
        recentItem.DropDownItems.Clear();

        foreach (string rom in recentROMs)
        {
            string fileName = Path.GetFileName(rom);
            ToolStripMenuItem item = new ToolStripMenuItem(fileName, null, (s, e) => LoadRomFile(rom));
            recentItem.DropDownItems.Add(item);
        }
    }



    private void ResetCurrentRom()
    {
        if (string.IsNullOrEmpty(currentRomPath)) return;

        clockTimer.Stop();
        Array.Clear(memory, 0x200, memory.Length - 0x200);
        Array.Clear(V, 0, V.Length);
        Array.Clear(gfx, 0, gfx.Length);
        Array.Clear(keys, 0, keys.Length);
        for (int i = 0; i < pixelColors.Length; i++)
            pixelColors[i] = Color.Black;
        stack.Clear();
        I = 0;
        pc = 0x200;
        delayTimer = 0;
        soundTimer = 0;
		hiRes = false;
        activePlane = 1;
        soundFrequency = 28160;
        audioPattern = new byte[] { 0xFF, 0xFF, 0xFF, 0xFF, 0, 0, 0, 0, 0xFF, 0xFF, 0xFF, 0xFF, 0, 0, 0, 0 };
        isPaused = false;

        string gameName = Path.GetFileNameWithoutExtension(currentRomPath);
        this.Text = $"Ch1CPEM - {gameName} [Speed: {cpuCyclesPerTick} c/f] [FS: {frameSkip}]";

        try
        {
            byte[] rom = File.ReadAllBytes(currentRomPath);
            int loadSize = Math.Min(rom.Length, memory.Length - 0x200);
            for (int i = 0; i < loadSize; i++)
            {
                memory[0x200 + i] = rom[i];
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Error loading ROM: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        
        this.Invalidate();
    }

    private void UpdateTitleSpeed()
    {
        if (!string.IsNullOrEmpty(currentRomPath))
        {
            string gameName = Path.GetFileNameWithoutExtension(currentRomPath);
            this.Text = $"Ch1CPEM - {gameName} [Speed: {cpuCyclesPerTick} c/f] [FS: {frameSkip}]";
        }
    }

	private void CpuTick(object sender, EventArgs e)
	{
			if (isPaused || isAutoPaused) return;
		acc += sw.Elapsed.TotalMilliseconds;
			sw.Restart();
		if (acc < 16.6667) return;
    acc = Math.Min(acc - 16.6667, 16.6667);

	if (antiFlicker)
	{
		for (int i = 0; i < gfx.Length; i++)
		{
			if ((gfx[i] & 0x03) != 0) { prevGfx[i] = gfx[i]; holdTime[i] = 3; }
			else if (holdTime[i] > 0) holdTime[i]--;
			else prevGfx[i] = 0;
		}
	}

    for (int cycles = 0; cycles < cpuCyclesPerTick; cycles++)
    {
        if (pc >= memory.Length - 2) break;

        ushort opcode = (ushort)((memory[pc] << 8) | memory[pc + 1]);
        pc += 2;

            int x = (opcode & 0x0F00) >> 8;
            int y = (opcode & 0x00F0) >> 4;
            ushort nn = (ushort)(opcode & 0x00FF);
            ushort nnn = (ushort)(opcode & 0x0FFF);

            switch (opcode & 0xF000)
            {
					case 0x0000:
						if (opcode == 0x00E0)
						{
							for (int i = 0; i < gfx.Length; i++) { gfx[i] &= (byte)~activePlane; prevGfx[i] &= (byte)~activePlane; holdTime[i] = 0; }
						}
						else if (opcode == 0x00EE)
						{
							if (stack.Count > 0) pc = stack.Pop();
						}
						else if (opcode == 0x00FE)
						{
							hiRes = false;
							if (!isFullscreen) this.ClientSize = new Size(64 * pixelSize, 32 * pixelSize + 30);
							this.Invalidate();
						}
						else if (opcode == 0x00FF)
						{
							hiRes = true;
							if (!isFullscreen) this.ClientSize = new Size(64 * pixelSize, 32 * pixelSize + 30);
							this.Invalidate();
						}
						else if ((opcode & 0xFFF0) == 0x00C0)
						{
							int n = opcode & 0x000F, w = hiRes ? 128 : 64, h = hiRes ? 64 : 32;
							for (int row = h - 1; row >= n; row--)
								for (int col = 0; col < w; col++)
									gfx[row * w + col] = (byte)((gfx[row * w + col] & ~activePlane) | (gfx[(row - n) * w + col] & activePlane));
							for (int row = 0; row < n; row++)
								for (int col = 0; col < w; col++)
									gfx[row * w + col] &= (byte)~activePlane;
							if (ShouldDrawFrame()) this.Invalidate();
						}
						else if ((opcode & 0xFFF0) == 0x00D0)
						{
							int n = opcode & 0x000F, w = hiRes ? 128 : 64, h = hiRes ? 64 : 32;
							for (int row = 0; row < h - n; row++)
								for (int col = 0; col < w; col++)
									gfx[row * w + col] = (byte)((gfx[row * w + col] & ~activePlane) | (gfx[(row + n) * w + col] & activePlane));
							for (int row = h - n; row < h; row++)
								for (int col = 0; col < w; col++)
									gfx[row * w + col] &= (byte)~activePlane;
							if (ShouldDrawFrame()) this.Invalidate();
						}
						else if (opcode == 0x00FB)
						{
							int w = hiRes ? 128 : 64, h = hiRes ? 64 : 32;
							for (int row = 0; row < h; row++)
							{
								for (int col = w - 1; col >= 4; col--)
									gfx[row * w + col] = (byte)((gfx[row * w + col] & ~activePlane) | (gfx[row * w + (col - 4)] & activePlane));
								for (int col = 0; col < 4; col++)
									gfx[row * w + col] &= (byte)~activePlane;
							}
							if (ShouldDrawFrame()) this.Invalidate();
						}
						else if (opcode == 0x00FC)
						{
							int w = hiRes ? 128 : 64, h = hiRes ? 64 : 32;
							for (int row = 0; row < h; row++)
							{
								for (int col = 0; col < w - 4; col++)
									gfx[row * w + col] = (byte)((gfx[row * w + col] & ~activePlane) | (gfx[row * w + (col + 4)] & activePlane));
								for (int col = w - 4; col < w; col++)
									gfx[row * w + col] &= (byte)~activePlane;
							}
							if (ShouldDrawFrame()) this.Invalidate();
						}
						break;


                case 0x1000: pc = nnn; break;
                case 0x2000: stack.Push(pc); pc = nnn; break;
				case 0x3000: if (V[x] == nn) pc += (ushort)(memory[pc] == 0xF0 && memory[pc + 1] == 0x00 ? 4 : 2); break;
				case 0x4000: if (V[x] != nn) pc += (ushort)(memory[pc] == 0xF0 && memory[pc + 1] == 0x00 ? 4 : 2); break;
				case 0x5000:
					int sub5 = opcode & 0x000F;
					if (sub5 == 0 && V[x] == V[y]) pc += (ushort)(memory[pc] == 0xF0 && memory[pc + 1] == 0x00 ? 4 : 2);
					else if (sub5 == 2) { int s = x <= y ? 1 : -1; for (int i = 0; i <= Math.Abs(x - y); i++) memory[I + i] = V[x + i * s]; }
					else if (sub5 == 3) { int s = x <= y ? 1 : -1; for (int i = 0; i <= Math.Abs(x - y); i++) V[x + i * s] = memory[I + i]; }
					break;

                case 0x6000: V[x] = (byte)nn; break;
                case 0x7000: V[x] += (byte)nn; break;
                case 0x8000:
                    switch (opcode & 0x000F)
                    {
					case 0x0: V[x] = V[y]; break;
					case 0x1: V[x] |= V[y]; if (vipQuirks) V[0xF] = 0; break;
					case 0x2: V[x] &= V[y]; if (vipQuirks) V[0xF] = 0; break;
					case 0x3: V[x] ^= V[y]; if (vipQuirks) V[0xF] = 0; break;
					case 0x4:
						int sum = V[x] + V[y];
						V[x] = (byte)(sum & 0xFF);
						V[0xF] = (byte)(sum > 255 ? 1 : 0);
						break;
					case 0x5:
						byte borrow5 = (byte)(V[x] >= V[y] ? 1 : 0);
						V[x] -= V[y];
						V[0xF] = borrow5;
						break;
					case 0x6:
						byte bit6 = (byte)(V[y] & 0x1);
						V[x] = (byte)(V[y] >> 1);
						V[0xF] = bit6;
						break;
					case 0x7:
						byte borrow7 = (byte)(V[y] >= V[x] ? 1 : 0);
						V[x] = (byte)(V[y] - V[x]);
						V[0xF] = borrow7;
						break;
					case 0xE:
						byte bitE = (byte)((V[y] & 0x80) >> 7);
						V[x] = (byte)(V[y] << 1);
						V[0xF] = bitE;
						break;
                    }
                    break;

                case 0xF000:
				    if (opcode == 0xF000)
					{
						I = (ushort)((memory[pc] << 8) | memory[pc + 1]);
						pc += 2;
					}
					else if (opcode == 0xF002)
					{
						for (int i = 0; i < 16; i++) audioPattern[i] = memory[(I + i) & 0xFFFF];
					}
					else if (nn == 0x01) activePlane = (byte)(x & 0x03);
					else if (nn == 0x30) I = (ushort)(0x50 + (V[x] & 0x0F) * 10);
					else if (nn == 0x3A)
					{
						soundFrequency = Math.Clamp((int)(4000.0 * Math.Pow(2.0, (V[x] - 64) / 48.0)), 64, 48000);
					}


					else if (nn == 0x75) { for (int i = 0; i <= x; i++) rplFlags[i] = V[i]; }
					else if (nn == 0x85) { for (int i = 0; i <= x; i++) V[i] = rplFlags[i]; }
					else if (nn == 0x07) V[x] = delayTimer;
                    else if (nn == 0x15) delayTimer = V[x];
                    else if (nn == 0x18)
                    {
                        soundTimer = V[x];
                        audioGrace = V[x] > 0 ? Math.Max(audioGrace, V[x] + 2) : 0;
                    }
                    else if (nn == 0x1E) I = (ushort)(I + V[x]);
                    else if (nn == 0x29) I = (ushort)(V[x] * 5);
                    else if (nn == 0x33)
                    {
                        memory[I] = (byte)(V[x] / 100);
                        memory[I + 1] = (byte)((V[x] / 10) % 10);
                        memory[I + 2] = (byte)(V[x] % 10);
                    }
					else if (nn == 0x55) { for (int i = 0; i <= x; i++) memory[(I + i) & 0xFFFF] = V[i]; I = (ushort)((I + x + 1) & 0xFFFF); }
					else if (nn == 0x65) { for (int i = 0; i <= x; i++) V[i] = memory[(I + i) & 0xFFFF]; I = (ushort)((I + x + 1) & 0xFFFF); }
					else if (nn == 0x0A)
					{
						if (waitingKey == -1)
						{
							for (byte i = 0; i < 16; i++)
								if (keys[i] == 1) { waitingKey = i; break; }
						}
						else if (keys[waitingKey] == 0)
						{
							V[x] = (byte)waitingKey;
							waitingKey = -1;
							break;
						}
						pc -= 2;
						cycles = cpuCyclesPerTick;
					}
                    break;

				case 0x9000: if (V[x] != V[y]) pc += (ushort)(memory[pc] == 0xF0 && memory[pc + 1] == 0x00 ? 4 : 2); break;
                case 0xA000: I = nnn; break;
                case 0xB000: pc = (ushort)(nnn + V[0]); break;
                case 0xC000: V[x] = (byte)(rand.Next(0, 256) & nn); break;

                case 0xD000:
                    int screenW = hiRes ? 128 : 64;
                    int screenH = hiRes ? 64 : 32;
                    int xPos = V[x] % screenW;
                    int yPos = V[y] % screenH;
                    int height = opcode & 0x000F;
                    V[0xF] = 0;
                    int planeOffset = 0;

                    for (int plane = 1; plane <= 2; plane++)
                    {
                        if ((activePlane & plane) == 0) continue;

                        if (height == 0)
                        {
                            for (int yLine = 0; yLine < 16; yLine++)
                            {
                                int drawY = yPos + yLine;
                                if (drawY >= screenH) { if (vipQuirks) break; drawY %= screenH; }
                                int addr = I + planeOffset + yLine * 2;
                                ushort rowPixels = (ushort)((memory[addr] << 8) | memory[addr + 1]);

                                for (int xLine = 0; xLine < 16; xLine++)
                                {
                                    int drawX = xPos + xLine;
                                    if (drawX >= screenW) { if (vipQuirks) break; drawX %= screenW; }
                                    if ((rowPixels & (0x8000 >> xLine)) != 0)
                                    {
                                        int index = drawX + (drawY * screenW);
                                        if ((gfx[index] & plane) != 0) V[0xF] = 1;
                                        gfx[index] ^= (byte)plane;
                                    }
                                }
                            }
                            planeOffset += 32;
                        }
                        else
                        {
                            for (int yLine = 0; yLine < height; yLine++)
                            {
                                int drawY = yPos + yLine;
                                if (drawY >= screenH) { if (vipQuirks) break; drawY %= screenH; }
                                byte pixel = memory[I + planeOffset + yLine];

                                for (int xLine = 0; xLine < 8; xLine++)
                                {
                                    int drawX = xPos + xLine;
                                    if (drawX >= screenW) { if (vipQuirks) break; drawX %= screenW; }
                                    if ((pixel & (0x80 >> xLine)) != 0)
                                    {
                                        int index = drawX + (drawY * screenW);
                                        if ((gfx[index] & plane) != 0) V[0xF] = 1;
                                        gfx[index] ^= (byte)plane;
                                    }
                                }
                            }
                            planeOffset += height;
                        }
                    }
                    if (vipQuirks) cycles = cpuCyclesPerTick;
                    if (ShouldDrawFrame()) this.Invalidate();
                    break;


				case 0xE000:
					if (nn == 0x9E) { if (keys[V[x] & 0x0F] != 0) SkipNextInstruction(); }
					else if (nn == 0xA1) { if (keys[V[x] & 0x0F] == 0) SkipNextInstruction(); }
					break;

            }
        }

		if (delayTimer > 0) delayTimer--;
		if (soundTimer > 0)
		{
			PlaySound();
			soundTimer--;
		}
		else StopSound();
		if (isRecording && (++aviSkip % 2 == 0)) WriteAviFrame();
	}
	
    private void SkipNextInstruction()
    {
        ushort nextOp = (ushort)((memory[pc] << 8) | memory[pc + 1]);
        pc += (ushort)(nextOp == 0xF000 ? 4 : 2);
    }

    private int MapKey(Keys keyCode)
    {
        switch (keyCode)
        {
            case Keys.D1: return 0x1; case Keys.D2: return 0x2; case Keys.D3: return 0x3; case Keys.D4: return 0xC;
            case Keys.Q:  return 0x4; case Keys.W:  return 0x5; case Keys.E:  return 0x6; case Keys.R:  return 0xD;
            case Keys.A:  return 0x7; case Keys.S:  return 0x8; case Keys.D:  return 0x9; case Keys.F:  return 0xE;
            case Keys.Z:  return 0xA; case Keys.X:  return 0x0; case Keys.C:  return 0xB; case Keys.V:  return 0xF;
            default:      return -1;
        }
    }

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.F5) { ResetCurrentRom(); e.Handled = true; return; }
		if (e.KeyCode == Keys.F11) { ToggleRecording(); e.Handled = true; return; }
		if (e.KeyCode == Keys.F12) { TakeScreenshot(); e.Handled = true; return; }
		if (e.Shift && e.KeyCode == Keys.F2) { cpuCyclesPerTick = Math.Max(1, cpuCyclesPerTick - 50); UpdateTitleSpeed(); e.Handled = true; return; }
        if (e.Shift && e.KeyCode == Keys.F3) { cpuCyclesPerTick += 50; UpdateTitleSpeed(); e.Handled = true; return; }
        if (e.KeyCode == Keys.F2) { if (cpuCyclesPerTick > 1) cpuCyclesPerTick--; UpdateTitleSpeed(); e.Handled = true; return; }
        if (e.KeyCode == Keys.F3) { cpuCyclesPerTick++; UpdateTitleSpeed(); e.Handled = true; return; }
        if (e.KeyCode == Keys.P)  { TogglePause(); e.Handled = true; return; }
        if (e.Alt && e.KeyCode == Keys.Enter) { ToggleFullscreen(); e.Handled = true; return; }

        int chipKey = MapKey(e.KeyCode);
        if (chipKey != -1) keys[chipKey] = 1;
    }

    private void OnKeyUp(object sender, KeyEventArgs e)
    {
        int chipKey = MapKey(e.KeyCode);
        if (chipKey != -1) keys[chipKey] = 0;
    }



    private void ShowAbout()
    {
        MessageBox.Show(
            "Ch1CPEM - CHIP-8 / SUPER-CHIP / XO-CHIP Emulator\n\n" +
            "Shortcuts:\n" +
            "F2 - Decrease Speed By 1\n" +
			"Shift + F2 - Decrease Speed By 50\n" +
            "F3 - Increase Speed By 1\n" +
			"Shift + F3 - Decrease Speed By 50\n" +
            "F5 - Reset ROM\n" +
			"F11 - Record AVI Video\n" +
			"F12 - Take Screenshot\n" +
            "P - Pause / Resume\n" +
            "Alt+Enter - Fullscreen\n\n" +
            "Created for educational purposes.",
            "About Ch1CPEM", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void ShowKeyMapping()
    {
        MessageBox.Show(
            "CHIP-8 Keypad  ->  PC Keyboard\n" +
            "1  2  3  C           	1  2  3  4\n" +
            "4  5  6  D           	Q  W  E  R\n" +
            "7  8  9  E          	A  S  D  F\n" +
            "A  0  B  F          	Z  X  C  V",
            "Key Mapping", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

	    [System.Runtime.InteropServices.DllImport("shell32.dll")]
    private static extern void SHChangeNotify(uint wEventId, uint uFlags, IntPtr dwItem1, IntPtr dwItem2);

    private void RegisterFileAssociation()
    {
        try
        {
            string exePath = Application.ExecutablePath;
            string customIco = Path.Combine(AppContext.BaseDirectory, "ch8_file.ico");
            string iconPath = File.Exists(customIco) ? customIco : $"\"{exePath}\",0";

            using (var extKey = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(@"Software\Classes\.ch8"))
                extKey?.SetValue("", "Ch1CPEM.ROM");

            using (var xoKey = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(@"Software\Classes\.xo8"))
                xoKey?.SetValue("", "Ch1CPEM.ROM");
            using (var xoKey = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(@"Software\Classes\.sc8"))
                xoKey?.SetValue("", "Ch1CPEM.ROM");

            using (var progId = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(@"Software\Classes\Ch1CPEM.ROM"))
            {
                progId?.SetValue("", "Ch1CPEM File");
                using (var iconKey = progId?.CreateSubKey("DefaultIcon"))
                    iconKey?.SetValue("", iconPath);
                using (var cmdKey = progId?.CreateSubKey(@"shell\open\command"))
                    cmdKey?.SetValue("", $"\"{exePath}\" \"%1\"");
            }

            SHChangeNotify(0x08000000, 0x0000, IntPtr.Zero, IntPtr.Zero);

            MessageBox.Show("Associated .ch8, .sc8 and .xo8 files with Ch1CPEM!", "File Association",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Could not register file association:\n{ex.Message}", "Error",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        Graphics g = e.Graphics;
        Brush[] xoPalette = themes[colorTheme];
        g.Clear(((SolidBrush)xoPalette[0]).Color);

		 int offsetX = 0;
		 int offsetY = mainMenu.Height;

        if (isFullscreen)
        {
            int screenW = this.ClientSize.Width;
            int screenH = this.ClientSize.Height;
            int gfxW = 64 * pixelSize;
            int gfxH = 32 * pixelSize;
            
            float scaleX = (float)screenW / gfxW;
            float scaleY = (float)screenH / gfxH;
            float scale = Math.Min(scaleX, scaleY);
            
            int scaledW = (int)(gfxW * scale);
            int scaledH = (int)(gfxH * scale);
            offsetX = (screenW - scaledW) / 2;
            offsetY = (screenH - scaledH) / 2;
            
            g.ScaleTransform(scale, scale);
        }

        int gridW = hiRes ? 128 : 64;
        int gridH = hiRes ? 64 : 32;
        float drawSize = hiRes ? (pixelSize / 2f) : pixelSize;
        float size = (pixelGrid && drawSize > 2f) ? (drawSize - 1f) : (drawSize + 0.5f);

        for (int y = 0; y < gridH; y++)
        {
            for (int x = 0; x < gridW; x++)
            {
                int index = x + (y * gridW);
                int colorIdx = (antiFlicker ? (gfx[index] | prevGfx[index]) : gfx[index]) & 0x03;
                if (colorIdx != 0)
                {
                    Brush b = xoPalette[colorIdx];
                    if (isFullscreen)
                    {
                        g.FillRectangle(b, (x * drawSize) + offsetX / pixelSize,
                            (y * drawSize) + offsetY / pixelSize, size, size);
                    }
                    else
                    {
                        g.FillRectangle(b, x * drawSize, (y * drawSize) + mainMenu.Height, size, size);
                    }

                }
            }
        }
        
        if (isFullscreen)
        {
            g.ResetTransform();
        }
    }
    private void TakeScreenshot()
    {
        int w = 64 * pixelSize;
        int h = 32 * pixelSize;
        using (Bitmap bmp = new Bitmap(w, h))
        using (Graphics g = Graphics.FromImage(bmp))
        {
            Brush[] xoPalette = themes[colorTheme];
            g.FillRectangle(xoPalette[0], 0, 0, w, h);

            int gridW = hiRes ? 128 : 64;
            int gridH = hiRes ? 64 : 32;
            float drawSize = hiRes ? (pixelSize / 2f) : pixelSize;
            float size = (pixelGrid && drawSize > 2f) ? (drawSize - 1f) : (drawSize + 0.5f);

            for (int y = 0; y < gridH; y++)
            {
                for (int x = 0; x < gridW; x++)
                {
                    int idx = x + y * gridW;
                    int colorIdx = (antiFlicker ? (gfx[idx] | prevGfx[idx]) : gfx[idx]) & 0x03;
                    if (colorIdx != 0)
                        g.FillRectangle(xoPalette[colorIdx], x * drawSize, y * drawSize, size, size);
                }
            }

            string dir = Path.Combine(AppContext.BaseDirectory, "Screenshots");
            Directory.CreateDirectory(dir);
            string romName = string.IsNullOrEmpty(currentRomPath) ? "Ch1CPEM" : Path.GetFileNameWithoutExtension(currentRomPath);
            string file = Path.Combine(dir, $"{romName}_{DateTime.Now:yyyyMMdd_HHmmss}.png");
            bmp.Save(file, System.Drawing.Imaging.ImageFormat.Png);
        }
    }
    private void ToggleRecording()
    {
        if (!isRecording)
        {
            string dir = Path.Combine(AppContext.BaseDirectory, "Videos");
            Directory.CreateDirectory(dir);
            string romName = string.IsNullOrEmpty(currentRomPath) ? "Ch1CPEM" : Path.GetFileNameWithoutExtension(currentRomPath);
            string file = Path.Combine(dir, $"{romName}_{DateTime.Now:yyyyMMdd_HHmmss}.avi");
            aviW = 64 * pixelSize;
            aviH = 32 * pixelSize;
            aviOffsets.Clear();
            aviSkip = 0;
            aviAudioPhase = 0;
			aviGrace = 0;
            aviStream = new FileStream(file, FileMode.Create);
            aviWriter = new BinaryWriter(aviStream);
            aviWriter.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
            aviWriter.Write(0);
            aviWriter.Write(System.Text.Encoding.ASCII.GetBytes("AVI LIST"));
            aviWriter.Write(292);
            aviWriter.Write(System.Text.Encoding.ASCII.GetBytes("hdrlavih"));
            aviWriter.Write(56);
            aviWriter.Write(33333);
            aviWriter.Write(0); aviWriter.Write(0); aviWriter.Write(0x10);
            aviWriter.Write(0);
            aviWriter.Write(0); aviWriter.Write(2); aviWriter.Write(0);
            aviWriter.Write(aviW); aviWriter.Write(aviH);
            aviWriter.Write(new byte[16]);
            aviWriter.Write(System.Text.Encoding.ASCII.GetBytes("LIST"));
            aviWriter.Write(116);
            aviWriter.Write(System.Text.Encoding.ASCII.GetBytes("strlstrh"));
            aviWriter.Write(56);
            aviWriter.Write(System.Text.Encoding.ASCII.GetBytes("vidsMJPG"));
            aviWriter.Write(new byte[12]);
            aviWriter.Write(1); aviWriter.Write(30);
            aviWriter.Write(0); aviWriter.Write(0);
            aviWriter.Write(aviW * aviH * 3); aviWriter.Write(0); aviWriter.Write(0);
            aviWriter.Write(new byte[8]);
            aviWriter.Write(System.Text.Encoding.ASCII.GetBytes("strf"));
            aviWriter.Write(40);
            aviWriter.Write(40); aviWriter.Write(aviW); aviWriter.Write(aviH);
            aviWriter.Write((short)1); aviWriter.Write((short)24);
            aviWriter.Write(System.Text.Encoding.ASCII.GetBytes("MJPG"));
            aviWriter.Write(aviW * aviH * 3);
            aviWriter.Write(new byte[16]);
            aviWriter.Write(System.Text.Encoding.ASCII.GetBytes("LIST"));
            aviWriter.Write(92);
            aviWriter.Write(System.Text.Encoding.ASCII.GetBytes("strlstrh"));
            aviWriter.Write(56);
            aviWriter.Write(System.Text.Encoding.ASCII.GetBytes("auds"));
            aviWriter.Write(new byte[16]);
            aviWriter.Write(1); aviWriter.Write(44100);
            aviWriter.Write(0); aviWriter.Write(0);
            aviWriter.Write(1470); aviWriter.Write(0); aviWriter.Write(1);
            aviWriter.Write(new byte[8]);
            aviWriter.Write(System.Text.Encoding.ASCII.GetBytes("strf"));
            aviWriter.Write(16);
            aviWriter.Write((short)1); aviWriter.Write((short)1);
            aviWriter.Write(44100); aviWriter.Write(44100);
            aviWriter.Write((short)1); aviWriter.Write((short)8);
            aviWriter.Write(System.Text.Encoding.ASCII.GetBytes("LIST"));
            aviWriter.Write(0);
            aviWriter.Write(System.Text.Encoding.ASCII.GetBytes("movi"));
            isRecording = true;
            this.Text = $"{this.Text} [REC]";
        }
        else
        {
            isRecording = false;
            int moviEnd = (int)aviStream.Position;
            int frames = aviOffsets.Count / 4;
            aviWriter.Write(System.Text.Encoding.ASCII.GetBytes("idx1"));
            aviWriter.Write(frames * 32);
            for (int i = 0; i < aviOffsets.Count; i += 4)
            {
                aviWriter.Write(System.Text.Encoding.ASCII.GetBytes("00dc"));
                aviWriter.Write(0x10);
                aviWriter.Write(aviOffsets[i]);
                aviWriter.Write(aviOffsets[i + 1]);
                aviWriter.Write(System.Text.Encoding.ASCII.GetBytes("01wb"));
                aviWriter.Write(0x10);
                aviWriter.Write(aviOffsets[i + 2]);
                aviWriter.Write(aviOffsets[i + 3]);
            }
            int fileEnd = (int)aviStream.Position;
            aviStream.Seek(4, SeekOrigin.Begin); aviWriter.Write(fileEnd - 8);
            aviStream.Seek(48, SeekOrigin.Begin); aviWriter.Write(frames);
            aviStream.Seek(140, SeekOrigin.Begin); aviWriter.Write(frames);
            aviStream.Seek(264, SeekOrigin.Begin); aviWriter.Write(frames * 1470);
            aviStream.Seek(316, SeekOrigin.Begin); aviWriter.Write(moviEnd - 320);
            aviWriter.Dispose();
            aviStream.Dispose();
            this.Text = this.Text.Replace(" [REC]", "");
        }
    }

    private void WriteAviFrame()
    {
        using Bitmap bmp = new Bitmap(aviW, aviH);
        using Graphics g = Graphics.FromImage(bmp);
        Brush[] xoPalette = themes[colorTheme];
        g.FillRectangle(xoPalette[0], 0, 0, aviW, aviH);
        int gridW = hiRes ? 128 : 64, gridH = hiRes ? 64 : 32;
        float drawSize = hiRes ? (pixelSize / 2f) : pixelSize;
        float size = (pixelGrid && drawSize > 2f) ? (drawSize - 1f) : (drawSize + 0.5f);
        for (int y = 0; y < gridH; y++)
            for (int x = 0; x < gridW; x++)
            {
                int idx = x + y * gridW;
                int colorIdx = (antiFlicker ? (gfx[idx] | prevGfx[idx]) : gfx[idx]) & 0x03;
                if (colorIdx != 0) g.FillRectangle(xoPalette[colorIdx], x * drawSize, y * drawSize, size, size);
            }

        using MemoryStream ms = new MemoryStream();
        bmp.Save(ms, System.Drawing.Imaging.ImageFormat.Jpeg);
        byte[] jpg = ms.ToArray();
        aviOffsets.Add((int)aviStream.Position - 320);
        aviOffsets.Add(jpg.Length);
        aviWriter.Write(System.Text.Encoding.ASCII.GetBytes("00dc"));
        aviWriter.Write(jpg.Length);
        aviWriter.Write(jpg);
        if ((jpg.Length % 2) == 1) aviWriter.Write((byte)0);
        int len = 1470;
        byte[] pcm = new byte[len];
        if (soundTimer > 0) aviGrace = 1;
        if (soundEnabled && (soundTimer > 0 || aviGrace > 0))
        {
            if (soundTimer == 0 && aviGrace > 0) aviGrace--;
            double step = soundFrequency / 44100.0;
            for (int i = 0; i < len; i++)
            {
                int bit = ((int)aviAudioPhase) & 127;
                bool high = ((audioPattern[bit >> 3] >> (7 - (bit & 7))) & 1) != 0;
                pcm[i] = high ? (byte)0x96 : (byte)0x6A;
                aviAudioPhase += step;
            }
        }
        else
        {
            Array.Fill(pcm, (byte)0x80);
            aviAudioPhase = 0;
        }
        aviOffsets.Add((int)aviStream.Position - 320);
        aviOffsets.Add(1470);
        aviWriter.Write(System.Text.Encoding.ASCII.GetBytes("01wb"));
        aviWriter.Write(1470);
        aviWriter.Write(pcm);
    }


    [STAThread]
    static void Main(string[] args)
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        var form = new Ch1CPEM();
        if (args.Length > 0 && File.Exists(args[0]))
            form.LoadRomFile(args[0]);
        Application.Run(form);
    }
}
//angry boy, that how the pumpkin of the icon called