using KyzWheel.Platform.Native;
using Microsoft.UI;
using Microsoft.UI.Input;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using WinUIEx;

namespace KyzWheel.App.Shell;

public class GlassWindow : Window
{
    protected Grid Surface { get; }

    private readonly Grid _frame;
    private readonly TextBlock? _caption;
    private readonly FontIcon? _maxGlyph;
    private readonly Button? _maxButton;
    private bool _resizable = true;

    public GlassWindow(string title, int width, int height, bool chrome = true)
    {
        Title = title;
        SystemBackdrop = new GlassBackdrop();
        Surface = new Grid { RequestedTheme = ElementTheme.Dark };
        if (chrome)
        {
            _frame = new Grid { RequestedTheme = ElementTheme.Dark, BorderThickness = new Thickness(1) };
            _frame.RowDefinitions.Add(new RowDefinition { Height = new GridLength(BarHeight) });
            _frame.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            Grid.SetRow(Surface, 1);
            _frame.Children.Add(Surface);
            var bar = new Grid { Height = BarHeight, VerticalAlignment = VerticalAlignment.Top };
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var drag = new Grid { Background = new SolidColorBrush(Colors.Transparent) };
            _caption = new TextBlock
            {
                Text = title,
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(14, 0, 12, 0),
                TextTrimming = TextTrimming.CharacterEllipsis,
                IsHitTestVisible = false,
            };
            drag.Children.Add(_caption);
            bar.Children.Add(drag);
            var buttons = new StackPanel { Orientation = Orientation.Horizontal };
            Grid.SetColumn(buttons, 1);
            buttons.Children.Add(BarButton("\uE921", "Minimizar", false, () => Presenter?.Minimize(), out _));
            _maxButton = BarButton("\uE922", "Maximizar", false, ToggleMaximize, out _maxGlyph);
            buttons.Children.Add(_maxButton);
            buttons.Children.Add(BarButton("\uE8BB", "Cerrar", true, Close, out _));
            bar.Children.Add(buttons);
            _frame.Children.Add(bar);
            Content = _frame;
            Presenter?.SetBorderAndTitleBar(true, false);
            drag.SizeChanged += (_, _) => SetDragRegion(drag);
            StripCaption();
            AppWindow.Changed += (_, e) =>
            {
                if (e.DidPresenterChange || e.DidSizeChange) SyncMaximize();
                StripCaption();
            };
            Activated += (_, e) =>
            {
                if (_caption is not null) _caption.Opacity = e.WindowActivationState == WindowActivationState.Deactivated ? 0.45 : 0.8;
            };
        }
        else
        {
            _frame = Surface;
            Surface.BorderThickness = new Thickness(1);
            Content = Surface;
            var p = (OverlappedPresenter)AppWindow.Presenter;
            p.SetBorderAndTitleBar(true, false);
            p.IsResizable = false;
            p.IsMaximizable = false;
            p.IsMinimizable = false;
            p.IsAlwaysOnTop = true;
            AppWindow.IsShownInSwitchers = false;
        }
        Paint();
        Theme.Changed += Paint;
        Closed += (_, _) => Theme.Changed -= Paint;
        var icon = Path.Combine(AppContext.BaseDirectory, "Assets", "kyzWheel.ico");
        if (File.Exists(icon)) AppWindow.SetIcon(icon);
        var (x, y) = User32.CursorPosition();
        var s = Shcore.ScaleAt(x, y);
        AppWindow.Resize(new Windows.Graphics.SizeInt32((int)(width * s), (int)(height * s)));
    }

    public const double BarHeight = 34;

    private OverlappedPresenter? Presenter => AppWindow.Presenter as OverlappedPresenter;

