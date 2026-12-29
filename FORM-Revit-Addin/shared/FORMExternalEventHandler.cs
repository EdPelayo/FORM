using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Selection;
using System;
using System.Globalization;
using System.IO;
using System.Linq;
using RevitTaskDialog = Autodesk.Revit.UI.TaskDialog;

namespace FORM.Revit
{
    public class FORMExternalEventHandler : IExternalEventHandler
    {
        private const string TypeNamePrefix = "COC_MuebleCocina-Puerta";
        private readonly object requestLock = new object();
        private PendingRequest pendingRequest;
        private Document editDocument;
        private string editUniqueId;
        private bool updateCheckRequested;
        private string latestVersion;
        internal FORMConfiguratorPane Pane { get; set; }

        internal void Request(PendingRequest request)
        {
            lock (requestLock) pendingRequest = request;
        }

        // Kept apart from pendingRequest so that a check never replaces something the user asked for.
        internal void RequestUpdateCheck(string publishedVersion)
        {
            lock (requestLock)
            {
                latestVersion = publishedVersion;
                updateCheckRequested = true;
            }
        }

        // Tells the panel whether the library has a newer version than the project. Must run in a Revit API context.
        internal void ReportUpdateState(Document doc)
        {
            string latest;
            lock (requestLock) latest = latestVersion;
            if (Pane == null) return;
            try
            {
                Family family = doc == null || doc.IsFamilyDocument ? null : FindFamily(doc, FamilyLibrary.FamilyName);
                string current = family == null ? "" : FamilyVersionStamp.Read(family);
                bool available = family != null && FamilyLibrary.IsNewer(latest, current);
                Pane.ReportStatus(string.Join("|", "update-state", available ? "true" : "false", current, latest));
            }
            catch (Exception)
            {
                // A failed check must not interrupt the user; the button just stays disabled.
                Pane.ReportStatus("update-state|false||");
            }
        }

        public string GetName()
        {
            return "FORM family configuration";
        }

        public void Execute(UIApplication uiApp)
        {
            PendingRequest request;
            bool checkUpdate;
            lock (requestLock)
            {
                request = pendingRequest;
                pendingRequest = null;
                checkUpdate = updateCheckRequested;
                updateCheckRequested = false;
            }
            if (checkUpdate)
                ReportUpdateState(uiApp.ActiveUIDocument == null ? null : uiApp.ActiveUIDocument.Document);
            if (request == null) return;

            try
            {
                UIDocument uiDoc = uiApp.ActiveUIDocument;
                if (uiDoc == null || uiDoc.Document.IsFamilyDocument)
                    throw new InvalidOperationException("Abre un proyecto antes de usar el configurador.");

                if (request.Kind == PendingRequestKind.EditObject)
                {
                    BeginEdit(uiDoc);
                    return;
                }

                if (request.Kind == PendingRequestKind.UpdateObject)
                {
                    FamilySymbol updatedType = UpdateObject(uiDoc.Document, request);
                    ReportStatus("Objeto actualizado al tipo " + updatedType.Name + ". Los demás módulos no han cambiado.");
                    return;
                }

                if (request.Kind == PendingRequestKind.UpdateFamily)
                {
                    LoadFamilyFile(uiDoc.Document, request);
                    lock (requestLock) latestVersion = request.FamilyVersion;
                    ReportUpdateState(uiDoc.Document);
                    ReportStatus("El proyecto tiene la versión publicada " + request.FamilyVersion + ".");
                    return;
                }

                Family family = GetFamily(uiDoc.Document, request);
                FamilySymbol configuredSymbol = ConfigureType(uiDoc.Document, family, request);
                ReportStatus("Tipo " + configuredSymbol.Name + " listo. Coloca la familia; pulsa Esc para terminar.");
                uiDoc.PromptForFamilyInstancePlacement(configuredSymbol);
                ReportStatus("Colocación finalizada con el tipo " + configuredSymbol.Name + ".");
            }
            catch (Autodesk.Revit.Exceptions.OperationCanceledException)
            {
                if (request.Kind == PendingRequestKind.EditObject) ReportStatus("Selección cancelada.");
                else ReportStatus("Colocación finalizada. El tipo " + BuildTypeName(request) + " queda en el proyecto.");
            }
            catch (Exception ex)
            {
                ReportStatus("No se pudo completar la acción: " + ex.Message);
                RevitTaskDialog.Show("FORM - Prueba de configurador", ex.Message);
            }
        }

