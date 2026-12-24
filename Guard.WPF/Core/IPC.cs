using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Windows;
using Guard.Core;
using Guard.Core.Storage;
using Guard.WPF.Core.CliBridge;

namespace Guard.WPF.Core
{
    internal class IPC
    {
        internal static void InitPipeServer()
        {
            MainWindow mainWindow = (MainWindow)Application.Current.MainWindow;

            var pipeServerThread = new Thread(() =>
            {
                NamedPipeServerStream server;
                try
                {
                    server = new NamedPipeServerStream(
                        $"{InstallationContext.GetMutexName()}-Start-Pipe",
                        PipeDirection.InOut,
                        1,
                        PipeTransmissionMode.Byte,
                        PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly
                    );
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    Log.Logger.Error("Failed to create pipe server: {0}", e.Message);
                    return;
                }
                using var pipeServer = server;

                while (true)
                {
                    try
                    {
                        pipeServer.WaitForConnection();
                    }
                    catch (IOException)
                    {
                        pipeServer.Disconnect();
                        continue;
                    }

                    string? link = ReadLink(pipeServer);
                    // When a connection is received, bring the app to the front
                    Application.Current.Dispatcher.Invoke(() =>
                    {
                        MainWindow mainWindow = (MainWindow)Application.Current.MainWindow;
                        mainWindow.Show();
                        mainWindow.WindowState = WindowState.Normal;
                        mainWindow.Activate();

                        // Re-add tray icon if enabled to ensure it's visible (e.g. after a explorer.exe restart)
                        if (SettingsManager.Settings.MinimizeToTray)
                        {
                            mainWindow.RemoveTrayIcon();
                            mainWindow.AddTrayIcon();
                        }

                        if (link != null)
                        {
                            OtpAuthLinkHandler.Enqueue(link);
                            // Not awaited, so the pipe is not blocked by the dialog
                            Application.Current.Dispatcher.InvokeAsync(
                                OtpAuthLinkHandler.ProcessPending
                            );
                        }
                    });
                    pipeServer.Disconnect();
                }
            })
            {
                IsBackground = true,
            };
            pipeServerThread.Start();

            if (RegistrySettings.IsCliDesktopBridgeEnabled())
            {
                CliBridgeServer.Init();
            }
        }

        private static string? ReadLink(NamedPipeServerStream pipeServer)
        {
            try
            {
                using var timeout = new CancellationTokenSource(2000);
                byte[] buffer = new byte[8192];
                int length = 0;
                int read;
                do
                {
                    read = pipeServer
                        .ReadAsync(buffer.AsMemory(length), timeout.Token)
                        .AsTask()
                        .GetAwaiter()
                        .GetResult();
                    length += read;
                } while (read > 0 && length < buffer.Length);

                return length == 0 ? null : Encoding.UTF8.GetString(buffer, 0, length);
            }
            catch (Exception e)
            {
                Log.Logger.Warning("Failed to read from pipe: {0}", e.Message);
                return null;
            }
        }

        internal static bool SendLink(string link)
        {
            try
            {
                using var pipeClient = new NamedPipeClientStream(
                    ".",
                    $"{InstallationContext.GetMutexName()}-Start-Pipe",
                    PipeDirection.InOut,
                    PipeOptions.CurrentUserOnly
                );
                pipeClient.Connect(5000);
                pipeClient.Write(Encoding.UTF8.GetBytes(link));
                pipeClient.WaitForPipeDrain();
                return true;
            }
            catch (Exception e)
            {
                Log.Logger.Error("Failed to send link to existing instance: {0}", e.Message);
                return false;
            }
        }

        internal static bool SendToFront()
        {
            try
            {
                using var pipeClient = new NamedPipeClientStream(
                    ".",
                    $"{InstallationContext.GetMutexName()}-Start-Pipe",
                    PipeDirection.InOut,
                    PipeOptions.CurrentUserOnly
                );
                pipeClient.Connect(1000);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
