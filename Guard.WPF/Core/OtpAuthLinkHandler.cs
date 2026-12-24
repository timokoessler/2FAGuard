using System.Windows;
using Guard.Core;
using Guard.Core.Models;
using Guard.Core.Security;
using Guard.Core.Storage;
using Guard.WPF.Core.Import;
using Guard.WPF.Views.Pages;

namespace Guard.WPF.Core
{
    /// <summary>
    /// Handles otpauth links opened with the app.
    /// </summary>
    internal static class OtpAuthLinkHandler
    {
        private static readonly Queue<string> pendingLinks = new();
        private static bool processing;

        internal static bool IsOtpAuthLink(string value)
        {
            return value.StartsWith("otpauth://", StringComparison.OrdinalIgnoreCase);
        }

        internal static void Enqueue(string link)
        {
            if (IsOtpAuthLink(link) && pendingLinks.Count < 3)
            {
                pendingLinks.Enqueue(link);
            }
        }

        /// <summary>
        /// Does nothing while locked, the links are kept until the next login
        /// </summary>
        internal static async void ProcessPending()
        {
            if (processing)
            {
                return;
            }
            processing = true;

            try
            {
                // During the first setup, the user is logged in before the database exists
                while (pendingLinks.Count > 0 && Auth.IsLoggedIn() && Database.IsInitialized())
                {
                    bool dequeued = false;
                    try
                    {
                        OTPUri otpUri = OTPUriParser.Parse(pendingLinks.Peek());
                        bool confirmed = await Confirm(otpUri);

                        if (!confirmed)
                        {
                            pendingLinks.Dequeue();
                            continue;
                        }

                        // The app could have been locked while the dialog was open
                        if (!Auth.IsLoggedIn() || await TokenManager.GetAllTokens() == null)
                        {
                            break;
                        }

                        pendingLinks.Dequeue();
                        dequeued = true;
                        Add(otpUri);
                    }
                    catch (Exception ex)
                    {
                        if (!dequeued)
                        {
                            pendingLinks.Dequeue();
                        }
                        Log.Logger.Error(
                            "Failed to add token from link: {message} {stacktrace}",
                            ex.Message,
                            ex.StackTrace
                        );
                        await ShowError($"{I18n.GetString("import.failed.content")} {ex.Message}");
                    }
                }
            }
            finally
            {
                processing = false;
            }
        }

        private static async Task<bool> Confirm(OTPUri otpUri)
        {
            string name = string.IsNullOrEmpty(otpUri.Issuer)
                ? $"{otpUri.Account}"
                : $"{otpUri.Issuer} ({otpUri.Account})";

            var result = await new Wpf.Ui.Controls.MessageBox
            {
                Title = I18n.GetString("protocol.title"),
                Content = $"{I18n.GetString("protocol.content")}\n\n{name}",
                PrimaryButtonText = I18n.GetString("protocol.add"),
                CloseButtonText = I18n.GetString("dialog.cancel"),
                MaxWidth = 400,
            }.ShowDialogAsync();

            return result == Wpf.Ui.Controls.MessageBoxResult.Primary;
        }

        private static void Add(OTPUri otpUri)
        {
            DBTOTPToken dbToken = OTPUriParser.ConvertToDBToken(otpUri);
            if (!TokenManager.AddToken(dbToken))
            {
                throw new Exception(I18n.GetString("import.duplicate"));
            }

            MainWindow mainWindow = (MainWindow)Application.Current.MainWindow;

            // Navigating to the already active page would not refresh it
            if (mainWindow.GetActivePage() == nameof(TokenSuccessPage))
            {
                mainWindow.Navigate(typeof(Home));
            }

            NavigationContextManager.CurrentContext["type"] = "added";
            NavigationContextManager.CurrentContext["tokenID"] = dbToken.Id;
            mainWindow.Navigate(typeof(TokenSuccessPage));
        }

        private static async Task ShowError(string message)
        {
            await new Wpf.Ui.Controls.MessageBox
            {
                Title = I18n.GetString("import.failed.title"),
                Content = message,
                CloseButtonText = I18n.GetString("dialog.close"),
                MaxWidth = 400,
            }.ShowDialogAsync();
        }
    }
}
