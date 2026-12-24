using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using Guard.Core;
using Guard.Core.Models;
using Guard.Core.Security;
using Guard.Core.Storage;
using Guard.WPF.Core;
using Guard.WPF.Core.Icons;
using Guard.WPF.Core.Models;
using Guard.WPF.Core.Security;
using Guard.WPF.Views.Pages;
using Guard.WPF.Views.Pages.Start;
using Wpf.Ui;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;
using Wpf.Ui.Input;
using Wpf.Ui.Tray.Controls;

namespace Guard.WPF
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : FluentWindow
    {
        private readonly ContentDialogService ContentDialogService;
        private IntPtr windowInteropHandle;
        private readonly bool isAutostart;
        private string currentPageName = "";
        public bool SkipApplyRegistrySettings = false;

        public MainWindow(bool autostart)
        {
            if (autostart)
            {
                isAutostart = true;
                WindowState = WindowState.Minimized;
            }

            InitializeComponent();
            Loaded += (s, e) => OnWindowLoaded();
            ContentRendered += (s, e) => ApplyTheme(SettingsManager.Settings.Theme);

            RootNavigation.Navigated += OnNavigated;
            ContentDialogService = new ContentDialogService();
            RootNavigation.Navigating += (s, e) =>
                RootNavigation.IsBackButtonVisible = NavigationViewBackButtonVisible.Collapsed;

            AppDomain.CurrentDomain.UnhandledException += new UnhandledExceptionEventHandler(
                ExceptionHandler.OnUnhandledException
            );

            Core.EventManager.UpdateAvailable += OnUpdateAvailable;

            SessionSwitchEvent.Register(this);

            IPC.InitPipeServer();
            SetAnimationFPS();
        }

        private void OnWindowLoaded()
        {
            ContentDialogService.SetDialogHost(RootContentDialogHost);
            HideNavigation();

            windowInteropHandle = (new WindowInteropHelper(this)).Handle;

            ApplyScreenRecordingSetting();

            SimpleIconsManager.LoadIcons();

            CheckWindowSizeAndPosition();

            if (SettingsManager.Settings.MinimizeToTray)
            {
                AddTrayIcon();
            }

            if (!Auth.FileExists())
            {
                FullContentFrame.Content = new Welcome();
            }
            else
            {
                FullContentFrame.Content = new Login(!isAutostart);
            }

            CheckLocalTime();

            this.SizeChanged += OnSizeChanged;
        }

        internal void ApplyTheme(ThemeSetting theme)
        {
            if (theme == ThemeSetting.System)
            {
                SystemThemeWatcher.Watch(this);
                ApplicationTheme appTheme =
                    ApplicationThemeManager.GetSystemTheme() == SystemTheme.Dark
                        ? ApplicationTheme.Dark
                        : ApplicationTheme.Light;
                if (ApplicationThemeManager.GetAppTheme() != appTheme)
                {
                    ApplicationThemeManager.Apply(appTheme);
                }
            }
            else if (theme == ThemeSetting.Dark)
            {
                SystemThemeWatcher.UnWatch(this);
                if (ApplicationThemeManager.GetAppTheme() != ApplicationTheme.Dark)
                {
                    ApplicationThemeManager.Apply(ApplicationTheme.Dark);
                }
            }
            else
            {
                SystemThemeWatcher.UnWatch(this);
                if (ApplicationThemeManager.GetAppTheme() != ApplicationTheme.Light)
                {
                    ApplicationThemeManager.Apply(ApplicationTheme.Light);
                }
            }
            this.WindowBackdropType = WindowBackdropType.Mica;
            if (Environment.OSVersion.Version.Build > 22621)
            {
                WindowBackdrop.RemoveBackground(this);
            }
        }

        private void OnNavigated(object sender, NavigatedEventArgs e)
        {
            if (sender is not NavigationView)
            {
                return;
            }
            currentPageName = e.Page.GetType().Name;
            UpdatePageTitle(currentPageName.ToLowerInvariant());

            // Navigation pages are only used after login
            Dispatcher.InvokeAsync(OtpAuthLinkHandler.ProcessPending);
        }

        /// <summary>
        /// Set the title of the current page to the localized string of the given page name
        /// </summary>
        /// <param name="pageName"></param>
        internal void UpdatePageTitle(string pageName)
        {
            if (PageHasNoTitle(pageName))
            {
                PageTitle.Text = string.Empty;
                return;
            }
            PageTitle.Text = I18n.GetString("page." + pageName);
        }

        private bool PageHasNoTitle(string pageName)
        {
            return pageName == "updatepage";
        }

        /// <summary>
        /// Set the title of the current page to the given string
        /// </summary>
        /// <param name="title"></param>
        internal void SetPageTitle(string title)
        {
            PageTitle.Text = title;
        }

        internal void Navigate(Type page, bool enableBackButton = false)
        {
            if (!enableBackButton)
            {
                RootNavigation.ClearJournal();
            }
            RootNavigation.Navigate(page);
            RootNavigation.IsBackButtonVisible = enableBackButton
                ? NavigationViewBackButtonVisible.Visible
                : NavigationViewBackButtonVisible.Collapsed;
        }

        private void ToggleThemeClicked(object sender, System.Windows.RoutedEventArgs e)
        {
            ThemeSetting targetTheme =
                ApplicationThemeManager.GetAppTheme() == ApplicationTheme.Dark
                    ? ThemeSetting.Light
                    : ThemeSetting.Dark;

            ApplyTheme(targetTheme);
            SettingsManager.Settings.Theme = targetTheme;
            Core.EventManager.EmitAppThemeChanged(
                targetTheme,
                Core.EventManager.AppThemeChangedEventArgs.EventSource.Navigation
            );
            _ = SettingsManager.Save();
        }

        private void NavLockClicked(object sender, RoutedEventArgs e)
        {
            Logout();
        }

        internal void Logout()
        {
            SkipApplyRegistrySettings = true;
            Navigate(typeof(Blank));
            RootNavigation.ClearJournal();
            HideNavigation();
            InactivityDetector.Stop();
            Auth.Logout();
            TokenManager.ClearTokens();
            FullContentFrame.Visibility = Visibility.Visible;
            FullContentFrame.Content = new Login(false);
        }

        internal ContentDialogService GetContentDialogService()
        {
            return ContentDialogService;
        }

        internal void ClearFullContentFrame()
        {
            FullContentFrame.Content = null;
            while (FullContentFrame.CanGoBack)
            {
                FullContentFrame.RemoveBackEntry();
            }
            FullContentFrame.Visibility = Visibility.Collapsed;
        }

        internal void HideNavigation()
        {
            RootNavigation.Visibility = Visibility.Collapsed;
        }

        internal void ShowNavigation()
        {
            if (!Auth.IsLoginEnabled())
            {
                NavLock.Visibility = Visibility.Collapsed;
            }
            RootNavigation.Visibility = Visibility.Visible;
        }

        internal string GetActivePage()
        {
            return currentPageName;
        }

        internal ContentDialogHost GetRootContentDialogHost()
        {
            return RootContentDialogHost;
        }

        internal void AllowScreenRecording(bool allow)
        {
            if (allow)
            {
                _ = NativeWindow.SetWindowDisplayAffinity(windowInteropHandle, 0);
            }
            else
            {
                _ = NativeWindow.SetWindowDisplayAffinity(windowInteropHandle, 1);
            }
        }

        private static async void CheckLocalTime()
        {
            TimeSpan offset = await Time.GetLocalUTCTimeOffset();
            if (offset.TotalSeconds > 10 || offset.TotalSeconds < -10)
            {
                var uiMessageBox = new Wpf.Ui.Controls.MessageBox
                {
                    Title = I18n.GetString("error.time.title"),
                    Content = I18n.GetString("error.time.content"),
                    MaxWidth = 400,
                    CloseButtonText = I18n.GetString("dialog.close"),
                };

                _ = await uiMessageBox.ShowDialogAsync();
            }
        }

        internal void AddTrayIcon()
        {
            BitmapImage trayIconImage = new();
            trayIconImage.BeginInit();
            trayIconImage.UriSource = new("pack://application:,,,/Assets/logo-tray.png");
            trayIconImage.EndInit();

            NotifyIcon trayIcon = new()
            {
                FocusOnLeftClick = false,
                Icon = trayIconImage,
                ToolTip = "2FAGuard",
                MenuOnRightClick = true,
                Menu = new ContextMenu
                {
                    Items =
                    {
                        new Wpf.Ui.Controls.MenuItem
                        {
                            Header = I18n.GetString("i.tray.exit"),
                            Command = new RelayCommand<object>(Tray_Exit_Click),
                        },
                    },
                },
            };
            trayIcon.LeftClick += Tray_Open_Click;
            if (Auth.IsLoginEnabled())
            {
                trayIcon.Menu.Items.Insert(
                    0,
                    new Wpf.Ui.Controls.MenuItem
                    {
                        Header = I18n.GetString("i.tray.lock"),
                        Command = new RelayCommand<object>(Tray_Lock_Click),
                    }
                );
            }
            RootGrid.Children.Add(trayIcon);
        }

        internal void RemoveTrayIcon()
        {
            NotifyIcon? trayIcon = RootGrid.Children.OfType<NotifyIcon>().FirstOrDefault();
            if (trayIcon != null)
            {
                RootGrid.Children.Remove(trayIcon);
                trayIcon.Unregister();
                trayIcon.Dispose();
            }
        }

        private void Tray_Exit_Click(object? sender)
        {
            Application.Current.Shutdown();
        }

        private void Tray_Lock_Click(object? sender)
        {
            Logout();
        }

        private void Tray_Open_Click([NotNull] NotifyIcon sender, RoutedEventArgs e)
        {
            Show();
            WindowState = WindowState.Normal;
        }

        protected override void OnStateChanged(EventArgs e)
        {
            if (SettingsManager.Settings.MinimizeToTray)
            {
                if (WindowState == WindowState.Minimized)
                {
                    Hide();
                }
            }

            base.OnStateChanged(e);
        }

        protected override void OnClosing(CancelEventArgs e)
        {
            if (SettingsManager.Settings.MinimizeToTray)
            {
                e.Cancel = true;
                WindowState = WindowState.Minimized;
                Hide();
            }
            if (SettingsManager.Settings.RestoreWindowPlacement)
            {
                WindowPlacement.SavePlacement(this);
            }

            base.OnClosing(e);
        }

        internal void MinimizeWindow()
        {
            WindowStyle tempStyle = WindowStyle;
            WindowStyle = WindowStyle.None;
            WindowState = WindowState.Minimized;
            WindowStyle = tempStyle;
        }

        internal void RestoreWindow()
        {
            WindowState = WindowState.Normal;
        }

        internal IntPtr GetWindowHandle()
        {
            return windowInteropHandle;
        }

        private void CheckWindowSizeAndPosition()
        {
            try
            {
                if (Left < 0)
                {
                    Left = 0;
                }
                if (Top < 0)
                {
                    Top = 0;
                }
                int screenWidth = (int)SystemParameters.WorkArea.Width;
                int screenHeight = (int)SystemParameters.WorkArea.Height;
                if (Left + Width > screenWidth)
                {
                    Width = screenWidth - Left;
                }
                if (Top + Height > screenHeight)
                {
                    Height = screenHeight - Top;
                }
            }
            catch (Exception e)
            {
                Log.Logger.Warning(
                    "Failed to check window size and position: {Exception}",
                    e.Message
                );
            }
        }

        private static void SetAnimationFPS()
        {
            try
            {
                // Update the FPS of the animations to reduce CPU usage
                Timeline.DesiredFrameRateProperty.OverrideMetadata(
                    typeof(Timeline),
                    new FrameworkPropertyMetadata { DefaultValue = 20 }
                );
            }
            catch (Exception e)
            {
                Log.Logger.Error("Failed to set animation FPS: {Exception}", e.Message);
            }
        }

        private void OnSizeChanged(object sender, SizeChangedEventArgs e)
        {
            const double HideNavElementTitlesThreshold = 800;
            const double HidePageTitleThreshold = 600;

            if (HomeNavigationItem != null)
            {
                if (ActualWidth < HideNavElementTitlesThreshold)
                {
                    HomeNavigationItem.Content = null;
                }
                else
                {
                    HomeNavigationItem.SetResourceReference(ContentProperty, "i.page.home");
                }
            }
            if (AddNavigationItem != null)
            {
                if (ActualWidth < HideNavElementTitlesThreshold)
                {
                    AddNavigationItem.Content = null;
                }
                else
                {
                    AddNavigationItem.SetResourceReference(ContentProperty, "i.nav.add");
                }
            }
            if (SettingsNavigationItem != null)
            {
                if (ActualWidth < HideNavElementTitlesThreshold)
                {
                    SettingsNavigationItem.Content = null;
                }
                else
                {
                    SettingsNavigationItem.SetResourceReference(ContentProperty, "i.page.settings");
                }
            }

            if (PageTitle != null)
            {
                if (ActualWidth < HidePageTitleThreshold)
                {
                    PageTitle.Visibility = Visibility.Collapsed;
                }
                else
                {
                    PageTitle.Visibility = Visibility.Visible;
                }
            }

            Core.EventManager.EmitWindowSizeChanged(ActualWidth, ActualHeight);
        }

        private void OnUpdateAvailable(object? sender, UpdateInfo updateInfo)
        {
            Navigate(typeof(UpdatePage), false);
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            if (SettingsManager.Settings.RestoreWindowPlacement)
            {
                WindowPlacement.ApplyPlacement(this);
            }
        }

        private void ApplyScreenRecordingSetting()
        {
            if (RegistrySettings.DisableScreenRecordingProtection())
            {
                AllowScreenRecording(true);
                return;
            }

            if (SettingsManager.Settings.PreventRecording)
            {
                AllowScreenRecording(!SettingsManager.Settings.PreventRecording);
            }
        }
    }
}
