using System.Text.Json;
using SPTarkov.Server.Core.Models.Common;
namespace HanaAutoCompat;
public partial class Compatibility
{
    static readonly Dictionary<string,string> Classes=new(){
        ["mod_foregrip"]="55818af64bdc2d5b648b4570",
        ["mod_pistol_grip"]="55818a684bdc2ddd698b456d",
        ["mod_tactical"]="55818b164bdc2ddc698b456c",
        ["mod_scope"]="55818ad54bdc2ddc698b4569",
        ["mod_sight_front"]="55818ac54bdc2d5b648b456e",
        ["mod_sight_rear"]="55818ac54bdc2d5b648b456e"
    };
    // Only treat a declared clone as additional evidence, never as a universal adapter.
    static Dictionary<string,string> Origins(HashSet<string> blocked)
    {
        var map=new Dictionary<string,string>();
        var options=new EnumerationOptions{RecurseSubdirectories=true,AttributesToSkip=FileAttributes.ReparsePoint};
        foreach(var file in Directory.EnumerateFiles("user/mods","*.json",options))
        {
            var path=file.Replace('\\','/').ToLowerInvariant();
            if(!(path.Contains("/db/customitems/")||path.Contains("/db/packs/")&&path.Contains("/database/")||
                 path.Contains("/items/")||path.EndsWith("/items.json")||path.EndsWith("/custom_items.json")))continue;
            using var doc=JsonDocument.Parse(File.ReadAllText(file),
                new JsonDocumentOptions{AllowTrailingCommas=true,CommentHandling=JsonCommentHandling.Skip});
            void Read(string id,JsonElement e)
            {
                if(e.ValueKind!=JsonValueKind.Object)return;
                if(e.TryGetProperty("sptID",out var alt)&&alt.ValueKind==JsonValueKind.String)id=alt.GetString()!;
                id=id.ToLowerInvariant();
                if(id.Length!=24||!id.All(char.IsAsciiHexDigit))return;
                if(e.TryGetProperty("enable",out var on)&&on.ValueKind==JsonValueKind.False)blocked.Add(id);
                if(e.TryGetProperty("enableCloneCompats",out var flag)&&flag.ValueKind!=JsonValueKind.True)blocked.Add(id);
                if(e.TryGetProperty("clone",out var src)||e.TryGetProperty("itemTplToClone",out src))
                {
                    if(src.ValueKind!=JsonValueKind.String)return;
                    var source=src.GetString()!.ToLowerInvariant();
                    if(!map.TryAdd(id,source)&&map[id]!=source)blocked.Add(id);
                }
            }
            var root=doc.RootElement;
            if(root.ValueKind!=JsonValueKind.Object)continue;
            if(root.TryGetProperty("newId",out var id)&&id.ValueKind==JsonValueKind.String)Read(id.GetString()!,root);
            foreach(var pair in root.EnumerateObject())Read(pair.Name,pair.Value);
        }
        return map;
    }
    void Discover(Config cfg,HashSet<string> deny,HashSet<object> shared,Dictionary<string,Action> plan,List<string> log)
    {
        var enabled=cfg.discover!.ToHashSet();
        if(!enabled.IsSubsetOf(Classes.Keys))throw new InvalidDataException("Unknown discovery slot");
        string Family(string key)=>key.StartsWith("mod_tactical_")?"mod_tactical":
            key.StartsWith("mod_scope_")?"mod_scope":key;
        var blocked=new HashSet<string>();
        var origins=Origins(blocked);
        foreach(var (child,source) in captured)
            if(!origins.TryAdd(child,source)&&origins[child]!=source)blocked.Add(child);
        var edges=new HashSet<(string,string)>();
        var inherited=new Dictionary<string,string>();
        var live=db.Items.ToDictionary(x=>x.Key.ToString(),x=>x.Value);
        using var vanilla=JsonDocument.Parse(File.ReadAllText("SPT_Data/database/templates/items.json"));
        var stock=new HashSet<string>();
        var refs=new Dictionary<(string,string),HashSet<string>>();
        foreach(var t in vanilla.RootElement.EnumerateObject())
        {
            stock.Add(t.Name);
            if(!t.Value.GetProperty("_props").TryGetProperty("Slots",out var slots)||slots.ValueKind!=JsonValueKind.Array)continue;
            foreach(var s in slots.EnumerateArray())
            {
                var name=s.GetProperty("_name").GetString()!;
                if(!enabled.Contains(name))
                {
                    var family=Family(name);
                    if(name==family||!enabled.Contains(family)||!int.TryParse(name[(family.Length+1)..],out _))continue;
                    enabled.Add(name);
                }
                var fs=s.GetProperty("_props").GetProperty("filters");
                if(fs.GetArrayLength()!=1)continue;
                refs[(name,t.Name)]=fs[0].GetProperty("Filter").EnumerateArray().Select(x=>x.GetString()!).ToHashSet();
            }
        }
        bool Blocks(string a,string b)=>live[a].Properties!.ConflictingItems?.Any(x=>x.ToString()==b||x.ToString()==live[b].Parent.ToString())==true;
        foreach(var name in enabled.Order())
        {
            var baseline=refs.Where(r=>r.Key.Item1==name).ToDictionary(x=>x.Key.Item2,x=>x.Value);
            var current=new Dictionary<string,HashSet<string>>();
            var writers=new Dictionary<string,Action<string>>();
            foreach(var (id,t) in live)
            {
                var slots=t.Properties?.Slots?.Where(s=>s.Name==name).ToArray();
                if(slots?.Length!=1)continue;
                var slot=slots[0];
                var fs=slot.Properties?.Filters?.ToArray();
                if(fs?.Length!=1||fs[0].Filter is not {} list)continue;
                current[id]=list.Select(x=>x.ToString()).ToHashSet();
                if(deny.Contains(id)||shared.Contains(list)||fs[0].Shift!=0)continue;
                using var doc=JsonDocument.Parse(json.Serialize(slot)!);
                var s=doc.RootElement;
                if(!s.TryGetProperty("_proto",out var proto)||proto.GetString()!="55d30c4c4bdc2db4468b457e"||
                    new[]{"_required","_isPlateSlot","_isPatronSlot","_mergeSlotWithChildren"}.Any(k=>!s.TryGetProperty(k,out var flag)||flag.ValueKind!=JsonValueKind.False)||
                    s.GetProperty("_props").GetProperty("filters")[0].EnumerateObject().Any(p=>p.Name!="Filter"&&p.Name!="Shift"))continue;
                writers[id]=part=>list.Add(new MongoId(part));
            }
            // Full acceptance signatures across stock hosts, before and after other mods.
            static Dictionary<string,HashSet<string>> Invert(Dictionary<string,HashSet<string>> table)
            {
                var result=new Dictionary<string,HashSet<string>>();
                foreach(var (h,parts) in table)foreach(var p in parts)
                {
                    if(!result.TryGetValue(p,out var hosts))result[p]=hosts=new();
                    hosts.Add(h);
                }
                return result;
            }
            var before=Invert(baseline);
            var after=Invert(current.Where(p=>baseline.ContainsKey(p.Key)).ToDictionary());
            var start=plan.Count;
            foreach(var (host,write) in writers.OrderBy(x=>x.Key))
            {
                if(stock.Contains(host)||name!=Family(name))continue;
                var core=current[host].Where(stock.Contains).ToHashSet();
                if(core.Count<5||core.Overlaps(deny))continue;
                var witnesses=baseline.Where(x=>core.IsSubsetOf(x.Value)).Select(x=>x.Key).ToArray();
                if(witnesses.Length<5||witnesses.Any(h=>deny.Contains(h)||!current.TryGetValue(h,out var set)||!core.IsSubsetOf(set)))continue;
                foreach(var p in current[witnesses[0]].Except(current[host]).Order())
                {
                    if(!live.TryGetValue(p,out var part)||deny.Contains(p)||blocked.Contains(p)||p==host||
                       part.Parent.ToString()!=Classes[Family(name)]||part.Properties?.Prefab?.Path is not {Length:>0}||
                       part.Properties.Slots?.Any()==true||Blocks(host,p)||Blocks(p,host)||
                       !after.TryGetValue(p,out var support)||!support.IsSupersetOf(witnesses)||
                       witnesses.Any(h=>Blocks(h,p)||Blocks(p,h)))continue;
                    var anchor=core.Order().FirstOrDefault(k=>live.TryGetValue(k,out var a)&&a.Parent==part.Parent&&
                        !Blocks(host,k)&&!Blocks(k,host)&&before.TryGetValue(k,out var original)&&original.SetEquals(support)&&
                        after.TryGetValue(k,out var actual)&&actual.SetEquals(support)&&
                        (!stock.Contains(p)||before.TryGetValue(p,out var own)&&own.SetEquals(original)));
                    // One-way only. Every stock CQR host must also accept each IRBIS grip.
                    const string cqr="5a7dbfc1159bd40016548fde";
                    if(name=="mod_foregrip" && p is "6984b690b457c5047e0c01fa" or "6984b74a5aab442620032fe6")
                    {
                        if(!core.Contains(cqr)||!live.ContainsKey(cqr)||!stock.Contains(p)||
                           Blocks(host,cqr)||Blocks(cqr,host)||!before.TryGetValue(cqr,out var cqHosts)||
                           cqHosts.Count<5||!before.TryGetValue(p,out var allowed)||
                           !allowed.IsSupersetOf(cqHosts)||!support.IsSupersetOf(cqHosts))continue;
                        anchor=cqr;
                    }
                    if(anchor==null)continue;
                    if(origins.TryGetValue(p,out var src)&&(!core.Contains(src)||!live.TryGetValue(src,out var basePart)||basePart.Parent!=part.Parent||!after.TryGetValue(src,out var mask)||!mask.SetEquals(support)||!before.TryGetValue(src,out var raw)||!raw.SetEquals(support)))continue;
                    if(src!=null)anchor=src;
                    var key=host+" "+name+" "+p;
                    if(plan.TryAdd(key,()=>write(p)))log.Add($"proof {key} anchor={anchor} refs={witnesses.Length} stock={stock.Contains(p)} origin={src??"runtime"}");
                }
            }
            // A clone must independently demonstrate compatible geometry. Never infer
            // interchangeability from a base ID alone (many unique weapons reuse templates).
            foreach(var (part,source) in origins.OrderBy(x=>x.Key))
            {
                if(stock.Contains(part)||deny.Contains(part)||blocked.Contains(part)||deny.Contains(source)||
                   !live.TryGetValue(part,out var child)||child.Parent.ToString()!=Classes[Family(name)]||
                   !live.TryGetValue(source,out var parent)||parent.Parent!=child.Parent||
                   !before.TryGetValue(source,out var nativeHosts)||nativeHosts.Count==0||
                   child.Properties is not {} cp||parent.Properties is not {} pp||
                   cp.Slots?.Any()==true||pp.Slots?.Any()==true||ReferenceEquals(cp,pp))continue;
                var model=cp.Prefab?.Path;
                var original=pp.Prefab?.Path;
                if(string.IsNullOrWhiteSpace(model)||string.IsNullOrWhiteSpace(original))continue;
                var same=model==original;
                var colour=original.EndsWith(".bundle",StringComparison.Ordinal)&&
                    new[]{"_fde","_blk","_snd","_tan","_od","_gold"}.Any(c=>model==original[..^7]+c+".bundle");
                var observed=after.GetValueOrDefault(part)??new();
                // A partial registration can be an intentional restriction. Never
                // extend it to additional vanilla hosts unless all stock hosts agree.
                if(!same&&!colour&&(nativeHosts.Count<5||!observed.SetEquals(nativeHosts)))
                { log.Add($"hold {part} {name} source={source} model/coverage");continue; }
                if(!observed.IsSubsetOf(nativeHosts))continue;
                if(name!=Family(name)&&!same&&!colour)continue;
                var count=0;
                foreach(var (host,write) in writers.OrderBy(x=>x.Key))
                {
                    if(host==part||host==source||current[host].Contains(part)||
                       (!current[host].Contains(source)&&!plan.ContainsKey(host+" "+name+" "+source))||
                       Blocks(host,part)||Blocks(part,host)||Blocks(host,source)||Blocks(source,host))continue;
                    if(stock.Contains(host)&&(!nativeHosts.Contains(host)||observed.Count>0))continue;
                    if(!stock.Contains(host)&&observed.Count>0&&!observed.SetEquals(nativeHosts))continue;
                    if(!(same||colour)&&!observed.SetEquals(nativeHosts))continue;
                    var key=host+" "+name+" "+part;
                    if(plan.TryAdd(key,()=>write(part)))
                    {
                        count++;
                        var reason=same?"prefab":colour?"colour":"full";
                        log.Add($"proof {key} anchor={source} refs={nativeHosts.Count} stock=False origin={source} mode={reason}");
                    }
                    else if(!stock.Contains(host))count++;
                }
                if(count==0)continue;
                inherited[part]=source;
                foreach(var conflict in pp.ConflictingItems??[])
                    if(conflict.ToString()!=part)edges.Add((part,conflict.ToString()));
                foreach(var (other,item) in live)
                    if(other!=part && item.Properties?.ConflictingItems?.Contains(new MongoId(source))==true)
                        edges.Add((other,part));
            }
            log.Add($"scan {name} hosts={current.Count} stock={baseline.Count} new={plan.Count-start}");
        }
        // Cross-slot inheritance uses explicit source membership, not the mount name.
        // Require full stock evidence or a clone with a matching retexture stem.
        var native=new Dictionary<string,HashSet<(string,string)>>();
        foreach(var item in vanilla.RootElement.EnumerateObject())
        {
            if(!item.Value.GetProperty("_props").TryGetProperty("Slots",out var slots)||slots.ValueKind!=JsonValueKind.Array)continue;
            foreach(var slot in slots.EnumerateArray())
            {
                var key=slot.GetProperty("_name").GetString()!;
                foreach(var f in slot.GetProperty("_props").GetProperty("filters").EnumerateArray())
                foreach(var k in f.GetProperty("Filter").EnumerateArray())
                {
                    var id=k.GetString()!;
                    if(!native.TryGetValue(id,out var group))native[id]=group=new();
                    group.Add((item.Name,key));
                }
            }
        }
        var accepted=new Dictionary<string,List<(string part,string mode,int refs)>>();
        foreach(var (part,source) in origins)
        {
            if(stock.Contains(part)||blocked.Contains(part)||deny.Contains(part)||deny.Contains(source)||
               !live.TryGetValue(part,out var child)||!live.TryGetValue(source,out var parent)||
               child.Parent!=parent.Parent||!native.TryGetValue(source,out var required)||required.Count<10||
               !Classes.Any(x=>enabled.Contains(x.Key)&&x.Value==child.Parent.ToString())||
               child.Properties is not {} cp||parent.Properties is not {} pp||ReferenceEquals(cp,pp)||
               cp.Slots?.Any()==true||pp.Slots?.Any()==true||cp.Prefab?.Path is not {Length:>0} path||
               pp.Prefab?.Path is not {Length:>0} orig)continue;
            var id=new MongoId(part);
            int matched=required.Count(pair=>live.TryGetValue(pair.Item1,out var t)&&
                t.Properties?.Slots?.Any(s=>s.Name==pair.Item2&&s.Properties?.Filters?.Any(f=>f.Filter?.Contains(id)==true)==true)==true);
            bool retex=Path.GetFileName(path)==Path.GetFileNameWithoutExtension(orig)+"_retex.bundle"&&matched>=5;
            if(matched!=required.Count&&!retex)continue;
            if(!accepted.TryGetValue(source,out var parts))accepted[source]=parts=new();
            parts.Add((part,retex?"retex":"all-stock",matched));
        }
        foreach(var (host,t) in live)
        {
            if(deny.Contains(host)||t.Properties?.Slots is not {} slots)continue;
            foreach(var slot in slots)
            {
                var name=slot.Name;
                if(name==null||!System.Text.RegularExpressions.Regex.IsMatch(name,@"^mod_(tactical|scope|mount|sight_front|sight_rear|foregrip|pistol_grip)(_?[0-9]+)?$")||
                   slots.Count(q=>q.Name==name)!=1||slot.Properties?.Filters?.ToArray() is not [var filter]||
                   filter.Filter is not {} list||shared.Contains(list)||filter.Shift!=0)continue;
                foreach(var srcId in list)
                {
                    var source=srcId.ToString();
                    if(!accepted.TryGetValue(source,out var parts)||Blocks(host,source)||Blocks(source,host))continue;
                    using var doc=JsonDocument.Parse(json.Serialize(slot)!);
                    var root=doc.RootElement;
                    if(!root.TryGetProperty("_proto",out var proto)||proto.GetString()!="55d30c4c4bdc2db4468b457e"||
                       new[]{"_required","_isPlateSlot","_isPatronSlot","_mergeSlotWithChildren"}.Any(k=>!root.TryGetProperty(k,out var flag)||flag.ValueKind!=JsonValueKind.False)||
                       root.GetProperty("_props").GetProperty("filters")[0].EnumerateObject().Any(x=>x.Name!="Filter"&&x.Name!="Shift"))continue;
                    foreach(var (part,mode,count) in parts)
                    {
                        var id=new MongoId(part);
                        if(part==host||list.Contains(id)||Blocks(host,part)||Blocks(part,host))continue;
                        var key=host+" "+name+" "+part;
                        if(!plan.TryAdd(key,()=>list.Add(id)))continue;
                        log.Add($"proof {key} anchor={source} refs={count} stock=False origin={source} mode={mode}");
                        if(!inherited.TryAdd(part,source))continue;
                        foreach(var conflict in live[source].Properties!.ConflictingItems??[])
                            if(conflict.ToString()!=part)edges.Add((part,conflict.ToString()));
                        foreach(var (other,item) in live)
                            if(other!=part&&item.Properties?.ConflictingItems?.Contains(srcId)==true)edges.Add((other,part));
                    }
                }
            }
        }
        foreach(var (child,source) in inherited)
        foreach(var (other,otherSource) in inherited)
            if(child!=other&&live[source].Properties!.ConflictingItems?.Contains(new MongoId(otherSource))==true)
                edges.Add((child,other));
        // Replace only the changed collection, protecting shallow copies.
        foreach(var (left,right) in edges.OrderBy(e=>e.Item1).ThenBy(e=>e.Item2))
        {
            var props=live[left].Properties!;
            var id=new MongoId(right);
            if(props.ConflictingItems?.Contains(id)==true)continue;
            plan.TryAdd(left+" conflict "+right,()=>props.ConflictingItems=[..props.ConflictingItems??[],id]);
        }
        log.Add($"templates={live.Count} origins={origins.Count} optouts={blocked.Count}");
    }
}




