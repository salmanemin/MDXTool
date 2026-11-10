using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;

namespace MDXTool
{
    public partial class MainWindow : Window
    {
        private string? ConnectedDevice;

        public MainWindow()
        {
            InitializeComponent();

            Log("MDX Tool initialized.");
            Log("Waiting for device connection...");
        }

        // TERMINAL LOG
        private void Log(string message)
        {
            Dispatcher.Invoke(() =>
            {
                TerminalOutput.AppendText(
                    $"[{DateTime.Now:HH:mm:ss}] {message}\n"
                );

                TerminalOutput.ScrollToEnd();
            });
        }

        // FIND ADB
        private string GetAdbPath()
        {
            string localAdb = Path.Combine(
                AppDomain.CurrentDomain.BaseDirectory,
                "platform-tools",
                "adb.exe"
            );

            if (File.Exists(localAdb))
                return localAdb;

            return "adb.exe";
        }

        // EXECUTE ADB COMMAND
        private async Task<string> RunAdbAsync(params string[] arguments)
        {
            string adbPath = GetAdbPath();

            var startInfo = new ProcessStartInfo
            {
                FileName = adbPath,
                WorkingDirectory = AppDomain.CurrentDomain.BaseDirectory,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            foreach (string argument in arguments)
            {
                startInfo.ArgumentList.Add(argument);
            }

            using Process process = new Process
            {
                StartInfo = startInfo
            };

            Log("> adb " + string.Join(" ", arguments));

            process.Start();

            Task<string> outputTask =
                process.StandardOutput.ReadToEndAsync();

            Task<string> errorTask =
                process.StandardError.ReadToEndAsync();

            await process.WaitForExitAsync();

            string output = await outputTask;
            string error = await errorTask;

            if (!string.IsNullOrWhiteSpace(output))
                Log(output.Trim());

            if (!string.IsNullOrWhiteSpace(error))
                Log("ERROR: " + error.Trim());

            Log($"Exit code: {process.ExitCode}");

            return output;
        }

        // CHECK CONNECTED DEVICE
        private async Task<bool> CheckDeviceAsync()
        {
            Log("Checking connected devices...");

            string output = await RunAdbAsync("devices");

            var deviceLine = output
                .Split('\n')
                .Select(line => line.Trim())
                .FirstOrDefault(line =>
                    line.EndsWith("\tdevice") ||
                    line.EndsWith(" device"));

            if (deviceLine == null)
            {
                ConnectedDevice = null;

                DeviceStatus.Text = "No authorized device detected";
                DeviceStatus.Foreground = Brushes.OrangeRed;

                Log("No authorized ADB device found.");

                return false;
            }

            ConnectedDevice = deviceLine.Split(
                new[] { '\t', ' ' },
                StringSplitOptions.RemoveEmptyEntries
            )[0];

            DeviceStatus.Text = "Connected: " + ConnectedDevice;
            DeviceStatus.Foreground = Brushes.LightGreen;

            Log("Device connected: " + ConnectedDevice);

            return true;
        }

        // ADB SCANNER
        private async void ScanADB_Click(
            object sender,
            RoutedEventArgs e)
        {
            Log("Starting ADB scan...");

            await CheckDeviceAsync();
        }

        // READ DEVICE INFO
        private async void ReadInfo_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (!await CheckDeviceAsync())
                return;

            Log("Reading device information...");

            string[] properties =
            {
                "ro.product.model",
                "ro.product.manufacturer",
                "ro.build.version.release",
                "ro.build.version.sdk",
                "ro.product.device",
                "ro.serialno"
            };

            foreach (string property in properties)
            {
                Log(property + ":");

                await RunAdbAsync(
                    "shell",
                    "getprop",
                    property
                );
            }

            Log("Device information read completed.");
        }

        // RESTART
        private async void Restart_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (!await CheckDeviceAsync())
                return;

            Log("Restarting device...");

            await RunAdbAsync("reboot");
        }

        // POWER OFF
        private async void PowerOff_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (!await CheckDeviceAsync())
                return;

            MessageBoxResult result = MessageBox.Show(
                "Are you sure you want to power off the device?",
                "MDX Tool",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning
            );

            if (result != MessageBoxResult.Yes)
                return;

            Log("Sending power off command...");

            await RunAdbAsync(
                "shell",
                "reboot",
                "-p"
            );
        }

        // SAMSUNG DOWNLOAD MODE
        private async void DownloadMode_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (!await CheckDeviceAsync())
                return;

            MessageBoxResult result = MessageBox.Show(
                "Restart the device into Samsung Download Mode?",
                "MDX Tool",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning
            );

            if (result != MessageBoxResult.Yes)
                return;

            Log("Requesting Download Mode...");

            await RunAdbAsync(
                "reboot",
                "download"
            );
        }

        // MEDIATEK BROM
        private void DetectBrom_Click(
            object sender,
            RoutedEventArgs e)
        {
            Log("MediaTek BROM detection is not implemented yet.");
            Log("USB detection support will be added in a future update.");
        }

        // MEDIATEK PRELOADER
        private void DetectPreloader_Click(
            object sender,
            RoutedEventArgs e)
        {
            Log("MediaTek Preloader detection is not implemented yet.");
            Log("USB detection support will be added in a future update.");
        }

        // CLEAR TERMINAL
        private void ClearTerminal_Click(
            object sender,
            RoutedEventArgs e)
        {
            TerminalOutput.Clear();

            Log("Terminal cleared.");
        }
    }
}