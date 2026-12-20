using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Input;

namespace NothingX
{
    public partial class MainWindow : Window
    {
        private Services.TrayService? _trayService;
        private bool _forceExit;
        private bool _isDraggingUltraBass;
        private int _lastUltraBassDragLevel = -1;
        private int _lastUltraBassImmediateLevel = -1;

        public MainWindow()
        {
            InitializeComponent();

            var settings = Models.AppSettings.Load();
            if (!double.IsNaN(settings.WindowTop) && !double.IsNaN(settings.WindowLeft))
            {
                WindowStartupLocation = WindowStartupLocation.Manual;
                Top = Math.Max(0, settings.WindowTop);
                Left = Math.Max(0, settings.WindowLeft);
                Width = Math.Max(MinWidth, settings.WindowWidth);
                Height = Math.Max(MinHeight, settings.WindowHeight);
                WindowState = settings.WindowState;
            }

            if (DataContext is ViewModels.MainViewModel vm)
            {
                try
                {
                    _trayService = new Services.TrayService(
                        vm,
                        restoreWindow: RestoreFromTray,
                        exitApp: ExitApplication);
                }
                catch { }
            }
        }

        private void RestoreFromTray()
        {
            Show();
            if (WindowState == WindowState.Minimized)
                WindowState = WindowState.Normal;
            Activate();
            Topmost = true;
            Topmost = false;
            Focus();
        }

        private void ExitApplication()
        {
            _forceExit = true;
            Close();
        }

        protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            if (!_forceExit && DataContext is ViewModels.MainViewModel vm && vm.MinimizeToTray)
            {
                e.Cancel = true;
                Hide();
                return;
            }

            var existing = Models.AppSettings.Load();
            existing.WindowState = WindowState;
            existing.WindowTop = Top;
            existing.WindowLeft = Left;
            existing.WindowWidth = Width;
            existing.WindowHeight = Height;

            if (WindowState == WindowState.Maximized)
            {
                existing.WindowTop = RestoreBounds.Top;
                existing.WindowLeft = RestoreBounds.Left;
                existing.WindowWidth = RestoreBounds.Width;
                existing.WindowHeight = RestoreBounds.Height;
            }

            existing.Save();
            _trayService?.Dispose();
            _trayService = null;

            if (DataContext is IDisposable disposable)
                disposable.Dispose();

            base.OnClosing(e);
        }

        private void MinimizeButton_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

        private void MaximizeButton_Click(object sender, RoutedEventArgs e) =>
            WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

        private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();

        private static int ComputeUltraBassLevel(FrameworkElement track, Point pos)
        {
            double width = track.ActualWidth;
            if (width <= 0) return 1;
            double ratio = Math.Clamp(pos.X / width, 0.0, 0.9999);
            return Math.Clamp((int)Math.Floor(ratio * 5.0) + 1, 1, 5);
        }

        private void UltraBassTrack_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (sender is not FrameworkElement track || DataContext is not ViewModels.MainViewModel vm) return;
            if (!vm.Device.IsConnected) return;

            track.Focus();
            _isDraggingUltraBass = true;
            track.CaptureMouse();