        // Uses the selected FORM module, or asks for one, and sends its values to the panel.
        // Must run in a Revit API context. Throws OperationCanceledException if the user presses Esc.
        internal void BeginEdit(UIDocument uiDoc)
        {
            Document doc = uiDoc.Document;
            FamilyInstance instance = null;
            var selected = uiDoc.Selection.GetElementIds();
            if (selected.Count == 1) instance = doc.GetElement(selected.First()) as FamilyInstance;
            if (!IsFormModule(instance))
            {
                Reference picked = uiDoc.Selection.PickObject(ObjectType.Element, new FormModuleFilter(),
                    "Selecciona el módulo de FORM que quieres modificar");
                instance = (FamilyInstance)doc.GetElement(picked);
            }

            editDocument = doc;
            editUniqueId = instance.UniqueId;
            FamilySymbol type = instance.Symbol;
            if (Pane != null)
                Pane.ReportStatus(string.Join("|", "edit",
                    ReadMeters(type, "FA_Height_m"), ReadMeters(type, "FA_Length_m"), ReadMeters(type, "FA_Width_m"),
                    ReadYesNo(type, "FA_Door_Left"), ReadYesNo(type, "FA_Door_Rigth"), type.Name));
        }

        // Moves only this object to the type for the new values. Its current type is left as it is.
        private FamilySymbol UpdateObject(Document doc, PendingRequest request)
        {
            if (editUniqueId == null || editDocument == null || !editDocument.IsValidObject || !editDocument.Equals(doc))
                throw new InvalidOperationException("El objeto pertenece a otro proyecto. Pulsa Modificar y vuelve a seleccionarlo.");
            FamilyInstance instance = doc.GetElement(editUniqueId) as FamilyInstance;
            if (!IsFormModule(instance))
                throw new InvalidOperationException("El objeto ya no existe o ya no es un módulo de FORM. Vuelve a seleccionarlo.");

            using (TransactionGroup group = new TransactionGroup(doc, "FORM - Modificar objeto"))
            {
                group.Start();
                FamilySymbol type = ConfigureType(doc, instance.Symbol.Family, request, instance.Symbol);
                if (instance.Symbol.Id != type.Id)
                {
                    using (Transaction tx = new Transaction(doc, "FORM - Change object type"))
                    {
                        tx.Start();
                        ElementId replacement = instance.ChangeTypeId(type.Id);
                        if (tx.Commit() != TransactionStatus.Committed)
                            throw new InvalidOperationException("Revit no ha aceptado el cambio del objeto.");
                        // Revit returns a new id only when it had to replace the element.
                        if (replacement != ElementId.InvalidElementId)
                            editUniqueId = doc.GetElement(replacement).UniqueId;
                    }
                }
                group.Assimilate();
                return type;
            }
        }

        private static bool IsFormModule(FamilyInstance instance)
        {
            // Modules nested in another family cannot change type on their own.
            if (instance == null || instance.SuperComponent != null || instance.Symbol == null) return false;
            string name = instance.Symbol.Family.Name;
            bool isFormFamily = string.Equals(name, FamilyLibrary.FamilyName, StringComparison.OrdinalIgnoreCase) ||
                name.StartsWith(FamilyLibrary.FamilyName + "_", StringComparison.OrdinalIgnoreCase);
            return isFormFamily && ParameterNames.All(p => instance.Symbol.LookupParameter(p) != null);
        }

        private static readonly string[] ParameterNames =
            { "FA_Height_m", "FA_Length_m", "FA_Width_m", "FA_Door_Left", "FA_Door_Rigth" };

        private static string ReadMeters(FamilySymbol type, string parameterName)
        {
            double meters = UnitUtils.ConvertFromInternalUnits(
                type.LookupParameter(parameterName).AsDouble(), UnitTypeId.Meters);
            return Math.Round(meters, 4).ToString("0.####", CultureInfo.InvariantCulture);
        }

        private static string ReadYesNo(FamilySymbol type, string parameterName)
        {
            return type.LookupParameter(parameterName).AsInteger() == 1 ? "true" : "false";
        }

        private sealed class FormModuleFilter : ISelectionFilter
        {
            public bool AllowElement(Element element) { return IsFormModule(element as FamilyInstance); }
            public bool AllowReference(Reference reference, XYZ position) { return false; }
        }

        // A published family already in the project is used as is: only "Actualización disponible" replaces it,
        // because a new version can change modules already placed.
        private static Family GetFamily(Document doc, PendingRequest request)
        {
            Family loaded = FindFamily(doc, FamilyLibrary.FamilyName);
            if (loaded != null) return loaded;
            if (request.FamilyPath == null)
                throw new InvalidOperationException(request.LibraryError ?? "No se encontró el archivo de la familia.");
            return LoadFamilyFile(doc, request);
        }

        private static Family FindFamily(Document doc, string name)
        {
            return new FilteredElementCollector(doc)
                .OfClass(typeof(Family))
                .Cast<Family>()
                .FirstOrDefault(f => string.Equals(f.Name, name, StringComparison.OrdinalIgnoreCase));
        }

        private static Family LoadFamilyFile(Document doc, PendingRequest request)
        {
            string path = request.FamilyPath;
            string name = Path.GetFileNameWithoutExtension(path);
            Family family;
            using (Transaction tx = new Transaction(doc, "FORM - Load kitchen module"))
            {
                tx.Start();
                doc.LoadFamily(path, new FORMFamilyLoadOptions(), out family);
                // Revit returns no family when the project already has this exact version.
                family = family ?? FindFamily(doc, name);
                if (family == null)
                    throw new InvalidOperationException("Revit no pudo cargar la familia " + name + ".");
                FamilyVersionStamp.Write(family, request.FamilyVersion);
                if (tx.Commit() != TransactionStatus.Committed)
                    throw new InvalidOperationException("Revit no ha aceptado la carga de la familia " + name + ".");
            }
            return family;
        }

