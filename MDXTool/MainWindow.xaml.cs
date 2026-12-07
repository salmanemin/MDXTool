using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Navigation;
using MDXTool.Services;

namespace MDXTool
{
    public partial class MainWindow : Window
    {
        private readonly AdbService _adbService = new();
        private readonly CancellationTokenSource _shutdown = new();
        private bool _isBusy;
        private string? _connectedDevice;

        public MainWindow()
        {
            InitializeComponent();
            Closed += (_, _) => _shutdown.Cancel();
            Loaded += async (_, _) => await InitializeAsync();
        }

        private async Task InitializeAsync()
        {
            if (!_adbService.IsAvailable)
            {
                AdbStatus.Text = $"ADB is not bundled. Expected: {_adbService.AdbPath}";
                AdbStatus.Foreground = Brushes.OrangeRed;
                Log("Bundled ADB is unavailable. Add the official Windows platform-tools files to platform-tools.");
                return;
            }

            AdbStatus.Text = $"Ready · {_adbService.AdbPath}";
            AdbStatus.Foreground = Brushes.LightGreen;
            Log("MDX Tool initialized with bundled ADB.");
            Log("Connect a device, then select Scan devices.");
        await RefreshDeviceAsync();
        }

        private void Log(string message)
        {
            TerminalOutput.AppendText($"[{DateTime.Now:HH:mm:ss}] {message}{Environment.NewLine}");
            TerminalOutput.ScrollToEnd();
        }

        private async Task<AdbCommandResult?> RunAdbAsync(params string[] arguments)
        {
            Log("> adb " + string.Join(" ", arguments));
            AdbCommandResult result = await _adbService.RunAsync(arguments, cancellationToken: _shutdown.Token);

            if (!string.IsNullOrWhiteSpace(result.StandardOutput))
            {
                Log(result.StandardOutput.TrimEnd());
            }

            if (!string.IsNullOrWhiteSpace(result.StandardError))
            {
                Log("ERROR: " + result.StandardError.TrimEnd());
            }

            if (result.TimedOut)
            {
                Log("ERROR: ADB timed out after 15 seconds.");
            }
            else
            {
                Log($"Exit code: {result.ExitCode}");
            }

            return result;
        }

        private async Task<bool> RefreshDeviceAsync()
        {
            AdbCommandResult? result = await RunAdbAsync("devices");
            if (result is null || !result.Succeeded)
            {
                SetDisconnected("ADB could not query devices.", "Check the bundled platform-tools files and operation log.");
                return false;
            }

            var devices = result.StandardOutput
                .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
                .Select(line => line.Trim())
                .Where(line => !line.StartsWith("List of devices", StringComparison.OrdinalIgnoreCase))
                .Select(line => line.Split(['\t', ' '], StringSplitOptions.RemoveEmptyEntries))
                .Where(parts => parts.Length >= 2)
                .Select(parts => new AdbDevice(parts[0], parts[1]))
                .ToArray();

            AdbDevice? authorized = devices.FirstOrDefault(device => device.IsAuthorized);
            if (authorized is not null)
            {
                _connectedDevice = authorized.Serial;
                DeviceStatus.Text = $"Connected · {_connectedDevice}";
                DeviceHint.Text = "Authorized and ready for ADB operations.";
                DeviceStatus.Foreground = Brushes.LightGreen;
                Log($"Authorized device found: {_connectedDevice}");
                return true;
            }

            AdbDevice? unavailable = devices.FirstOrDefault();
            _connectedDevice = null;
            if (unavailable is not null)
            {
                string state = unavailable.State.Equals("unauthorized", StringComparison.OrdinalIgnoreCase)
                    ? "Unauthorized"
                    : unavailable.State.Equals("offline", StringComparison.OrdinalIgnoreCase)
                        ? "Offline"
                        : unavailable.State;
                SetDisconnected($"Device {state.ToLowerInvariant()}", "Unlock the device and accept the USB debugging prompt.");
                Log($"Device {unavailable.Serial} is {unavailable.State}; an authorized device is required.");
            }
            else
            {
                SetDisconnected("No device connected", "Connect an Android device with USB debugging enabled.");
                Log("No connected Android devices found.");
            }

            return false;
        }

        private void SetDisconnected(string status, string hint)
        {
            DeviceStatus.Text = status;
            DeviceHint.Text = hint;
            DeviceStatus.Foreground = Brushes.Orange;
        }

        private async Task ExecuteAsync(string operation, Func<Task> action)
        {
            if (_isBusy)
            {
                return;
            }

            _isBusy = true;
            ScanButton.IsEnabled = false;
            OperationStatus.Text = $"● {operation.ToUpperInvariant()}…";
            OperationStatus.Foreground = Brushes.Gold;
            try
            {
                await action();
                OperationStatus.Text = "● READY";
                OperationStatus.Foreground = Brushes.LightGreen;
            }
            catch (OperationCanceledException)
            {
                Log("Operation cancelled.");
                OperationStatus.Text = "● CANCELLED";
                OperationStatus.Foreground = Brushes.Orange;
            }
            catch (Exception exception)
            {
                Log("ERROR: " + exception.Message);
                OperationStatus.Text = "● OPERATION FAILED";
                OperationStatus.Foreground = Brushes.OrangeRed;
            }
            finally
            {
                _isBusy = false;
                ScanButton.IsEnabled = true;
            }
        }

        private async void ScanADB_Click(object sender, RoutedEventArgs e) =>
            await ExecuteAsync("Scanning", async () =>
            {
                Log("Scanning for Android devices...");
                await RefreshDeviceAsync();
            });

        private async void ReadInfo_Click(object sender, RoutedEventArgs e) =>
            await ExecuteAsync("Reading device info", async () =>
            {
                if (!await RefreshDeviceAsync()) return;
                Log($"Reading information from {_connectedDevice}...");
                string[] properties = [
                    "ro.product.model", "ro.product.manufacturer", "ro.build.version.release",
                    "ro.build.version.sdk", "ro.product.device", "ro.serialno"];
                foreach (string property in properties)
                {
                    AdbCommandResult? result = await RunAdbAsync("shell", "getprop", property);
                    if (result is { Succeeded: true } && !string.IsNullOrWhiteSpace(result.StandardOutput))
                    {
                        Log($"{property}: {result.StandardOutput.Trim()}");
                    }
                }
            });

        private async void Restart_Click(object sender, RoutedEventArgs e) =>
            await ExecuteAsync("Restarting", async () =>
            {
                if (!await RefreshDeviceAsync()) return;
                await RunAdbAsync("reboot");
            });

        private async void PowerOff_Click(object sender, RoutedEventArgs e) =>
            await ExecuteAsync("Powering off", async () =>
            {
                if (!await RefreshDeviceAsync()) return;
                if (MessageBox.Show("Power off the connected Android device?", "MDX Tool", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
                    return;
                await RunAdbAsync("shell", "reboot", "-p");
            });

        private async void DownloadMode_Click(object sender, RoutedEventArgs e) =>
            await ExecuteAsync("Entering download mode", async () =>
            {
                if (!await RefreshDeviceAsync()) return;
                if (MessageBox.Show("Restart the device into Samsung Download Mode?", "MDX Tool", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
                    return;
                await RunAdbAsync("reboot", "download");
            });

        private void ClearTerminal_Click(object sender, RoutedEventArgs e)
        {
            TerminalOutput.Clear();
            Log("Operation log cleared.");
        }

        private void DeveloperLink_RequestNavigate(object sender, RequestNavigateEventArgs e)
        {
            Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri)
            {
                UseShellExecute = true
            });
            e.Handled = true;
        }
    }
}