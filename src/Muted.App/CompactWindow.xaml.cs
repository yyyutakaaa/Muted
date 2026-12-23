using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using Muted.App.ViewModels;

namespace Muted.App;

public partial class CompactWindow : Window
{
    private const int WindowCorners = 33;
    private const int SmallCorners = 3;

    internal CompactWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        SourceInitialized += (_, _) => ApplyWindowAppearance();
        PositionBottomRight();
    }

    /// <summary>Raised when the panel should disappear into the tray.</summary>
    public event EventHandler? HideRequested;

    private void Window_OnMouseLeftButtonDown(object sender, MouseButtonEventArgs eventArgs)
    {
        if (eventArgs.ChangedButton != MouseButton.Left)
        {
            return;
        }

        try
        {
            DragMove();
        }
        catch (InvalidOperationException)
        {
            // The mouse may already have been released.
        }
    }

    private void HideButton_OnClick(object sender, RoutedEventArgs eventArgs) =>
        HideRequested?.Invoke(this, EventArgs.Empty);

    private void PositionBottomRight()
    {
        var workArea = SystemParameters.WorkArea;
        Left = workArea.Right - Width - 24;
        Top = workArea.Bottom - 210;
    }

    internal void ApplyWindowAppearance()
    {
        var handle = new WindowInteropHelper(this).Handle;
        if (handle != IntPtr.Zero)
        {
            // Slightly rounded, like other small windows. Windows 10 leaves it square.
            var corners = SmallCorners;
            _ = DwmSetWindowAttribute(handle, WindowCorners, ref corners, sizeof(int));
        }
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int valueSize);
}
