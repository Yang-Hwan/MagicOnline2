using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace MagicOnline.GameApi;

public sealed record DeviceReport(string Installation, string Platform, string Manufacturer, string Model,
    string OS, string Version, string Build, int Width, int Height, int Memory, string GPU, string Graphics)
{
    public async Task<IResult> Record(Database db, Guid user, Guid session)
    {
        if (!Guid.TryParseExact(Installation,"N",out var install) || install==Guid.Empty ||
            Width is <0 or >65536 || Height is <0 or >65536 || Memory is <0 or >16777216 ||
            string.IsNullOrWhiteSpace(Platform) ||
            new[] {Platform,Manufacturer,Model,OS,Version,Build,GPU,Graphics}.Any(s =>
                s==null || s.Length>192 || s.Any(char.IsControl)))
            throw new ApiFault(400,"InvalidDevice");
        // Scope the installation to one player. Do not store the original installation ID.
        var key=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{user:N}:{install:N}")));
        var data=JsonSerializer.Serialize(new { Platform,Manufacturer,Model,OS,Version,Build,Width,Height,Memory,GPU,Graphics });
        await using var cmd=db.Source.CreateCommand("""
            UPDATE member_access SET last_seen=now(),device_key=$3,device=$4::jsonb
            WHERE id=(SELECT id FROM member_access WHERE session_id=$1 ORDER BY id DESC LIMIT 1)
              AND user_id=$2 AND (device_key IS NULL OR device_key=$3)
              AND (device IS NULL OR last_seen < now()-interval '15 seconds')
            """);
        cmd.Parameters.AddWithValue(session);
        cmd.Parameters.AddWithValue(user);
        cmd.Parameters.AddWithValue(key);
        cmd.Parameters.AddWithValue(data);
        await cmd.ExecuteNonQueryAsync();
        return Results.NoContent();
    }
}
