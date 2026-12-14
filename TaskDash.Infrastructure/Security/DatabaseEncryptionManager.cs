using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;

namespace TaskDash.Infrastructure.Security;

/// <summary>
/// Manages optional SQLCipher at-rest encryption for taskdash.db using a random 256-bit key
/// protected by Windows DPAPI (DataProtectionScope.CurrentUser).
/// </summary>
[SupportedOSPlatform("windows")]
public static class DatabaseEncryptionManager
{
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("TaskDash.LocalDb.DPAPI.v1");

    public static string GetKeyFilePath(string appDataDir) => Path.Combine(appDataDir, "db.key");
    public static string GetEnabledMarkerPath(string appDataDir) => Path.Combine(appDataDir, "db.encrypted");

    /// <summary>True when encryption-at-rest is active for this user's database.</summary>
    public static bool IsEncryptionEnabled(string appDataDir) =>
        File.Exists(GetEnabledMarkerPath(appDataDir)) && File.Exists(GetKeyFilePath(appDataDir));

    /// <summary>
    /// Builds the SQLite connection string (with SQLCipher key when encryption is enabled).
    /// </summary>
    public static string BuildConnectionString(string dbPath, string appDataDir)
    {
        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = dbPath,
            Mode = SqliteOpenMode.ReadWriteCreate
        };

        if (IsEncryptionEnabled(appDataDir))
        {
            builder.Password = GetOrCreateKeyHex(appDataDir);
        }

        return builder.ToString();
    }

    /// <summary>
    /// Loads the DPAPI-protected 256-bit key (hex) or generates and stores a new one atomically.
    /// </summary>
    public static string GetOrCreateKeyHex(string appDataDir)
    {
        Directory.CreateDirectory(appDataDir);
        var keyPath = GetKeyFilePath(appDataDir);

        if (File.Exists(keyPath))
        {
            var protectedBytes = File.ReadAllBytes(keyPath);
            var raw = ProtectedData.Unprotect(protectedBytes, Entropy, DataProtectionScope.CurrentUser);
            return Convert.ToHexString(raw);
        }

        var fresh = RandomNumberGenerator.GetBytes(32);
        var cipher = ProtectedData.Protect(fresh, Entropy, DataProtectionScope.CurrentUser);
        var tmp = keyPath + ".tmp";
        File.WriteAllBytes(tmp, cipher);
        File.Move(tmp, keyPath, overwrite: true);
        return Convert.ToHexString(fresh);
    }

    /// <summary>
    /// Converts taskdash.db between plaintext SQLite and SQLCipher-encrypted SQLite atomically
    /// using sqlcipher_export(), backing up the original DB before swapping.
    /// </summary>
    public static async Task<(bool Succeeded, string Message)> ConvertDatabaseEncryptionAsync(
        string dbPath,
        string appDataDir,
        bool enableEncryption,
        ILogger? log = null)
    {
        var currentlyEncrypted = IsEncryptionEnabled(appDataDir);
        if (currentlyEncrypted == enableEncryption)
            return (true, enableEncryption ? "Database is already encrypted." : "Database is already unencrypted.");

        if (!File.Exists(dbPath))
        {
            // No DB yet: just toggle marker + key
            if (enableEncryption)
            {
                _ = GetOrCreateKeyHex(appDataDir);
                File.WriteAllText(GetEnabledMarkerPath(appDataDir), "sqlcipher-dpapi-v1");
            }
            else if (File.Exists(GetEnabledMarkerPath(appDataDir)))
            {
                File.Delete(GetEnabledMarkerPath(appDataDir));
            }
            return (true, enableEncryption ? "Encryption enabled." : "Encryption disabled.");
        }

        var tempPath = dbPath + ".convert.tmp";
        var backupPath = Path.Combine(
            appDataDir,
            $"taskdash.pre-encrypt-{DateTime.Now:yyyyMMdd-HHmmss}.db");

        try
        {
            if (File.Exists(tempPath)) File.Delete(tempPath);

            var targetKey = enableEncryption ? GetOrCreateKeyHex(appDataDir) : string.Empty;
            var currentConnStr = BuildConnectionString(dbPath, appDataDir);

            SqliteConnection.ClearAllPools();

            await using (var conn = new SqliteConnection(currentConnStr))
            {
                await conn.OpenAsync();

                // Checkpoint WAL so all committed data lives in the main .db file
                await using (var ck = conn.CreateCommand())
                {
                    ck.CommandText = "PRAGMA wal_checkpoint(TRUNCATE);";
                    await ck.ExecuteNonQueryAsync();
                }

                // Export into tempPath with target key (non-empty = encrypt, empty = decrypt)
                var escapedTemp = tempPath.Replace("'", "''");
                var escapedKey = targetKey.Replace("'", "''");
                await using (var attach = conn.CreateCommand())
                {
                    attach.CommandText = $"""
                        ATTACH DATABASE '{escapedTemp}' AS target KEY '{escapedKey}';
                        SELECT sqlcipher_export('target');
                        DETACH DATABASE target;
                        """;
                    await attach.ExecuteNonQueryAsync();
                }
            }

            SqliteConnection.ClearAllPools();

            // Verify converted file opens and passes quick_check with the target key
            var verifyBuilder = new SqliteConnectionStringBuilder
            {
                DataSource = tempPath,
                Mode = SqliteOpenMode.ReadOnly
            };
            if (enableEncryption)
                verifyBuilder.Password = targetKey;

            await using (var verifyConn = new SqliteConnection(verifyBuilder.ToString()))
            {
                await verifyConn.OpenAsync();
                await using var check = verifyConn.CreateCommand();
                check.CommandText = "PRAGMA quick_check;";
                var res = (await check.ExecuteScalarAsync())?.ToString();
                if (!string.Equals(res, "ok", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException($"Converted database failed integrity check: {res}");
            }

            SqliteConnection.ClearAllPools();

            // Safety backup of original DB before atomic swap
            File.Copy(dbPath, backupPath, overwrite: true);

            // Remove stale WAL/SHM files from old mode before swapping
            TryDelete(dbPath + "-wal");
            TryDelete(dbPath + "-shm");

            File.Move(tempPath, dbPath, overwrite: true);

            if (enableEncryption)
            {
                File.WriteAllText(GetEnabledMarkerPath(appDataDir), "sqlcipher-dpapi-v1");
                log?.LogInformation("Database converted to SQLCipher at-rest encryption");
                return (true, "Database encrypted at rest (SQLCipher + Windows DPAPI).");
            }
            else
            {
                TryDelete(GetEnabledMarkerPath(appDataDir));
                log?.LogInformation("Database converted back to standard unencrypted SQLite");
                return (true, "Database encryption disabled.");
            }
        }
        catch (Exception ex)
        {
            log?.LogError(ex, "Database encryption conversion failed (enable={Enable})", enableEncryption);
            TryDelete(tempPath);
            return (false, $"Encryption change failed: {ex.Message}");
        }
    }

    private static void TryDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); } catch { }
    }
}