            int level = ComputeUltraBassLevel(track, e.GetPosition(track));
            _lastUltraBassDragLevel = level;
            _lastUltraBassImmediateLevel = level;
            vm.SetUltraBassLevelInteractive(level, immediate: true);
            e.Handled = true;
        }

        private void UltraBassTrack_MouseMove(object sender, MouseEventArgs e)
        {
            if (!_isDraggingUltraBass) return;
            if (e.LeftButton != MouseButtonState.Pressed)
            {
                _isDraggingUltraBass = false;
                if (sender is FrameworkElement el && el.IsMouseCaptured) el.ReleaseMouseCapture();
                return;
            }
            if (sender is not FrameworkElement track || DataContext is not ViewModels.MainViewModel vm) return;

            int level = ComputeUltraBassLevel(track, e.GetPosition(track));
            if (level != _lastUltraBassDragLevel)
            {
                _lastUltraBassDragLevel = level;
                vm.SetUltraBassLevelInteractive(level, immediate: false);
            }
        }

        private void UltraBassTrack_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (!_isDraggingUltraBass) return;
            _isDraggingUltraBass = false;

            if (sender is FrameworkElement track)
            {
                if (track.IsMouseCaptured) track.ReleaseMouseCapture();
                if (DataContext is ViewModels.MainViewModel vm)
                {
                    int level = ComputeUltraBassLevel(track, e.GetPosition(track));
                    if (level != _lastUltraBassImmediateLevel)
                    {
                        _lastUltraBassImmediateLevel = level;
                        vm.SetUltraBassLevelInteractive(level, immediate: true);
                    }
                }
            }
            e.Handled = true;
        }

        private void UltraBassTrack_LostMouseCapture(object sender, MouseEventArgs e)
        {
            if (_isDraggingUltraBass && DataContext is ViewModels.MainViewModel vm && _lastUltraBassDragLevel >= 1 && _lastUltraBassDragLevel != _lastUltraBassImmediateLevel)
            {
                _lastUltraBassImmediateLevel = _lastUltraBassDragLevel;
                vm.SetUltraBassLevelInteractive(_lastUltraBassDragLevel, immediate: true);
            }
            _isDraggingUltraBass = false;
        }

        private void UltraBassTrack_KeyDown(object sender, KeyEventArgs e)
        {
            if (DataContext is not ViewModels.MainViewModel vm || !vm.Device.IsConnected) return;
            int current = Math.Clamp(vm.Device.UltraBassLevel, 1, 5);
            if (e.Key is Key.Right or Key.Up)
            {
                vm.SetUltraBassLevelInteractive(Math.Min(5, current + 1), immediate: true);
                e.Handled = true;
            }
            else if (e.Key is Key.Left or Key.Down)
            {
                vm.SetUltraBassLevelInteractive(Math.Max(1, current - 1), immediate: true);
                e.Handled = true;
            }
        }
    }

    public class BooleanToVisibilityConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
            => value is bool b && b ? Visibility.Visible : Visibility.Collapsed;

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => throw new NotImplementedException();
    }

    public class InverseBooleanConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            bool result = !(value is bool b && b);
            if (targetType == typeof(Visibility))
            {
                if (parameter as string == "Hidden")
                    return result ? Visibility.Visible : Visibility.Hidden;
                return result ? Visibility.Visible : Visibility.Collapsed;
            }
            return result;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => value is bool b && !b;
    }

    public class NonEmptyStringToVisibilityConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
            => value is string s && !string.IsNullOrWhiteSpace(s) ? Visibility.Visible : Visibility.Collapsed;

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => throw new NotImplementedException();
    }

    public class EmptyStringToVisibilityConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
            => value is string s && !string.IsNullOrWhiteSpace(s) ? Visibility.Collapsed : Visibility.Visible;

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => throw new NotImplementedException();
    }

    public class EnumToBooleanConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value == null || parameter == null) return false;
            if (value is int intVal && int.TryParse(parameter.ToString(), out int intParam))
                return intVal == intParam;
            return string.Equals(value.ToString(), parameter.ToString(), StringComparison.OrdinalIgnoreCase);
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is bool b && b && parameter != null)
            {
                if (targetType == typeof(int) && int.TryParse(parameter.ToString(), out int intParam))
                    return intParam;
                return Enum.Parse(targetType, parameter.ToString()!, ignoreCase: true);
            }
            return Binding.DoNothing;
        }
    }

    public class EnumToVisibilityConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value == null || parameter == null) return Visibility.Collapsed;
            return string.Equals(value.ToString(), parameter.ToString(), StringComparison.OrdinalIgnoreCase)
                ? Visibility.Visible
                : Visibility.Collapsed;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => throw new NotImplementedException();
    }

    public class InverseEnumToVisibilityConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value == null || parameter == null) return Visibility.Visible;
            return string.Equals(value.ToString(), parameter.ToString(), StringComparison.OrdinalIgnoreCase)
                ? Visibility.Collapsed
                : Visibility.Visible;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => throw new NotImplementedException();
    }

    public class BatteryToBarWidthConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            double pct = value is int i ? Math.Clamp(i, 0, 100) : 0;
            double max = parameter != null && double.TryParse(parameter.ToString(), out double m) ? m : 64;
            return pct / 100.0 * max;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => throw new NotImplementedException();
    }

    public class SafeImageSourceConverter : IValueConverter
    {
        public object? Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is string url && !string.IsNullOrWhiteSpace(url))
            {
                try
                {
                    var bmp = new System.Windows.Media.Imaging.BitmapImage();
                    bmp.BeginInit();
                    bmp.UriSource = new Uri(url, UriKind.Absolute);
                    bmp.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
                    bmp.EndInit();
                    return bmp;
                }
                catch
                {
                    return null;
                }
            }
            return null;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => throw new NotImplementedException();
    }

    public class LevelAtLeastConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            int level = value is int i ? i : 0;
            int threshold = parameter != null && int.TryParse(parameter.ToString(), out int t) ? t : 1;
            bool result = level >= threshold;
            if (targetType == typeof(Visibility))
                return result ? Visibility.Visible : Visibility.Collapsed;
            return result;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => throw new NotImplementedException();
    }

    public class BoolToOpacityConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            bool active = value is bool b && b;
            double dim = parameter != null && double.TryParse(parameter.ToString(), CultureInfo.InvariantCulture, out double d) ? d : 0.36;
            return active ? 1.0 : dim;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => throw new NotImplementedException();
    }
}
