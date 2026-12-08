using System.Text.Json;
using System.Reflection;
using MagicOnline.GameApi;
using Microsoft.Extensions.Configuration;
using Npgsql;
var config=new ConfigurationBuilder().AddUserSecrets<Database>().Build();
var cs=new NpgsqlConnectionStringBuilder(config.GetConnectionString("GameDb"));
if(cs.Host!="localhost"&&cs.Host!="127.0.0.1")throw new Exception("Local database only");
await using var source=NpgsqlDataSource.Create(cs.ConnectionString);
await using var query=source.CreateCommand("SELECT p.id,p.name,p.price_gem,p.visible,p.purchasable,c.ability->>'Grade',c.visual FROM shop_products p JOIN shop_cues c ON c.product_id=p.id WHERE c.visual LIKE 'Gameplay/ClassicCues20261206/%' ORDER BY p.sort_order");
var rows=new List<object>();
await using(var reader=await query.ExecuteReaderAsync())while(await reader.ReadAsync()){
 if(reader.GetInt32(2)!=0||!reader.GetBoolean(3)||!reader.GetBoolean(4)||reader.GetString(5)!="C")throw new Exception("Catalog setting mismatch");
 rows.Add(new {Id=reader.GetInt64(0),Name=reader.GetString(1),Price=0,Grade="C",Visual=reader.GetString(6)});
}
if(rows.Count!=5)throw new Exception("Expected five classics");
string sql=(string)typeof(ShopCatalog).GetField("Query",BindingFlags.Static|BindingFlags.NonPublic)!.GetRawConstantValue()!;
await using var catalog=source.CreateCommand(sql);catalog.Parameters.AddWithValue(Guid.Empty);catalog.Parameters.AddWithValue(false);
using var json=JsonDocument.Parse((string)(await catalog.ExecuteScalarAsync())!);
var products=json.RootElement.GetProperty("Products").EnumerateArray().Where(p=>p.GetProperty("Visual").GetString()!.StartsWith("Gameplay/ClassicCues20261206/")).ToArray();
if(products.Length!=5||products.Any(p=>p.GetProperty("PriceGem").GetInt32()!=0||!p.GetProperty("Purchasable").GetBoolean()||p.GetProperty("CueAbility").GetProperty("Grade").GetString()!="C"))throw new Exception("Shop API query mismatch");
Console.WriteLine(JsonSerializer.Serialize(rows,new JsonSerializerOptions{WriteIndented=true,Encoder=System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping}));
Console.WriteLine("PASS: five C-grade free products visible in admin database and actual shop catalog query");
