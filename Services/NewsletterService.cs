using Microsoft.Data.SqlClient;
using System.Data;

namespace HER.Services;

public enum NewsletterSubscribeResult
{
    Subscribed,
    AlreadySubscribed
}

public sealed class NewsletterService
{
    private readonly string _connectionString;

    public NewsletterService(IConfiguration configuration)
    {
        _connectionString =
            configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException(
                "DefaultConnection was not found.");
    }

    private async Task EnsureSchemaAsync()
    {
        const string sql = @"
IF OBJECT_ID('dbo.NewsletterSubscribers', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.NewsletterSubscribers
    (
        SubscriberId INT IDENTITY(1,1) PRIMARY KEY,
        Email NVARCHAR(256) NOT NULL,
        SubscribedAt DATETIME2 NOT NULL
            CONSTRAINT DF_NewsletterSubscribers_SubscribedAt
            DEFAULT SYSUTCDATETIME(),
        IsActive BIT NOT NULL
            CONSTRAINT DF_NewsletterSubscribers_IsActive
            DEFAULT 1
    );

    CREATE UNIQUE INDEX UX_NewsletterSubscribers_Email
    ON dbo.NewsletterSubscribers(Email);
END;
";

        await using var connection =
            new SqlConnection(_connectionString);

        await connection.OpenAsync();

        await using var command =
            new SqlCommand(sql, connection);

        await command.ExecuteNonQueryAsync();
    }

    public async Task<NewsletterSubscribeResult> SubscribeAsync(
        string email)
    {
        email = (email ?? "").Trim().ToLowerInvariant();

        if (string.IsNullOrWhiteSpace(email))
            throw new ArgumentException("Please enter your email address.");

        await EnsureSchemaAsync();

        const string sql = @"
IF EXISTS
(
    SELECT 1
    FROM dbo.NewsletterSubscribers
    WHERE Email = @Email
      AND IsActive = 1
)
BEGIN
    SELECT 0;
END
ELSE IF EXISTS
(
    SELECT 1
    FROM dbo.NewsletterSubscribers
    WHERE Email = @Email
)
BEGIN
    UPDATE dbo.NewsletterSubscribers
    SET IsActive = 1,
        SubscribedAt = SYSUTCDATETIME()
    WHERE Email = @Email;

    SELECT 1;
END
ELSE
BEGIN
    INSERT INTO dbo.NewsletterSubscribers (Email)
    VALUES (@Email);

    SELECT 1;
END;";

        try
        {
            await using var connection =
                new SqlConnection(_connectionString);

            await connection.OpenAsync();

            await using var command =
                new SqlCommand(sql, connection);

            command.Parameters.Add(
                "@Email", SqlDbType.NVarChar, 256).Value = email;

            var result = Convert.ToInt32(
                await command.ExecuteScalarAsync());

            return result == 1
                ? NewsletterSubscribeResult.Subscribed
                : NewsletterSubscribeResult.AlreadySubscribed;
        }
        catch (SqlException ex) when (
            ex.Number == 2601 || ex.Number == 2627)
        {
            return NewsletterSubscribeResult.AlreadySubscribed;
        }
    }
}