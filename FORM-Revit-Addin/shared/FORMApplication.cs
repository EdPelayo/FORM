using Autodesk.Revit.UI;
using System;
using System.Reflection;

namespace FORM.Revit
{
    public class FORMApplication : IExternalApplication
    {
        public Result OnStartup(UIControlledApplication application)
        {
            const string tabName = "FORM";
            try { application.CreateRibbonTab(tabName); }
            catch { /* Tab may already exist during development reloads. */ }

            RibbonPanel panel = application.CreateRibbonPanel(tabName, "BIM Library");
            string assemblyPath = Assembly.GetExecutingAssembly().Location;
            PushButtonData buttonData = new PushButtonData(
                "FORM_InsertFamily",
                "Insert\nBIM Family",
                assemblyPath,
                "FORM.Revit.InsertFamilyCommand");
            PushButton button = panel.AddItem(buttonData) as PushButton;
            if (button != null)
            {
                button.ToolTip = "Load a Revit family (.rfa) and place it in the active project.";
                button.LongDescription = "FORM prototype: choose a local RFA file, load it into the active model, and place a family instance.";
            }
            return Result.Succeeded;
        }

        public Result OnShutdown(UIControlledApplication application) => Result.Succeeded;
    }
}
