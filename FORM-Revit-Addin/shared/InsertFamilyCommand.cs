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

    [Transaction(TransactionMode.Manual)]
    public class EditObjectCommand : IExternalCommand
    {
        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            UIDocument uiDoc = commandData.Application.ActiveUIDocument;
            FORMExternalEventHandler handler = FORMConfiguratorPane.SharedHandler;
            if (uiDoc == null || uiDoc.Document.IsFamilyDocument || handler == null)
            {
                message = "Abre un proyecto antes de modificar un objeto.";
                return Result.Failed;
            }

            try { handler.BeginEdit(uiDoc); }
            catch (Autodesk.Revit.Exceptions.OperationCanceledException) { return Result.Cancelled; }
            commandData.Application.GetDockablePane(FORMApplication.ConfiguratorPaneId).Show();
            return Result.Succeeded;
        }
    }
}
