using Autodesk.Revit.UI;
using System;
using System.Reflection;

namespace FORM.Revit
{
    public class FORMApplication : IExternalApplication
    {
        private static readonly DockablePaneId PaneId = new DockablePaneId(
            new Guid("4D28D19A-6BC4-4B98-923B-1C8B45020F02"));

        public Result OnStartup(UIControlledApplication application)
        {
            const string tabName = "FORM";
            try { application.CreateRibbonTab(tabName); }
            catch { /* The tab may already exist when Revit reloads the add-in. */ }

            RibbonPanel panel = application.CreateRibbonPanel(tabName, "BIM Library");
            string assemblyPath = Assembly.GetExecutingAssembly().Location;
            PushButtonData buttonData = new PushButtonData(
                "FORM_FamilyConfigurator",
                "Configurador\nde familias",
                assemblyPath,
                "FORM.Revit.InsertFamilyCommand");
            PushButton button = panel.AddItem(buttonData) as PushButton;
            if (button != null)
            {
                button.ToolTip = "Open the FORM family configurator.";
                button.LongDescription = "Browse the FORM interface and insert a Revit family into the active project.";
            }

            FORMExternalEventHandler handler = new FORMExternalEventHandler();
            FORMConfiguratorPane pane = new FORMConfiguratorPane();
            handler.Pane = pane;
            ExternalEvent externalEvent = ExternalEvent.Create(handler);
            pane.ExternalEvent = externalEvent;
            application.RegisterDockablePane(PaneId, "Configurador de familias", pane);
            FORMConfiguratorPane.SetSharedInstances(pane, handler, externalEvent);
            return Result.Succeeded;
        }

        public Result OnShutdown(UIControlledApplication application)
        {
            FORMConfiguratorPane.ClearSharedInstances();
            return Result.Succeeded;
        }

        internal static DockablePaneId ConfiguratorPaneId { get { return PaneId; } }
    }
}
