using Autodesk.Revit.UI;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using System;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;

namespace FORM.Revit
{
    public class FORMConfiguratorPane : Page, IDockablePaneProvider
    {
        private static FORMConfiguratorPane sharedPane;
        private static FORMExternalEventHandler sharedHandler;
        private static ExternalEvent sharedExternalEvent;
        private readonly WebView2 webView;
        private bool webViewReady;

        public FORMConfiguratorPane()
        {
            MinWidth = 400;
            Width = 400;
            webView = new WebView2();
            Content = webView;
            Loaded += OnLoaded;
            webView.CoreWebView2InitializationCompleted += OnWebViewInitialized;
            webView.WebMessageReceived += OnWebMessageReceived;
        }

        internal ExternalEvent ExternalEvent { get; set; }

        internal static void SetSharedInstances(FORMConfiguratorPane pane,
            FORMExternalEventHandler handler, ExternalEvent externalEvent)
        {
            sharedPane = pane;
            sharedHandler = handler;
            sharedExternalEvent = externalEvent;
        }

        internal static void ClearSharedInstances()
        {
            sharedPane = null;
            sharedHandler = null;
            sharedExternalEvent = null;
        }

        public void SetupDockablePane(DockablePaneProviderData data)
        {
            data.FrameworkElement = this;
            data.InitialState = new DockablePaneState
            {
                DockPosition = DockPosition.Right,
                MinimumWidth = 400
            };
        }

        private async void OnLoaded(object sender, RoutedEventArgs e)
        {
            if (webViewReady) return;
            try
            {
                string profileName = typeof(FORMConfiguratorPane).Assembly.GetName().Name;
                string userDataFolder = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "FORM", "WebView2", profileName);
                Directory.CreateDirectory(userDataFolder);
                CoreWebView2Environment environment = await CoreWebView2Environment.CreateAsync(
                    null, userDataFolder, null);
                await webView.EnsureCoreWebView2Async(environment);
                string frontendFolder = "frontend-" + typeof(FORMConfiguratorPane).Assembly.GetName().Version;
                string pagePath = Path.Combine(
                    Path.GetDirectoryName(typeof(FORMConfiguratorPane).Assembly.Location),
                    frontendFolder, "index.html");
                webView.Source = new Uri(pagePath);
            }
            catch (Exception ex)
            {
                TaskDialog.Show("FORM", "The configurator could not start Microsoft WebView2. " + ex.Message);
            }
        }

        private void OnWebViewInitialized(object sender, CoreWebView2InitializationCompletedEventArgs e)
        {
            if (e.IsSuccess && webView.CoreWebView2 != null)
                webViewReady = true;
        }

        private void OnWebMessageReceived(object sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            string message;
            try { message = e.TryGetWebMessageAsString(); }
            catch { return; }

            if (sharedHandler == null || sharedExternalEvent == null) return;

            if (string.Equals(message, "modify-family", StringComparison.Ordinal))
            {
                sharedHandler.RequestModifyFamily();
            }
            else
            {
                string[] parts = message.Split('|');
                if (parts.Length != 6 || !string.Equals(parts[0], "configure", StringComparison.Ordinal)) return;
                double height, length, width;
                bool doorLeft, doorRight;
                if (!double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out height) ||
                    !double.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out length) ||
                    !double.TryParse(parts[3], NumberStyles.Float, CultureInfo.InvariantCulture, out width) ||
                    !bool.TryParse(parts[4], out doorLeft) || !bool.TryParse(parts[5], out doorRight))
                {
                    ReportStatus("La configuración enviada no es válida. Revisa las dimensiones y vuelve a intentarlo.");
                    return;
                }
                sharedHandler.RequestConfigure(height, length, width, doorLeft, doorRight);
            }

            ExternalEventRequest request = sharedExternalEvent.Raise();
            if (request == ExternalEventRequest.Accepted || request == ExternalEventRequest.Pending)
                ReportStatus("Procesando la solicitud en Revit…");
            else
                ReportStatus("Revit está ocupado. Inténtalo cuando termine la operación actual.");
        }

        internal void ReportStatus(string status)
        {
            if (webViewReady && webView.CoreWebView2 != null)
                webView.CoreWebView2.PostWebMessageAsString(status);
        }
    }
}
