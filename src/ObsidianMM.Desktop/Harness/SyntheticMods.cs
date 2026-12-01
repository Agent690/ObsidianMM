using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using ObsidianMM.Infrastructure.Database;

namespace ObsidianMM.Desktop.Harness;

/// <summary>
/// Synthetic installed-mod records for the S09 search measurement (<c>--measure</c>), written in one transaction to the
/// throwaway database. Database rows only: no archive, mod or game file exists for them, and nothing is deployed.
/// </summary>
internal static class SyntheticMods
{
    /// <summary>Every eighth mod has each word, so a one-word search matches about an eighth of them.</summary>
    public static readonly string[] Words = ["Armor", "Weapon", "Cloak", "Staff", "Lighting", "Texture", "Sound", "Camera"];

    public static string NameOf(int index) => string.Create(CultureInfo.InvariantCulture, $"Synthetic {Words[index % Words.Length]} mod {index:00000}");

    public static void Seed(ObsidianDatabase database, long installationId, int count)
    {
        var now = DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture);
        using var connection = database.Open();
        using var tx = connection.BeginTransaction();

        long Scalar(string sql, params (string Name, object Value)[] values)
        {
            using var command = connection.CreateCommand();
            command.Transaction = tx;
            command.CommandText = sql;
            foreach (var (name, value) in values)
            {
                command.Parameters.AddWithValue(name, value);
            }

            return Convert.ToInt64(command.ExecuteScalar(), CultureInfo.InvariantCulture);
        }

        var gameId = Scalar("SELECT game_id FROM Installations WHERE id = $i;", ("$i", installationId));
        var profileId = Scalar("""
            INSERT INTO Profiles (installation_id, name, created_utc, is_active) VALUES ($i, 'Default', $now, 1) RETURNING id;
            """, ("$i", installationId), ("$now", now));

        for (var i = 1; i <= count; i++)
        {
            var sha = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes("obsidianmm-synthetic-" + i.ToString(CultureInfo.InvariantCulture))));
            var file = string.Create(CultureInfo.InvariantCulture, $"Synthetic-{i:00000}.zip");
            var archive = Scalar("""
                INSERT INTO Archives (sha256, size_bytes, stored_relative_path, original_file_name, imported_utc)
                VALUES ($sha, 1, $path, $file, $now) RETURNING id;
                """, ("$sha", sha), ("$path", "synthetic/" + sha), ("$file", file), ("$now", now));
            var mod = Scalar("INSERT INTO Mods (game_id, name, created_utc) VALUES ($g, $n, $now) RETURNING id;",
                ("$g", gameId), ("$n", NameOf(i)), ("$now", now));
            var version = Scalar("""
                INSERT INTO ModVersions (mod_id, archive_id, version_label, created_utc) VALUES ($m, $a, $v, $now) RETURNING id;
                """, ("$m", mod), ("$a", archive), ("$v", string.Create(CultureInfo.InvariantCulture, $"1.{i % 10}.0")), ("$now", now));
            Scalar("""
                INSERT INTO ModFiles (mod_version_id, relative_path, size_bytes, sha256) VALUES ($v, $p, 1, $sha) RETURNING id;
                """, ("$v", version), ("$p", string.Create(CultureInfo.InvariantCulture, $@"b1\Content\Paks\~mods\Synthetic{i:00000}_P.pak")), ("$sha", sha));
            Scalar("""
                INSERT INTO ProfileMods (profile_id, mod_version_id, enabled, sort_order) VALUES ($p, $v, $e, $o) RETURNING sort_order;
                """, ("$p", profileId), ("$v", version), ("$e", i % 3 == 0 ? 0 : 1), ("$o", i));
        }

        tx.Commit();
    }
}
