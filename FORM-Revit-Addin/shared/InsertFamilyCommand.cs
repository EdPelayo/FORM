using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using System.Windows.Forms;
using RevitTaskDialog = Autodesk.Revit.UI.TaskDialog;
using System;
using System.IO;
using System.Linq;

namespace FORM.Revit
{
    [Transaction(TransactionMode.Manual)]
    public class InsertFamilyCommand : IExternalCommand
    {
        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            UIApplication uiApp = commandData.Application;
            UIDocument uiDoc = uiApp.ActiveUIDocument;
            if (uiDoc == null)
            {
                RevitTaskDialog.Show("FORM", "Open a Revit project before inserting a family.");
                return Result.Cancelled;
            }

            string familyPath;
            using (OpenFileDialog dialog = new OpenFileDialog())
            {
                dialog.Title = "Select a FORM Revit family";
                dialog.Filter = "Revit Family (*.rfa)|*.rfa";
                dialog.Multiselect = false;
                if (dialog.ShowDialog() != DialogResult.OK) return Result.Cancelled;
                familyPath = dialog.FileName;
            }

            if (!File.Exists(familyPath))
            {
                RevitTaskDialog.Show("FORM", "The selected RFA file could not be found.");
                return Result.Failed;
            }

            Document doc = uiDoc.Document;
            Family family = null;
            try
            {
                using (Transaction tx = new Transaction(doc, "FORM - Load family"))
                {
                    tx.Start();
                    doc.LoadFamily(familyPath, new FORMFamilyLoadOptions(), out family);
                    tx.Commit();
                }

                // If Revit already had the family loaded, locate it by the RFA filename.
                if (family == null)
                {
                    string expectedName = Path.GetFileNameWithoutExtension(familyPath);
                    family = new FilteredElementCollector(doc)
                        .OfClass(typeof(Family))
                        .Cast<Family>()
                        .FirstOrDefault(f => string.Equals(f.Name, expectedName, StringComparison.OrdinalIgnoreCase));
                }

                if (family == null)
                {
                    RevitTaskDialog.Show("FORM", "Revit did not return a usable family. Check that the RFA file is valid and try again.");
                    return Result.Failed;
                }

                FamilySymbol symbol = family.GetFamilySymbolIds()
                    .Select(id => doc.GetElement(id))
                    .OfType<FamilySymbol>()
                    .FirstOrDefault();

                if (symbol == null)
                {
                    RevitTaskDialog.Show("FORM", "The family does not contain a loadable type.");
                    return Result.Failed;
                }

                if (!symbol.IsActive)
                {
                    using (Transaction tx = new Transaction(doc, "FORM - Activate family type"))
                    {
                        tx.Start();
                        symbol.Activate();
                        tx.Commit();
                    }
                }

                uiDoc.PromptForFamilyInstancePlacement(symbol);
                return Result.Succeeded;
            }
            catch (Autodesk.Revit.Exceptions.OperationCanceledException)
            {
                return Result.Succeeded;
            }
            catch (Exception ex)
            {
                message = ex.Message;
                RevitTaskDialog.Show("FORM - Error", "Could not insert the selected family.\n\n" + ex.Message);
                return Result.Failed;
            }
        }
    }

    public class FORMFamilyLoadOptions : IFamilyLoadOptions
    {
        public bool OnFamilyFound(bool familyInUse, out bool overwriteParameterValues)
        {
            overwriteParameterValues = false;
            return true;
        }

        public bool OnSharedFamilyFound(Family sharedFamily, bool familyInUse,
            out FamilySource source, out bool overwriteParameterValues)
        {
            source = FamilySource.Family;
            overwriteParameterValues = false;
            return true;
        }
    }
}
