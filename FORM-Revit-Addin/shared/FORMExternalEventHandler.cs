using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using System;
using System.IO;
using System.Linq;
using RevitTaskDialog = Autodesk.Revit.UI.TaskDialog;

namespace FORM.Revit
{
    public class FORMExternalEventHandler : IExternalEventHandler
    {
        private const string TestFamilyPath = @"C:\DevTest\Working\CWK_Kitchen_Module_RVT24.rfa";
        private const string TestFamilyName = "CWK_Kitchen_Module_RVT24";
        private const string TestTypeName = "FORM_DevTest";
        private readonly object requestLock = new object();
        private PendingRequest pendingRequest;

        internal FORMConfiguratorPane Pane { get; set; }

        internal void RequestModifyFamily()
        {
            lock (requestLock) pendingRequest = PendingRequest.ModifyFamily();
        }

        internal void RequestConfigure(double heightMeters, double lengthMeters, double widthMeters,
            bool doorLeft, bool doorRight)
        {
            lock (requestLock)
                pendingRequest = PendingRequest.Configure(heightMeters, lengthMeters, widthMeters, doorLeft, doorRight);
        }

        public string GetName()
        {
            return "FORM family configuration";
        }

        public void Execute(UIApplication uiApp)
        {
            PendingRequest request;
            lock (requestLock)
            {
                request = pendingRequest;
                pendingRequest = null;
            }
            if (request == null) return;

            try
            {
                if (!File.Exists(TestFamilyPath))
                    throw new FileNotFoundException("No se encontró la copia de prueba de la familia.", TestFamilyPath);

                if (request.Kind == PendingRequestKind.ModifyFamily)
                {
                    uiApp.OpenAndActivateDocument(TestFamilyPath);
                    ReportStatus("La copia de trabajo está abierta en el editor de familias. Guarda los cambios y usa Cargar en proyecto para volver a Revit.");
                    return;
                }

                UIDocument uiDoc = uiApp.ActiveUIDocument;
                if (uiDoc == null || uiDoc.Document.IsFamilyDocument)
                    throw new InvalidOperationException("Abre el proyecto de prueba antes de configurar y colocar la familia.");

                FamilySymbol symbol = LoadTestFamily(uiDoc.Document);
                FamilySymbol configuredSymbol = ConfigureType(uiDoc.Document, symbol, request);
                ReportStatus("Tipo FORM_DevTest actualizado. Coloca la familia; pulsa Esc para terminar.");
                uiDoc.PromptForFamilyInstancePlacement(configuredSymbol);
                ReportStatus("Colocación finalizada. El tipo FORM_DevTest conserva los valores de la prueba.");
            }
            catch (Autodesk.Revit.Exceptions.OperationCanceledException)
            {
                ReportStatus("Colocación finalizada. El tipo FORM_DevTest conserva los valores de la prueba.");
            }
            catch (Exception ex)
            {
                ReportStatus("No se pudo completar la acción: " + ex.Message);
                RevitTaskDialog.Show("FORM - Prueba de configurador", ex.Message);
            }
        }

        private static FamilySymbol LoadTestFamily(Document doc)
        {
            Family family = null;
            using (Transaction tx = new Transaction(doc, "FORM - Load kitchen module"))
            {
                tx.Start();
                doc.LoadFamily(TestFamilyPath, new FORMFamilyLoadOptions(), out family);
                tx.Commit();
            }

            if (family == null)
            {
                family = new FilteredElementCollector(doc)
                    .OfClass(typeof(Family))
                    .Cast<Family>()
                    .FirstOrDefault(f => string.Equals(f.Name, TestFamilyName, StringComparison.OrdinalIgnoreCase));
            }
            if (family == null)
                throw new InvalidOperationException("Revit no devolvió la familia CWK_Kitchen_Module_RVT24.");

            FamilySymbol testType = family.GetFamilySymbolIds()
                .Select(id => doc.GetElement(id))
                .OfType<FamilySymbol>()
                .FirstOrDefault(s => string.Equals(s.Name, TestTypeName, StringComparison.OrdinalIgnoreCase));
            if (testType != null) return testType;

            FamilySymbol sourceType = family.GetFamilySymbolIds()
                .Select(id => doc.GetElement(id))
                .OfType<FamilySymbol>()
                .FirstOrDefault();
            if (sourceType == null)
                throw new InvalidOperationException("La familia no contiene tipos cargables.");
            return sourceType;
        }

