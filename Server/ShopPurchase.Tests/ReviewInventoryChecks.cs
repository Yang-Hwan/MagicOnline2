using System.Reflection;
using System.Text.Json;
using Assets.Scripts.Prack.BackSys.GameData;
using MagicOnline.GameApi;
using Npgsql;

static class ReviewInventoryChecks
{
    // Use the isolated shop fixture. Both players bought cue 1 before it was delisted.
    public static async Task Run(NpgsqlDataSource source, Guid reviewer, Guid ordinary, Action<bool,string> check)
    {
        var db = new Database(source);
        var equipment = new ShopEquipment(db);
        var matches = new MatchEquipment(db);
        var query = (string)typeof(ShopCatalog).GetField("Query", BindingFlags.Static | BindingFlags.NonPublic)!.GetRawConstantValue()!;
        async Task Sql(string sql) { await using var cmd = source.CreateCommand(sql); await cmd.ExecuteNonQueryAsync(); }
        async Task<HashSet<long>> Products(Guid member, bool inventory = true)
        {
            await using var cmd = source.CreateCommand(query);
            cmd.Parameters.AddWithValue(member);
            cmd.Parameters.AddWithValue(inventory);
            using var doc = JsonDocument.Parse((string)(await cmd.ExecuteScalarAsync())!);
            return doc.RootElement.GetProperty("Products").EnumerateArray().Select(p => p.GetProperty("Id").GetInt64()).ToHashSet();
        }
        async Task Denied(string kind, long id)
        {
            try { await equipment.Set(reviewer,new(kind,id,true)); }
            catch (ApiFault error) when (error.Message=="EquipmentNotOwned") { check(true,"review cannot equip hidden "+kind); return; }
            throw new Exception($"Unexpected review access to {kind} {id}");
        }

        await Sql($"""
            UPDATE shop_cues SET ability=jsonb_set(ability,ARRAY['Grade'],'"S"') WHERE product_id=6;
            UPDATE users SET store_reviewer=true WHERE id='{reviewer}';
            -- Simulate an expired grant already stored under migration 050.
            INSERT INTO shop_user_inventory(user_id,product_id,review_only) VALUES('{reviewer}',8,true);
            SELECT sync_review_inventory('{reviewer}');
            UPDATE shop_user_inventory SET acquired_at=now()-interval '2 years' WHERE user_id='{reviewer}' AND product_id=6;
            """);
        var listed = await Products(reviewer,false);
        listed.Remove(4); // A gem pack is never an equipment grant.
        listed.Add(1);    // Purchased before review access.
        check((await Products(reviewer)).SetEquals(listed) && listed.Contains(6) && !listed.Overlaps([5,7,8]),
              "review follows storefront including non-purchasable S, excluding hidden, scheduled and expired");
        await using (var checkDraft = source.CreateCommand($"SELECT count(*) FROM shop_user_inventory WHERE user_id='{reviewer}' AND product_id=5"))
            check((long)(await checkDraft.ExecuteScalarAsync())! == 0,"review does not grant a hidden draft");
        await equipment.Set(reviewer,new("Cue",6,true));
        await equipment.Set(reviewer,new("Character",2,true));
        await equipment.Set(reviewer,new("MessagePack",3,true));
        async Task<MatchEquipmentProfile> Profile() =>
            (await matches.Freeze(Guid.NewGuid().ToString("N"),reviewer,ordinary,true)).Players[0];
        var before = await Profile();
        check(before.CueId==6 && before.Ability.Grade=="S" && before.CharacterId==2 && before.Messages.Length>0,
              "review S cue has no time limit based on grant age");

        await Sql($"""
            INSERT INTO shop_cue_progress(user_id,product_id,shots) VALUES('{reviewer}',6,123);
            UPDATE shop_products SET visible=false WHERE id IN (2,6);
            UPDATE shop_products SET sale_ends_at=now() WHERE id=3;
            UPDATE shop_products SET sale_starts_at=now() WHERE id=7;
            """);
        var active = await Products(reviewer);
        check(!active.Overlaps([2,3,6]) && active.Contains(7) && active.Contains(1),"review reacts to visibility and both time boundaries");
        check((await Products(ordinary)).IsSupersetOf([1,2,3]),"review filtering preserves ordinary purchases");
        var hidden = await Profile();
        check(hidden.CueId==0 && hidden.CharacterId==0 && hidden.Messages.Length==0,"review hidden equipment is absent from new matches");
        await Denied("Cue",6);
        await Denied("Character",2);
        await Denied("MessagePack",3);
        await Sql("""
            UPDATE shop_products SET visible=true WHERE id IN (2,5,6);
            UPDATE shop_products SET sale_ends_at=NULL WHERE id=3;
            INSERT INTO shop_products(id,kind,name,price_gem,visible) OVERRIDING SYSTEM VALUE
                SELECT n,'MessagePack','pack-'||n,0,n<>16 FROM generate_series(13,16) n;
            INSERT INTO shop_message_packs SELECT n,'test' FROM generate_series(13,16) n;
            INSERT INTO shop_messages SELECT n,1,'text-'||n FROM generate_series(13,16) n;
            """);
        var restored = await Profile();
        check(restored.CueId==6 && restored.CueProgress==123 && restored.CharacterId==2,"review relisting restores growth and equipment");
        check((await Products(reviewer)).Contains(5) && !(await Products(reviewer)).Contains(16),"review grants newly displayed drafts only");
        foreach (var id in new[]{12,13,14,15}) await equipment.Set(reviewer,new("MessagePack",id,true));
        await Sql("UPDATE shop_products SET visible=false WHERE id=3; UPDATE shop_products SET visible=true WHERE id=16");
        await equipment.Set(reviewer,new("MessagePack",16,true));
        await Sql("UPDATE shop_products SET visible=true WHERE id=3");
        var packs = (await Profile()).MessagePacks;
        check(packs.Length==5 && packs.Any(p=>p.Name=="pack-16"),"review hidden pack frees a slot and cannot return as a sixth selection");
        await Sql($"UPDATE users SET store_reviewer=false WHERE id='{reviewer}'; SELECT sync_review_inventory('{reviewer}');");
        check((await Products(reviewer)).SetEquals([1]),"review deactivation keeps the original purchase only");
    }
}
