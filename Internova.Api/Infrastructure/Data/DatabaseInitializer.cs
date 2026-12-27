using System.Reflection;
using System.Text.RegularExpressions;
using Internova.Api.Domain.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;

namespace Internova.Api.Infrastructure.Data;

/// <summary>
/// Runs at startup in Development to ensure the database, schema (from embedded scripts/schema.sql),
/// and optional seeded Admin user (configured via SeedAdmin:Email and SeedAdmin:Password) exist.
/// </summary>
public static partial class DatabaseInitializer
{
    private const string SchemaResourceName = "Internova.Api.schema.sql";

    public static async Task InitializeAsync(IConfiguration configuration, ILogger logger)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection");
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException("Database connection string 'DefaultConnection' is not configured.");

        var builder = new SqlConnectionStringBuilder(connectionString);
        var targetDatabase = builder.InitialCatalog;
        if (string.IsNullOrWhiteSpace(targetDatabase))
            throw new InvalidOperationException("Database name (Initial Catalog) is missing from 'DefaultConnection'.");

        builder.InitialCatalog = "master";
        var escapedDatabaseName = targetDatabase.Replace("]", "]]");

        await using (var masterConnection = new SqlConnection(builder.ConnectionString))
        {
            await masterConnection.OpenAsync();
            var checkDbSql = $"IF NOT EXISTS (SELECT name FROM sys.databases WHERE name = @DbName) CREATE DATABASE [{escapedDatabaseName}];";
            await using var cmd = new SqlCommand(checkDbSql, masterConnection);
            cmd.Parameters.AddWithValue("@DbName", targetDatabase);
            await cmd.ExecuteNonQueryAsync();
            logger.LogInformation("Database '{Database}' verified.", targetDatabase);
        }

        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync();

        await ExecuteEmbeddedSchemaAsync(connection);
        logger.LogInformation("Database schema verified.");

        await SeedAdminUserAsync(connection, configuration, logger);
    }

    private static async Task ExecuteEmbeddedSchemaAsync(SqlConnection connection)
    {
        var assembly = Assembly.GetExecutingAssembly();
        await using var stream = assembly.GetManifestResourceStream(SchemaResourceName)
            ?? throw new InvalidOperationException($"Embedded schema resource '{SchemaResourceName}' was not found.");

        using var reader = new StreamReader(stream);
        var schemaSql = await reader.ReadToEndAsync();

        var batches = GoBatchRegex().Split(schemaSql)
            .Select(b => b.Trim())
            .Where(b => !string.IsNullOrWhiteSpace(b));

        foreach (var batch in batches)
        {
            await using var cmd = new SqlCommand(batch, connection);
            await cmd.ExecuteNonQueryAsync();
        }
    }

    private static async Task SeedAdminUserAsync(SqlConnection connection, IConfiguration configuration, ILogger logger)
    {
        var adminEmail = configuration["SeedAdmin:Email"];
        var adminPassword = configuration["SeedAdmin:Password"];
        var adminFullName = configuration["SeedAdmin:FullName"];
        if (string.IsNullOrWhiteSpace(adminEmail) || string.IsNullOrWhiteSpace(adminPassword))
        {
            logger.LogInformation("Skipping Admin user seed: 'SeedAdmin:Email' and 'SeedAdmin:Password' are not configured.");
            return;
        }

        if (adminPassword.Length < 12)
        {
            logger.LogWarning("Skipping Admin user seed: 'SeedAdmin:Password' must be at least 12 characters.");
            return;
        }

        adminEmail = adminEmail.Trim().ToLowerInvariant();

        const string checkSql = "SELECT COUNT(*) FROM dbo.[User] WHERE email = @Email";
        await using var checkCmd = new SqlCommand(checkSql, connection);
        checkCmd.Parameters.AddWithValue("@Email", adminEmail);

        if (Convert.ToInt32(await checkCmd.ExecuteScalarAsync() ?? 0) > 0)
            return;

        var admin = new User
        {
            FullName = string.IsNullOrWhiteSpace(adminFullName) ? "System Admin" : adminFullName.Trim(),
            Email = adminEmail,
            Role = "Admin",
            CreatedAt = DateTime.UtcNow
        };
        admin.PasswordHash = new PasswordHasher<User>().HashPassword(admin, adminPassword);

        const string insertSql = """
            INSERT INTO dbo.[User] (full_name, email, password_hash, role, is_approved, created_at, updated_at)
            VALUES (@FullName, @Email, @PasswordHash, @Role, 1, @CreatedAt, @CreatedAt);
            """;

        await using var insertCmd = new SqlCommand(insertSql, connection);
        insertCmd.Parameters.AddWithValue("@FullName", admin.FullName);
        insertCmd.Parameters.AddWithValue("@Email", admin.Email);
        insertCmd.Parameters.AddWithValue("@PasswordHash", admin.PasswordHash);
        insertCmd.Parameters.AddWithValue("@Role", admin.Role);
        insertCmd.Parameters.AddWithValue("@CreatedAt", admin.CreatedAt);
        await insertCmd.ExecuteNonQueryAsync();

        logger.LogInformation("Default Admin user seeded: {Email}", admin.Email);
    }

    [GeneratedRegex(@"^\s*GO\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase)]
    private static partial Regex GoBatchRegex();
}