        private static FamilySymbol ConfigureType(Document doc, FamilySymbol sourceType, PendingRequest request)
        {
            FamilySymbol configuredType;
            using (Transaction tx = new Transaction(doc, "FORM - Configure kitchen module"))
            {
                tx.Start();
                if (!string.Equals(sourceType.Name, TestTypeName, StringComparison.OrdinalIgnoreCase))
                    configuredType = sourceType.Duplicate(TestTypeName) as FamilySymbol;
                else
                    configuredType = sourceType;

                if (configuredType == null)
                    throw new InvalidOperationException("No se pudo crear el tipo de prueba FORM_DevTest.");

                SetLengthParameter(configuredType, "FA_Height_m", request.HeightMeters);
                SetLengthParameter(configuredType, "FA_Length_m", request.LengthMeters);
                SetLengthParameter(configuredType, "FA_Width_m", request.WidthMeters);
                SetYesNoParameter(configuredType, "FA_Door_Left", request.DoorLeft);
                SetYesNoParameter(configuredType, "FA_Door_Rigth", request.DoorRight);

                if (!configuredType.IsActive) configuredType.Activate();
                tx.Commit();
            }
            return configuredType;
        }

        private static void SetLengthParameter(FamilySymbol symbol, string parameterName, double meters)
        {
            Parameter parameter = symbol.LookupParameter(parameterName);
            if (parameter == null)
                throw new InvalidOperationException("No se encontró " + parameterName + " como parámetro de tipo. Comprueba si es un parámetro de instancia.");
            if (parameter.IsReadOnly || parameter.StorageType != StorageType.Double)
                throw new InvalidOperationException(parameterName + " no es un parámetro de longitud editable en el tipo de familia.");

            parameter.Set(UnitUtils.ConvertToInternalUnits(meters, UnitTypeId.Meters));
        }

        private static void SetYesNoParameter(FamilySymbol symbol, string parameterName, bool value)
        {
            Parameter parameter = symbol.LookupParameter(parameterName);
            if (parameter == null)
                throw new InvalidOperationException("No se encontró " + parameterName + " como parámetro de tipo. Comprueba si es un parámetro de instancia.");
            if (parameter.IsReadOnly || parameter.StorageType != StorageType.Integer ||
                !parameter.Definition.GetDataType().Equals(SpecTypeId.Boolean.YesNo))
                throw new InvalidOperationException(parameterName + " no es un parámetro Sí/No editable en el tipo de familia.");

            parameter.Set(value ? 1 : 0);
        }

        private void ReportStatus(string status)
        {
            if (Pane != null) Pane.ReportStatus(status);
        }

        private enum PendingRequestKind
        {
            Configure,
            ModifyFamily
        }

        private sealed class PendingRequest
        {
            public PendingRequestKind Kind { get; private set; }
            public double HeightMeters { get; private set; }
            public double LengthMeters { get; private set; }
            public double WidthMeters { get; private set; }
            public bool DoorLeft { get; private set; }
            public bool DoorRight { get; private set; }

            public static PendingRequest ModifyFamily()
            {
                return new PendingRequest { Kind = PendingRequestKind.ModifyFamily };
            }

            public static PendingRequest Configure(double heightMeters, double lengthMeters, double widthMeters,
                bool doorLeft, bool doorRight)
            {
                return new PendingRequest
                {
                    Kind = PendingRequestKind.Configure,
                    HeightMeters = heightMeters,
                    LengthMeters = lengthMeters,
                    WidthMeters = widthMeters,
                    DoorLeft = doorLeft,
                    DoorRight = doorRight
                };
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
