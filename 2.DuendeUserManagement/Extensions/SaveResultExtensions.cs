using System.ComponentModel.DataAnnotations;
using Duende.Storage;

namespace Test.Extensions;

public static class SaveResultExtensions
{
    // Failed admin mutations come back as results, not exceptions. Surface them as a
    // ValidationException so the admin pages show the message instead of a 500.
    public static void EnsureSuccess<T>(this SaveResult<T> result)
        where T : notnull
    {
        if (!result.IsSuccess)
        {
            throw new ValidationException(string.Join("; ", result.Errors.Select(e => e.Message)));
        }
    }

    // Same as EnsureSuccess, but an item that is already gone counts as deleted.
    public static void EnsureDeleted<T>(this SaveResult<T> result)
        where T : notnull
    {
        var notFound = StorageError.NotFound("item", string.Empty).Code;
        if (!result.IsSuccess && result.Errors.Any(e => e.Code != notFound))
        {
            result.EnsureSuccess();
        }
    }
}
