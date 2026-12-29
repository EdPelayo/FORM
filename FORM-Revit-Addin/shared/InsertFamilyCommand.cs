using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

namespace FORM.Revit
{
    [Transaction(TransactionMode.Manual)]
    public class InsertFamilyCommand : IExternalCommand
    {
        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            DockablePane pane = commandData.Application.GetDockablePane(FORMApplication.ConfiguratorPaneId);
            pane.Show();
            return Result.Succeeded;
        }
    }
}
