using System.Security.Claims;
using System.Text.Json;
using Assets.Scripts.Prack.BackSys.GameData;
using Npgsql;

namespace MagicOnline.GameApi;

public sealed class MatchEquipment(Database db)
{
    public sealed record Opponent(string OpponentUserId);
    public sealed record CueSelection(long ProductId,int FirstShot);
    public static void Map(WebApplication app)
    {
        var group = app.MapGroup("/api/matches/{id}/equipment").RequireAuthorization();
        group.MapGet("", (string id, ClaimsPrincipal user, MatchEquipment service) => service.Read(id, Guid.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!)));
        group.MapPost("/cue", (string id,CueSelection input,ClaimsPrincipal user,MatchEquipment service)=>service.SelectCue(id,Guid.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!),input));
        app.MapGet("/api/me/cue", (ClaimsPrincipal user, MatchEquipment service) => service.CurrentProfile(Guid.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!))).RequireAuthorization();
        CueProgress.Map(app);
        // Friendly matches have no settlement registration but use the same immutable equipment contract.
        group.MapPost("", (string id, Opponent input, ClaimsPrincipal user, MatchEquipment service) =>
            Guid.TryParse(input.OpponentUserId, out var opponent) ? service.Freeze(id, Guid.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!), opponent, true) : throw new ApiFault(400, "InvalidOpponent"));
    }
    public async Task<MatchEquipmentSnapshot> Read(string id, Guid caller)
    {
        await using var cmd = db.Source.CreateCommand("SELECT data::text FROM match_equipment_snapshots WHERE match_id=$1 AND (user_a=$2 OR user_b=$2)");
        cmd.Parameters.AddWithValue(id); cmd.Parameters.AddWithValue(caller);
        return JsonSerializer.Deserialize<MatchEquipmentSnapshot>((string?)await cmd.ExecuteScalarAsync() ?? throw new ApiFault(404, "MatchEquipmentNotFound"), Database.Json)!;
    }
    public async Task<MatchEquipmentSnapshot> Freeze(string id, Guid a, Guid b, bool friendly = false)
    {
        if (!Guid.TryParseExact(id, "N", out _) || a == b) throw new ApiFault(400, "InvalidMatch");
        await using var c = await db.Source.OpenConnectionAsync();
        await using var tx = await c.BeginTransactionAsync();
        async Task<MatchEquipmentSnapshot?> Existing()
        {
            await using var cmd = Database.Command(c, "SELECT data::text,user_a,user_b,friendly FROM match_equipment_snapshots WHERE match_id=$1", id);
            await using var r = await cmd.ExecuteReaderAsync();
            if (!await r.ReadAsync()) return null;
            if (r.GetGuid(1) != a || r.GetGuid(2) != b || r.GetBoolean(3) != friendly) throw new ApiFault(409, "MatchEquipmentConflict");
            return JsonSerializer.Deserialize<MatchEquipmentSnapshot>(r.GetString(0), Database.Json)!;
        }
        var existing = await Existing();
        if (existing != null) return existing;
        await ServiceOperations.Require(c,"NewMatch");
        // Equipment changes lock wallets first too. Stable UUID order prevents cross-match deadlocks.
        await using (var gate = Database.Command(c, "SELECT user_id FROM wallets WHERE user_id IN ($1,$2) ORDER BY user_id FOR SHARE", a, b))
        await using (var r = await gate.ExecuteReaderAsync())
        { int count = 0; while (await r.ReadAsync()) count++; if (count != 2) throw new ApiFault(404, "UserNotFound"); }
        await using (var products = Database.Command(c, "SELECT p.id FROM shop_products p WHERE EXISTS(SELECT FROM shop_user_inventory i WHERE i.product_id=p.id AND i.user_id IN ($1,$2)) ORDER BY p.id FOR SHARE", a, b))
        await using (var r = await products.ExecuteReaderAsync()) while (await r.ReadAsync()) { }
        var range=CueProgress.TimeRange(c);
        var snapshot = new MatchEquipmentSnapshot { MatchId = id, Players = new[] { await Profile(c, a,range), await Profile(c, b,range) } };
        await using (var save = Database.Command(c, "INSERT INTO match_equipment_snapshots(match_id,user_a,user_b,data,friendly) VALUES($1,$2,$3,$4::jsonb,$5) ON CONFLICT DO NOTHING", id, a, b, JsonSerializer.Serialize(snapshot, Database.Json), friendly)) await save.ExecuteNonQueryAsync();
        var result = (await Existing())!;
        await tx.CommitAsync();
        return result;
    }
    internal async Task<MatchEquipmentProfile> CurrentProfile(Guid user)
    {
        await using var c=await db.Source.OpenConnectionAsync();
        var profile=await Profile(c,user);
        profile.Messages=Array.Empty<string>();profile.MessagePacks=Array.Empty<MatchMessagePack>();
        return profile;
    }
    public async Task<MatchEquipmentSnapshot> SelectCue(string id,Guid caller,CueSelection input)
    {
        if(input.ProductId<0||input.FirstShot<1||input.FirstShot>1000000)throw new ApiFault(400,"InvalidCueSelection");
        await using var c=await db.Source.OpenConnectionAsync();await using var tx=await c.BeginTransactionAsync();
        // Settlement locks the match first, then wallets. Never modify a settled match.
        await using(var state=Database.Command(c,"SELECT state::text FROM matches WHERE id=$1 FOR UPDATE",id))
        {
            if(await state.ExecuteScalarAsync() is string json){
                var match=JsonSerializer.Deserialize<MagicOnline.MatchSettlement.RegisteredMatch>(json,Database.Json)!;
                if((int)match.Phase!=1)throw new ApiFault(409,"MatchNotPlaying");
                int last=(match.AgreedCoinEvents??"").Split(';',StringSplitOptions.RemoveEmptyEntries).Select(r=>int.Parse(r.Split(',')[0])).DefaultIfEmpty(0).Max();
                if(input.FirstShot<=last)throw new ApiFault(409,"CueSelectionOutOfOrder");
            }
        }
        // Match the equipment lock order: wallet before snapshot.
        await using(var gate=Database.Command(c,"SELECT user_id FROM wallets WHERE user_id=$1 FOR UPDATE",caller))await gate.ExecuteScalarAsync();
        MatchEquipmentSnapshot snapshot;
        await using(var read=Database.Command(c,"SELECT data::text FROM match_equipment_snapshots WHERE match_id=$1 AND (user_a=$2 OR user_b=$2) FOR UPDATE",id,caller))
            snapshot=JsonSerializer.Deserialize<MatchEquipmentSnapshot>((string?)await read.ExecuteScalarAsync()??throw new ApiFault(404,"MatchEquipmentNotFound"),Database.Json)!;
        int seat=Array.FindIndex(snapshot.Players,p=>p.UserId==caller.ToString());
        if(seat<0)throw new ApiFault(403,"MatchEquipmentForbidden");
        var changes=(snapshot.CueSelections??Array.Empty<MatchCueSelection>()).ToList();
        if(changes.Any(s=>s.Seat==seat&&s.FirstShot>input.FirstShot))throw new ApiFault(409,"CueSelectionOutOfOrder");
        // The original snapshot remains immutable. Record which cue owns each later shot.
        var profile=await Profile(c,caller,(snapshot.Players[seat].CueTimeMin,snapshot.Players[seat].CueTimeMax),input.ProductId);
        var original=snapshot.Players[seat];
        profile.CharacterId=original.CharacterId;profile.Emotions=original.Emotions;profile.Messages=original.Messages;profile.MessagePacks=original.MessagePacks;
        changes.RemoveAll(s=>s.Seat==seat&&s.FirstShot==input.FirstShot);
        if(changes.Count>=4096)throw new ApiFault(409,"TooManyCueChanges");
        changes.Add(new MatchCueSelection{Seat=seat,FirstShot=input.FirstShot,Profile=profile});snapshot.CueSelections=changes.ToArray();
        await using(var save=Database.Command(c,"UPDATE match_equipment_snapshots SET data=$2::jsonb WHERE match_id=$1",id,JsonSerializer.Serialize(snapshot,Database.Json)))await save.ExecuteNonQueryAsync();
        if(input.ProductId==0){await using var clear=Database.Command(c,"DELETE FROM shop_user_equipment WHERE user_id=$1 AND slot='Cue'",caller);await clear.ExecuteNonQueryAsync();}
        else {await using var equip=Database.Command(c,"INSERT INTO shop_user_equipment(user_id,product_id,slot) VALUES($1,$2,'Cue') ON CONFLICT(user_id,slot) DO UPDATE SET product_id=excluded.product_id",caller,input.ProductId);await equip.ExecuteNonQueryAsync();}
        await tx.CommitAsync();return snapshot;
    }
    static async Task<MatchEquipmentProfile> Profile(NpgsqlConnection c, Guid user,(int Min,int Max)? frozenRange=null,long? selectedCue=null)
    {
        await using var cmd = Database.Command(c, ShopCatalog.Query, user, true);
        using var doc = JsonDocument.Parse((string)(await cmd.ExecuteScalarAsync())!);
        var range=frozenRange??CueProgress.TimeRange(c);
        var profile = new MatchEquipmentProfile { UserId = user.ToString(), Ability=new CueAbilitySettings(), Power=100, FollowThrough=100, Tip=100, ShotSeconds=50, CueTimeMin=range.Min,CueTimeMax=range.Max };
        var messages = new List<string>();
        var packs = new List<MatchMessagePack>();
        foreach (var p in doc.RootElement.GetProperty("Products").EnumerateArray())
        {
            var kind = p.GetProperty("Kind").GetString();
            if(kind=="Cue" && selectedCue.HasValue){if(p.GetProperty("Id").GetInt64()!=selectedCue.Value)continue;}
            else if (!p.GetProperty("Equipped").GetBoolean()) continue;
            switch (kind)
            {
                case "Cue":
                    profile.CueVisual = p.GetProperty("Visual").GetString() ?? "";
                    profile.CueId = p.GetProperty("Id").GetInt64();
                    profile.Ability=JsonSerializer.Deserialize<CueAbilitySettings>(p.GetProperty("CueAbility").GetRawText(),Database.Json)!;
                    profile.CueProgress=p.GetProperty("CueProgress").GetInt64();profile.CueSteps=p.GetProperty("CueSteps").GetInt64();profile.CuePending=p.GetProperty("CuePending").GetInt64();
                    var levels=profile.Ability.LevelsFromSteps(profile.CueSteps+profile.CuePending/profile.Ability.Reach);
                    profile.Power=levels[0];profile.FollowThrough=levels[1];profile.Tip=levels[2];profile.ShotSeconds=levels[3];profile.Guide=levels.Length>4?levels[4]:100;break;
                case "Character":
                    profile.CharacterId = p.GetProperty("Id").GetInt64();
                    profile.Emotions = JsonSerializer.Deserialize<MatchEquipmentEmotion[]>(p.GetProperty("Emotions").GetRawText(), Database.Json)!; break;
                case "MessagePack":
                    if(packs.Count>=MatchMessagePack.MaximumEquipped)break;
                    var indices = new List<int>();
                    foreach (var item in p.GetProperty("Messages").EnumerateArray())
                    {
                        string message = item.GetString()!;
                        int index = messages.IndexOf(message);
                        if (index < 0) { index = messages.Count; messages.Add(message); }
                        indices.Add(index);
                    }
                    if (indices.Count > 0) packs.Add(new MatchMessagePack { Name = p.GetProperty("Name").GetString()!, Indices = indices.ToArray() });
                    break;
            }
        }
        profile.Messages = messages.ToArray();
        if(selectedCue>0 && profile.CueId!=selectedCue)throw new ApiFault(403,"EquipmentNotOwned");
        profile.MessagePacks = packs.ToArray();
        return profile;
    }
}
