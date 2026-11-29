using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using CmlLib.Core;
using CmlLib.Core.Auth;
using CmlLib.Core.ProcessBuilder;
using Microsoft.Win32;

namespace WinterClient;

public partial class MainWindow : Window
{
    // Change this to whatever admin code you want.
    const string AdminPass = "admin";

    static readonly string Root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), ".wintermc");
    static readonly string GameDir = Path.Combine(Root, "game");
    static readonly string ModStore = Path.Combine(Root, "winter-mod");

    readonly MinecraftLauncher launcher = new(new MinecraftPath(GameDir));
    readonly Random rng = new();
    readonly List<TextBlock> flakes = new();
    bool busy;

    public MainWindow()
    {
        InitializeComponent();
        launcher.FileProgressChanged += (_, a) => Dispatcher.Invoke(() =>
        {
            if (a.TotalTasks > 0) Bar.Value = 100.0 * a.ProgressedTasks / a.TotalTasks;
            Status("Downloading " + a.Name);
        });
        Loaded += async (_, _) =>
        {
            InitSnow();
            RefreshModText();
            await LoadVersions();
        };
    }

    void Status(string text) => StatusText.Text = text;

    async Task LoadVersions()
    {
        try
        {
            Status("Loading versions...");
            var all = await launcher.GetAllVersionsAsync();
            var names = all
                .Where(v => string.Equals(Convert.ToString(v.Type), "release", StringComparison.OrdinalIgnoreCase))
                .Select(v => v.Name)
                .ToList();
            VersionBox.ItemsSource = names;
            VersionBox.SelectedIndex = 0;
            Status("Ready");
        }
        catch
        {
            Status("Could not load versions. Check your internet.");
        }
    }

    void TitleBar_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed) DragMove();
    }

    void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    void Close_Click(object sender, RoutedEventArgs e) => Close();

    void PlayBtn_Enter(object sender, MouseEventArgs e) => PlayBtn.Background = new SolidColorBrush(Color.FromRgb(0x7A, 0xC6, 0xFF));
    void PlayBtn_Leave(object sender, MouseEventArgs e) => PlayBtn.Background = new SolidColorBrush(Color.FromRgb(0x4D, 0xB2, 0xFF));

    async void Play_Click(object sender, MouseButtonEventArgs e)
    {
        if (busy) return;
        if (VersionBox.SelectedItem is not string ver) { Status("Pick a version first."); return; }
        var user = UserBox.Text.Trim();
        if (user.Length < 3 || user.Length > 16) { Status("Username must be 3 to 16 characters."); return; }

        busy = true;
        PlayText.Text = "LAUNCHING...";
        Bar.Value = 0;
        try
        {
            PrepareMods();
            await launcher.InstallAsync(ver);
            Status("Starting Minecraft...");
            var process = await launcher.BuildProcessAsync(ver, new MLaunchOption
            {
                Session = MSession.CreateOfflineSession(user),
                MaximumRamMb = (int)RamSlider.Value * 1024
            });
            process.Start();
            Bar.Value = 100;
            Status("Minecraft started!");
        }
        catch (Exception ex)
        {
            Status("Error: " + ex.Message);
        }
        finally
        {
            busy = false;
            PlayText.Text = "PLAY";
        }
    }

    // Clears the game's mods folder, then copies in only the admin's mod.
    void PrepareMods()
    {
        var mods = Path.Combine(GameDir, "mods");
        Directory.CreateDirectory(mods);
        Directory.CreateDirectory(ModStore);
        foreach (var f in Directory.GetFiles(mods, "*.jar")) File.Delete(f);
        foreach (var f in Directory.GetFiles(ModStore, "*.jar"))
            File.Copy(f, Path.Combine(mods, Path.GetFileName(f)), true);
    }

    void RefreshModText()
    {
        Directory.CreateDirectory(ModStore);
        var files = Directory.GetFiles(ModStore, "*.jar");
        ModText.Text = files.Length == 0 ? "No mod set." : "Current mod: " + Path.GetFileName(files[0]);
    }

    void AdminOpen_Click(object sender, MouseButtonEventArgs e)
    {
        CodeBox.Password = "";
        CodeError.Text = "";
        AdminLogin.Visibility = Visibility.Visible;
        AdminTools.Visibility = Visibility.Collapsed;
        AdminPanel.Visibility = Visibility.Visible;
    }

    void AdminUnlock_Click(object sender, RoutedEventArgs e)
    {
        if (CodeBox.Password == AdminPass)
        {
            AdminLogin.Visibility = Visibility.Collapsed;
            AdminTools.Visibility = Visibility.Visible;
            RefreshModText();
        }
        else CodeError.Text = "Wrong code.";
    }

    void AdminClose_Click(object sender, RoutedEventArgs e) => AdminPanel.Visibility = Visibility.Collapsed;

    void ChooseMod_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Filter = "Minecraft mod (*.jar)|*.jar" };
        if (dlg.ShowDialog() != true) return;
        Directory.CreateDirectory(ModStore);
        foreach (var f in Directory.GetFiles(ModStore, "*.jar")) File.Delete(f);
        File.Copy(dlg.FileName, Path.Combine(ModStore, Path.GetFileName(dlg.FileName)), true);
        RefreshModText();
    }

    void RemoveMod_Click(object sender, RoutedEventArgs e)
    {
        Directory.CreateDirectory(ModStore);
        foreach (var f in Directory.GetFiles(ModStore, "*.jar")) File.Delete(f);
        RefreshModText();
    }

    void InitSnow()
    {
        for (int i = 0; i < 45; i++)
        {
            var t = new TextBlock
            {
                Text = "❄",
                FontSize = rng.Next(8, 20),
                Foreground = new SolidColorBrush(Color.FromArgb((byte)rng.Next(40, 140), 200, 225, 255))
            };
            Canvas.SetLeft(t, rng.Next(0, 700));
            Canvas.SetTop(t, rng.Next(0, 540));
            Snow.Children.Add(t);
            flakes.Add(t);
        }
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(33) };
        timer.Tick += (_, _) =>
        {
            foreach (var f in flakes)
            {
                var y = Canvas.GetTop(f) + 1 + f.FontSize / 8;
                if (y > 560) { y = -20; Canvas.SetLeft(f, rng.Next(0, 700)); }
                Canvas.SetTop(f, y);
            }
        };
        timer.Start();
    }
}
