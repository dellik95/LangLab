using System.Data.Common;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace LangLab.ContentImporter;

/// <summary>
/// Attaches an Entra ID OAuth access token to SQL Server connections when running the importer
/// passwordlessly against Azure SQL (for example via <c>az account get-access-token</c>).
/// </summary>
public sealed class SqlAccessTokenInterceptor(string accessToken) : DbConnectionInterceptor
{
    public override InterceptionResult ConnectionOpening(
        DbConnection connection,
        ConnectionEventData eventData,
        InterceptionResult result)
    {
        AttachToken(connection);
        return result;
    }

    public override ValueTask<InterceptionResult> ConnectionOpeningAsync(
        DbConnection connection,
        ConnectionEventData eventData,
        InterceptionResult result,
        CancellationToken cancellationToken = default)
    {
        AttachToken(connection);
        return ValueTask.FromResult(result);
    }

    private void AttachToken(DbConnection connection)
    {
        if (connection is SqlConnection sqlConnection && string.IsNullOrEmpty(sqlConnection.AccessToken))
        {
            sqlConnection.AccessToken = accessToken;
        }
    }
}
