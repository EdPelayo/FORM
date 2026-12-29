using Autodesk.Revit.DB;
using Autodesk.Revit.DB.ExtensibleStorage;
using System;

namespace FORM.Revit
{
    // Remembers inside the project which published version of the family was loaded, so it can be compared with the library.
    internal static class FamilyVersionStamp
    {
        // The only version published before FORM started to save it, so a family without a stamp is taken as this one.
        private const string FirstVersion = "0.1.0";
        private const string FieldName = "Version";
        private static readonly Guid SchemaId = new Guid("7B0E3C52-9D3F-4C0B-8E57-2F1A6D94C3E8");

        internal static string Read(Family family)
        {
            Schema schema = Schema.Lookup(SchemaId);
            if (schema == null) return FirstVersion;
            Entity entity = family.GetEntity(schema);
            return entity.IsValid() ? entity.Get<string>(FieldName) : FirstVersion;
        }

        // Must run inside a transaction.
        internal static void Write(Family family, string version)
        {
            Entity entity = new Entity(Schema.Lookup(SchemaId) ?? CreateSchema());
            entity.Set(FieldName, version);
            family.SetEntity(entity);
        }

        private static Schema CreateSchema()
        {
            SchemaBuilder builder = new SchemaBuilder(SchemaId);
            builder.SetSchemaName("FORM_FamilyVersion");
            builder.SetReadAccessLevel(AccessLevel.Public);
            builder.SetWriteAccessLevel(AccessLevel.Public);
            builder.AddSimpleField(FieldName, typeof(string));
            return builder.Finish();
        }
    }
}
