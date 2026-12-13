using System.Text.RegularExpressions;

namespace MagicOnline.GameApi;

public sealed record StageEntry(string Key, int Best, int Spent, int Revision);
public sealed record StageChanges(StageEntry[] Entries, bool Full);

public static class StageProgress
{
    // Client progress is for continuity only. Never grant currency from a submitted score.
    public static async Task<StageChanges> Sync(Database db, Guid user, StageChanges input)
    {
        if (input.Entries is not { Length: <= 1000 } ||
            input.Entries.Any(e => e == null || e.Key == null ||
                !Regex.IsMatch(e.Key, @"^(Training|Normal)\.[a-zA-Z0-9_-]{1,100}\z") ||
                e.Best is < 0 or > 6 || e.Spent is < 0 or > 6 || e.Revision < 0))
            throw new ApiFault(400, "InvalidStage");
        await using var c = await db.Source.OpenConnectionAsync();
        await using var tx = await c.BeginTransactionAsync();
        await using (var gate = Database.Command(c, "SELECT id FROM users WHERE id=$1 FOR UPDATE", user))
            await gate.ExecuteNonQueryAsync();
        var rows = new Dictionary<string,StageEntry>();
        await using (var read = Database.Command(c,
            "SELECT mission,best,spent,revision FROM stage_progress WHERE user_id=$1", user))
        await using (var r = await read.ExecuteReaderAsync())
            while (await r.ReadAsync())
                rows.Add(r.GetString(0), new(r.GetString(0),r.GetInt16(1),r.GetInt16(2),r.GetInt32(3)));
        var changed = new List<StageEntry>();
        foreach (var entry in input.Entries)
        {
            if (rows.TryGetValue(entry.Key, out var old))
            {
                // A stale device can improve the record, but cannot reset a newer attempt count.
                if (entry.Best <= old.Best && (entry.Revision != old.Revision || entry.Spent == old.Spent))
                {
                    changed.Add(old);
                    continue;
                }
            }
            else if (rows.Count >= 2000) throw new ApiFault(400, "StageLimit");
            var next = entry with { Best = Math.Max(old?.Best ?? 0, entry.Best), Revision = (old?.Revision ?? 0)+1 };
            await using var save = Database.Command(c, """
                INSERT INTO stage_progress(user_id,mission,best,spent,revision) VALUES($1,$2,$3,$4,$5)
                ON CONFLICT(user_id,mission) DO UPDATE SET best=excluded.best,spent=excluded.spent,revision=excluded.revision
                """, user,next.Key,next.Best,next.Spent,next.Revision);
            await save.ExecuteNonQueryAsync();
            rows[next.Key] = next;
            changed.Add(next);
        }
        await tx.CommitAsync();
        return new(input.Full ? rows.Values.ToArray() : changed.ToArray(), input.Full);
    }
}