    protected bool Resizable
    {
        get => _resizable;
        set
        {
            _resizable = value;
            if (Presenter is { } p)
            {
                p.IsResizable = value;
                p.IsMaximizable = value;
            }
            if (_maxButton is not null) _maxButton.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    private void SetDragRegion(FrameworkElement drag)
    {
        if (drag.XamlRoot is null) return;
        var scale = drag.XamlRoot.RasterizationScale;
        var r = new Windows.Graphics.RectInt32(0, 0, (int)(drag.ActualWidth * scale), (int)(drag.ActualHeight * scale));
        InputNonClientPointerSource.GetForWindowId(AppWindow.Id).SetRegionRects(NonClientRegionKind.Caption, [r]);
    }

    private void StripCaption()
    {
        var h = this.GetWindowHandle();
        var style = GetWindowLong(h, -16);
        if ((style & 0x00C00000) == 0) return;
        SetWindowLong(h, -16, style & ~0x00C00000);
        SetWindowPos(h, 0, 0, 0, 0, 0, 0x0237);
    }

    [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
    private static extern int GetWindowLong(nint h, int index);

    [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "SetWindowLongW")]
    private static extern int SetWindowLong(nint h, int index, int value);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool SetWindowPos(nint h, nint after, int x, int y, int cx, int cy, uint flags);

    private void ToggleMaximize()
    {
        if (Presenter is not { } p || !_resizable) return;
        if (p.State == OverlappedPresenterState.Maximized) p.Restore();
        else p.Maximize();
    }

    private void SyncMaximize()
    {
        if (_maxGlyph is null || Presenter is not { } p) return;
        _maxGlyph.Glyph = p.State == OverlappedPresenterState.Maximized ? "\uE923" : "\uE922";
    }

    private static readonly Windows.UI.Color CloseRed = ColorHelper.FromArgb(0xFF, 0xD7, 0x19, 0x21);

    private Button BarButton(string glyph, string name, bool danger, Action click, out FontIcon icon)
    {
        icon = new FontIcon { Glyph = glyph, FontSize = 10, FontFamily = Ui.Icons };
        var b = new Button
        {
            Content = icon,
            Width = 46,
            Height = BarHeight,
            Padding = new Thickness(0),
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(0),
            IsTabStop = false,
        };
        var hover = danger ? CloseRed : ColorHelper.FromArgb(0x1F, 0xFF, 0xFF, 0xFF);
        var press = danger ? ColorHelper.FromArgb(0xFF, 0xB0, 0x12, 0x1A) : ColorHelper.FromArgb(0x12, 0xFF, 0xFF, 0xFF);
        var fg = Ui.Secondary;
        var hoverFg = danger ? Colors.White : Ui.Text;
        b.Resources["ButtonBackground"] = new SolidColorBrush(Colors.Transparent);
        b.Resources["ButtonBackgroundPointerOver"] = new SolidColorBrush(hover);
        b.Resources["ButtonBackgroundPressed"] = new SolidColorBrush(press);
        b.Resources["ButtonForeground"] = new SolidColorBrush(fg);
        b.Resources["ButtonForegroundPointerOver"] = new SolidColorBrush(hoverFg);
        b.Resources["ButtonForegroundPressed"] = new SolidColorBrush(hoverFg);
        b.Resources["ButtonBorderBrush"] = new SolidColorBrush(Colors.Transparent);
        b.Resources["ButtonBorderBrushPointerOver"] = new SolidColorBrush(Colors.Transparent);
        b.Resources["ButtonBorderBrushPressed"] = new SolidColorBrush(Colors.Transparent);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(b, name);
        ToolTipService.SetToolTip(b, name);
        b.Click += (_, _) => click();
        return b;
    }

    private void Paint()
    {
        var t = Theme.Current;
        var sheen = Theme.Argb(t.Sheen);
        var bg = new LinearGradientBrush { StartPoint = new Windows.Foundation.Point(0, 0), EndPoint = new Windows.Foundation.Point(0.55, 0.6) };
        bg.GradientStops.Add(new GradientStop { Color = ColorHelper.FromArgb((byte)(sheen.A / 3), sheen.R, sheen.G, sheen.B), Offset = 0 });
        bg.GradientStops.Add(new GradientStop { Color = ColorHelper.FromArgb(0, sheen.R, sheen.G, sheen.B), Offset = 1 });
        _frame.Background = bg;
        _frame.BorderBrush = Theme.Edge(t.PanelEdge);
        if (_caption is not null)
        {
            _caption.FontFamily = Ui.FontFor(t.Font);
            _caption.Foreground = new SolidColorBrush(Ui.Text);
        }
    }

    public void CenterOnCursorMonitor()
    {
        var (x, y) = User32.CursorPosition();
        var wa = User32.WorkAreaAt(x, y);
        var size = AppWindow.Size;
        AppWindow.Move(new Windows.Graphics.PointInt32(wa.X + (wa.W - size.Width) / 2, wa.Y + (wa.H - size.Height) / 2));
    }

    private bool _animatedIn;

    public void BringToFront()
    {
        if (!_animatedIn)
        {
            _animatedIn = true;
            Surface.Loaded += (_, _) => KyzWheel.App.Wheel.WheelAnimations.WindowIn(Surface);
        }
        if (KyzWheel.App.Wheel.WheelWindow.Passive)
        {
            AppWindow.Show(false);
            return;
        }
        AppWindow.Show(true);
        Activate();
        Foreground.Force(this.GetWindowHandle());
    }

    protected static TextBlock Heading(string text, double size = 20) => new()
    {
        Text = text,
        FontSize = size,
        FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
        Foreground = new SolidColorBrush(ColorHelper.FromArgb(0xF2, 0xFF, 0xFF, 0xFF)),
    };

    protected static TextBlock Muted(string text) => new()
    {
        Text = text,
        FontSize = 12.5,
        TextWrapping = TextWrapping.Wrap,
        Foreground = new SolidColorBrush(ColorHelper.FromArgb(0x99, 0xFF, 0xFF, 0xFF)),
    };

    protected static Border Card(UIElement child) => new()
    {
        Background = new SolidColorBrush(ColorHelper.FromArgb(0x1A, 0xFF, 0xFF, 0xFF)),
        BorderBrush = new SolidColorBrush(ColorHelper.FromArgb(0x1F, 0xFF, 0xFF, 0xFF)),
        BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(12),
        Padding = new Thickness(16),
        Child = child,
    };
}