        // One type per configuration, so a new configuration never changes instances already placed.
        // Same format as the family's own types, in millimetres: width x length x height.
        // Example: COC_MuebleCocina-PuertaIzquierda_600x600x800mm
        private static string BuildTypeName(PendingRequest request)
        {
            if (request.DoorLeft == request.DoorRight)
                throw new InvalidOperationException("Elige una sola puerta: izquierda o derecha.");
            return string.Format(CultureInfo.InvariantCulture,
                "{0}{1}_{2:0.###}x{3:0.###}x{4:0.###}mm",
                TypeNamePrefix, request.DoorLeft ? "Izquierda" : "Derecha",
                request.WidthMeters * 1000, request.LengthMeters * 1000, request.HeightMeters * 1000);
        }

        private static bool HasValues(FamilySymbol type, PendingRequest request)
        {
            return HasLength(type, "FA_Height_m", request.HeightMeters) &&
                HasLength(type, "FA_Length_m", request.LengthMeters) &&
                HasLength(type, "FA_Width_m", request.WidthMeters) &&
                HasYesNo(type, "FA_Door_Left", request.DoorLeft) &&
                HasYesNo(type, "FA_Door_Rigth", request.DoorRight);
        }

        private static bool HasLength(FamilySymbol type, string parameterName, double meters)
        {
            Parameter parameter = type.LookupParameter(parameterName);
            return parameter != null && parameter.StorageType == StorageType.Double &&
                Math.Abs(UnitUtils.ConvertFromInternalUnits(parameter.AsDouble(), UnitTypeId.Meters) - meters) < 0.00005;
        }

        private static bool HasYesNo(FamilySymbol type, string parameterName, bool value)
        {
            Parameter parameter = type.LookupParameter(parameterName);
            return parameter != null && parameter.StorageType == StorageType.Integer &&
                (parameter.AsInteger() == 1) == value;
        }

        private static FamilySymbol ConfigureType(Document doc, Family family, PendingRequest request,
            FamilySymbol sourceType = null)
        {
            string typeName = BuildTypeName(request);
            FamilySymbol[] types = family.GetFamilySymbolIds()
                .Select(id => doc.GetElement(id))
                .OfType<FamilySymbol>()
                .ToArray();
            FamilySymbol configuredType = types.FirstOrDefault(
                s => string.Equals(s.Name, typeName, StringComparison.OrdinalIgnoreCase));

            // An existing type may be in use, so it is reused but never changed.
            bool isNew = configuredType == null;
            if (!isNew && !HasValues(configuredType, request))
                throw new InvalidOperationException("El tipo " + typeName +
                    " ya existe, pero sus medidas o su puerta no coinciden con su nombre. Corrígelo o cámbiale el nombre en Revit.");

            using (Transaction tx = new Transaction(doc, "FORM - Configure kitchen module"))
            {
                tx.Start();
                if (isNew)
                {
                    // Start from a type of this format with the same door, if there is one.
                    sourceType = sourceType ?? types
                        .OrderByDescending(s => s.Name.StartsWith(TypeNamePrefix, StringComparison.OrdinalIgnoreCase))
                        .ThenByDescending(s => HasYesNo(s, "FA_Door_Left", request.DoorLeft))
                        .FirstOrDefault();                    if (sourceType == null)
                        throw new InvalidOperationException("La familia no contiene tipos cargables.");
                    configuredType = sourceType.Duplicate(typeName) as FamilySymbol;
                }

                if (configuredType == null)
                    throw new InvalidOperationException("No se pudo crear el tipo " + typeName + ".");

                if (isNew)
                {
                    SetLengthParameter(configuredType, "FA_Height_m", request.HeightMeters);
                    SetLengthParameter(configuredType, "FA_Length_m", request.LengthMeters);
                    SetLengthParameter(configuredType, "FA_Width_m", request.WidthMeters);
                    SetYesNoParameter(configuredType, "FA_Door_Left", request.DoorLeft);
                    SetYesNoParameter(configuredType, "FA_Door_Rigth", request.DoorRight);
                }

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

    }

    internal enum PendingRequestKind
    {
        Configure,
        UpdateFamily,
        EditObject,
        UpdateObject
    }

    internal sealed class PendingRequest
    {
        public PendingRequestKind Kind { get; set; }
        public string FamilyPath { get; set; }
        public string FamilyVersion { get; set; }
        public string LibraryError { get; set; }
        public double HeightMeters { get; set; }
        public double LengthMeters { get; set; }
        public double WidthMeters { get; set; }
        public bool DoorLeft { get; set; }
        public bool DoorRight { get; set; }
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
