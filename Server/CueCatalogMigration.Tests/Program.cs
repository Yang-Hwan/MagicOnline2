using System.Text.Json.Nodes;
using MagicOnline.GameApi;
using Microsoft.Extensions.Configuration;
using Npgsql;
var config=new ConfigurationBuilder().AddUserSecrets<Database>().Build();
var cs=new NpgsqlConnectionStringBuilder(config.GetConnectionString("GameDb"));
if(cs.Host is not ("localhost" or "127.0.0.1"))throw new Exception("Local test database only");
await using var root=NpgsqlDataSource.Create(cs.ConnectionString);
string schema="cue_catalog_test_"+Guid.NewGuid().ToString("N");
await using(var create=root.CreateCommand("CREATE SCHEMA "+schema))await create.ExecuteNonQueryAsync();
try {
 cs.SearchPath=schema;await using var source=NpgsqlDataSource.Create(cs.ConnectionString);
 var db=new Database(source);await db.Migrate();await using var c=await source.OpenConnectionAsync();
 int checks=0;void Check(bool ok,string label){if(!ok)throw new Exception(label);checks++;Console.WriteLine("PASS "+label);}
 async Task<object?> Query(string sql,params object[] args){await using var q=Database.Command(c,sql,args);return await q.ExecuteScalarAsync();}
 var expected=JsonNode.Parse(await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory,"snapshot.json")))!;
 Check(expected["products"]!.AsArray().Count==51,"51 production cues exported without test-only products");
 async Task Verify(){
  foreach(var item in expected["products"]!.AsArray()){
   string visual=item!["cue"]!["visual"]!.GetValue<string>();
   var actual=JsonNode.Parse((string)(await Query("SELECT jsonb_build_object('product',to_jsonb(p)-'id'-'revision'-'updated_at','cue',to_jsonb(c)-'product_id')::text FROM shop_products p JOIN shop_cues c ON c.product_id=p.id WHERE c.visual=$1",visual))!);
   Check(JsonNode.DeepEquals(item,actual),"Exact catalog fields: "+visual.Split('/').Last());
  }
 }
 await Verify();
 var seraphim=(long)(await Query("SELECT product_id FROM shop_cues WHERE visual LIKE '%/Seraphim'"))!;
 // Give the target a different ID, as can happen on another machine.
 long remapped=(long)(await Query("INSERT INTO shop_products(kind,name,price_gem) VALUES('Cue','target-ID-test',0) RETURNING id"))!;
 await Query("UPDATE shop_cues SET product_id=$2 WHERE product_id=$1",seraphim,remapped);
 await Query("DELETE FROM shop_products WHERE id=$1",seraphim);
 var user=Guid.NewGuid();
 await Query("INSERT INTO users(id,login_id,normalized_login,password_hash,nickname) VALUES($1,'migration-test','migration-test','unused','test')",user);
 await Query("INSERT INTO wallets(user_id,coin,jem) VALUES($1,12345,678)",user);
 await Query("INSERT INTO shop_user_inventory(user_id,product_id,cue_ability) SELECT $1,product_id,ability FROM shop_cues WHERE product_id=$2",user,remapped);
 await Query("INSERT INTO shop_user_equipment(user_id,slot,product_id) VALUES($1,'Cue',$2)",user,remapped);
 await Query("INSERT INTO shop_cue_progress(user_id,product_id,shots,steps,progress) VALUES($1,$2,19,2,1)",user,remapped);
 const string memberSql="SELECT jsonb_build_object('wallet',(SELECT to_jsonb(w) FROM wallets w WHERE user_id=$1),'inventory',(SELECT jsonb_agg(to_jsonb(i)) FROM shop_user_inventory i WHERE user_id=$1),'equipment',(SELECT jsonb_agg(to_jsonb(e)) FROM shop_user_equipment e WHERE user_id=$1),'growth',(SELECT jsonb_agg(to_jsonb(g)) FROM shop_cue_progress g WHERE user_id=$1))::text";
 string memberBefore=(string)(await Query(memberSql,user))!;
 const string otherSql="SELECT jsonb_build_object('products',(SELECT jsonb_agg(to_jsonb(p) ORDER BY id) FROM shop_products p WHERE kind<>'Cue'),'codes',(SELECT jsonb_agg(r) FROM charts h,jsonb_array_elements(h.rows) r WHERE h.name='CommonCode' AND r->>'GrpCd'<>'Cue'),'charts',(SELECT jsonb_agg(to_jsonb(h) ORDER BY name) FROM charts h WHERE name<>'CommonCode'))::text";
 string otherBefore=(string)(await Query(otherSql))!;
 string backupBefore=(string)(await Query("SELECT snapshot::text FROM cue_catalog_migration_backups WHERE migration='033_local_cue_catalog_20261208'"))!;
 await Query("UPDATE shop_cues SET ability=jsonb_set(ability,'{Initial}','[1,1,1,1,1]'::jsonb) WHERE product_id=$1",remapped);
 string sql=await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory,"Migrations","033_local_cue_catalog_20261208.sql"));
 async Task Apply(){await using var tx=await c.BeginTransactionAsync();await Query(sql);await tx.CommitAsync();}
 await Apply();await Verify();
 Check((long)(await Query("SELECT product_id FROM shop_cues WHERE visual LIKE '%/Seraphim'"))! ==remapped,"existing target ID preserved despite different local IDs");
 Check((string)(await Query(memberSql,user))! ==memberBefore,"wallet, owned ability, equipment and growth unchanged");
 Check((string)(await Query(otherSql))! ==otherBefore,"other shop products, common-code groups and charts unchanged");
 Check((string)(await Query("SELECT snapshot::text FROM cue_catalog_migration_backups WHERE migration='033_local_cue_catalog_20261208'"))! ==backupBefore,"original pre-migration catalog backup preserved");
 string revisions=(string)(await Query("SELECT jsonb_agg(jsonb_build_array(id,revision,updated_at) ORDER BY id)::text FROM shop_products"))!;
 await Apply();Check((string)(await Query("SELECT jsonb_agg(jsonb_build_array(id,revision,updated_at) ORDER BY id)::text FROM shop_products"))! ==revisions,"repeat apply does not alter revisions or timestamps");
 Console.WriteLine($"PASS: {checks} migration checks; live data unchanged");
} finally {await using var drop=root.CreateCommand("DROP SCHEMA "+schema+" CASCADE");await drop.ExecuteNonQueryAsync();}
