using Autodesk.Revit.UI;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using System;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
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
        private bool pageReady;
        private string pendingEditor;

        public FORMConfiguratorPane()
        {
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

        internal static FORMExternalEventHandler SharedHandler { get { return sharedHandler; } }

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
                MinimumWidth = 720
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

        private async void OnWebMessageReceived(object sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            string message;
            try { message = e.TryGetWebMessageAsString(); }
            catch { return; }

            if (string.Equals(message, "ready", StringComparison.Ordinal))
            {
                pageReady = true;
                if (pendingEditor != null) ShowEditor(pendingEditor);
                return;
            }

            if (sharedHandler == null || sharedExternalEvent == null) return;

            if (string.Equals(message, "check-update", StringComparison.Ordinal))
            {
                try
                {
                    string latest = await Task.Run(() => FamilyLibrary.FromConfig().GetLatestVersion());
                    if (sharedHandler == null || sharedExternalEvent == null) return;
                    sharedHandler.RequestUpdateCheck(latest);
                    sharedExternalEvent.Raise();
                }
                catch (Exception)
                {
                    // Without access to the library the button stays as it was; the rest of the panel still works.
                }
                return;
            }

            try
            {
                PendingRequest pending = ParseRequest(message);
                if (pending == null) return;

                bool usesLibrary = pending.Kind != PendingRequestKind.EditObject &&
                    pending.Kind != PendingRequestKind.UpdateObject;
                if (usesLibrary)
                {
                    // Downloads run off the Revit thread so that Revit stays responsive.
                    ReportStatus("Procesando: consultando la biblioteca de familias…");
                    await Task.Run(() => ResolveFamily(pending));
                }

                if (sharedHandler == null || sharedExternalEvent == null) return;
                sharedHandler.Request(pending);
                ExternalEventRequest request = sharedExternalEvent.Raise();
                if (request == ExternalEventRequest.Accepted || request == ExternalEventRequest.Pending)
                    ReportStatus(pending.Kind == PendingRequestKind.EditObject
                        ? "Procesando: selecciona en Revit el módulo que quieres modificar. Esc para cancelar."
                        : "Procesando la solicitud en Revit…");
                else
                    ReportStatus("Revit está ocupado. Inténtalo cuando termine la operación actual.");
            }
            catch (Exception ex)
            {
                ReportStatus("No se pudo completar la acción: " + ex.Message);
            }
        }

        private static PendingRequest ParseRequest(string message)
        {
            if (string.Equals(message, "update-family", StringComparison.Ordinal))
                return new PendingRequest { Kind = PendingRequestKind.UpdateFamily };
            if (string.Equals(message, "edit-object", StringComparison.Ordinal))
                return new PendingRequest { Kind = PendingRequestKind.EditObject };

            string[] parts = message.Split('|');
            bool updateObject = string.Equals(parts[0], "update-object", StringComparison.Ordinal);
            if (parts.Length != 6 ||
                !updateObject && !string.Equals(parts[0], "configure", StringComparison.Ordinal)) return null;
            double height, length, width;
            bool doorLeft, doorRight;
            if (!double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out height) ||
                !double.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out length) ||
                !double.TryParse(parts[3], NumberStyles.Float, CultureInfo.InvariantCulture, out width) ||
                !bool.TryParse(parts[4], out doorLeft) || !bool.TryParse(parts[5], out doorRight))
                throw new FormatException("la configuración no es válida. Revisa las dimensiones.");

            return new PendingRequest
            {
                Kind = updateObject ? PendingRequestKind.UpdateObject : PendingRequestKind.Configure,
                HeightMeters = height,
                LengthMeters = length,
                WidthMeters = width,
                DoorLeft = doorLeft,
                DoorRight = doorRight
            };
        }

        private static void ResolveFamily(PendingRequest pending)
        {
            FamilyLibrary library = FamilyLibrary.FromConfig();
            try
            {
                PublishedFamily published = library.GetPublished();
                if (pending.Kind == PendingRequestKind.UpdateFamily && published.OfflineReason != null)
                    throw new InvalidOperationException("no se pudo consultar la biblioteca. " + published.OfflineReason);
                pending.FamilyPath = published.Path;
                pending.FamilyVersion = published.Version;
            }
            catch (Exception ex)
            {
                // The project may already contain the family, so configuring can still work without the library.
                if (pending.Kind != PendingRequestKind.Configure) throw;
                pending.LibraryError = ex.Message;
            }
        }

        // The panel may still be loading when it is opened from the ribbon, so the values wait until it is ready.
        internal void ShowEditor(string message)
        {
            if (!pageReady || webView.CoreWebView2 == null)
            {
                pendingEditor = message;
                return;
            }
            pendingEditor = null;
            webView.CoreWebView2.PostWebMessageAsString(message);
        }

        internal void ReportStatus(string status)
        {
            if (webViewReady && webView.CoreWebView2 != null)
                webView.CoreWebView2.PostWebMessageAsString(status);
        }
    }
}
