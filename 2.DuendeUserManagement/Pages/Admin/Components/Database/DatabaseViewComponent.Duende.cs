using Duende.Storage.Schema;
using Microsoft.AspNetCore.Mvc;

namespace Test.Pages.Components.Database;

// Config and operational data live in the same Duende.Storage-backed schema (see
// Extensions/HostingExtensions.cs's AddStorage()/AddSqlite() wiring). This reports the
// storage kind ("Duende.Storage") and its current schema version, obtained via
// IStorageInstanceSchemaFactory for the default storage instance. The view (Default.cshtml) reads Model.VersionLabel for the row heading.
public class DatabaseViewComponent(IStorageInstanceSchemaFactory schemaFactory) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync()
    {
        var databaseSchema = await schemaFactory.GetStorageInstanceSchema(CancellationToken.None);
        var result = await databaseSchema.CheckVersionAsync(CancellationToken.None);

        var vm = new DatabaseViewModel
        {
            OperationalDatabaseKind = "Duende.Storage",
            ConfigurationDatabaseKind = "Duende.Storage",
            VersionLabel = "Duende.Storage Schema",
            VersionValue = $"v{result.CurrentVersion}"
        };

        return View(vm);
    }
}
