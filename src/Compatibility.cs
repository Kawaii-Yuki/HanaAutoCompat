using System.Text.Json;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Utils;
namespace HanaAutoCompat;

public record Part(string id,string path,string parent);
public record Rule(Part anchor, Part variant);
public record Group(Part[] targets, Part[] references, Rule[] rules);
public record Config(bool enabled,bool dryRun,string[] deny,Group[] groups, string[]? discover=null,string[]? variants=null);

[Injectable(TypePriority=9900000)]
public partial class Compatibility(TemplateTable db,JsonUtil json):IOnLoad
{
    private int ran;
    private (string child,string source)[] captured=[];
    public Task OnLoadAsync(CancellationToken cancellationToken=default)
    {
        if(Interlocked.Exchange(ref ran,1)!=0) return Task.CompletedTask;
        var dir=Path.GetDirectoryName(typeof(Compatibility).Assembly.Location)!;
        var log=new List<string>{DateTime.UtcNow.ToString("O")};
        captured=CloneObserver.Finish(log);
        try
        {
            var cfg=JsonSerializer.Deserialize<Config>(File.ReadAllText(Path.Combine(dir,"config.json")),
                new JsonSerializerOptions{RespectRequiredConstructorParameters=true,RespectNullableAnnotations=true,
                    UnmappedMemberHandling=System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow})!;
            if(!cfg.enabled) log.Add("disabled");
            else Apply(cfg,log);
        }
        catch(Exception e){log.Add("STOP "+e.Message);}
        foreach(var line in log.Where(x=>!x.StartsWith("proof ")&&!x.StartsWith("added ")&&!x.StartsWith("hold "))) Console.WriteLine("[HanaAutoCompat] "+line);
        try{File.WriteAllLines(Path.Combine(dir,"audit.log"),log);}
        catch(Exception e){Console.WriteLine("[HanaAutoCompat] "+e.Message);}
        return Task.CompletedTask;
    }

    void Apply(Config cfg,List<string> log)
    {
        var planned=new Dictionary<string,Action>();
        if(cfg.deny.Any(id=>id is null || id.Length!=24 || !id.All(char.IsAsciiHexDigit)))
            throw new InvalidDataException("Invalid deny ID. Expected exactly 24 hexadecimal characters.");
        var deny=cfg.deny.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var items=db.Items;
        // Cloned templates can share mutable filter collections despite distinct IDs.
        var seen=new HashSet<object>(ReferenceEqualityComparer.Instance);
        var shared=new HashSet<object>(ReferenceEqualityComparer.Instance);
        foreach(var item in items.Values)
        {
            if(item.Properties?.Slots is not {} slots) continue;
            foreach(var slot in slots)
            {
                if(slot?.Properties?.Filters is not {} filters) continue;
                foreach(var filter in filters)
                    if(filter?.Filter is {} list && !seen.Add(list)) shared.Add(list);
            }
        }
        static bool ColourPair(Part a,Part b)
        {
            const string prefix="assets/content/items/mods/foregrips/foregrip_all_";
            if(!a.path.StartsWith(prefix,StringComparison.Ordinal) ||
               !a.path.EndsWith(".bundle",StringComparison.Ordinal)) return false;
            var stem=a.path[..^7];
            return b.path==stem+"_fde.bundle" || b.path==stem+"_snd.bundle";
        }
        var grip="55818af64bdc2d5b648b4570";
        bool Match(Part p)
        {
            if(p.id.Length!=24||string.IsNullOrWhiteSpace(p.path)||deny.Contains(p.id)||!System.Text.RegularExpressions.Regex.IsMatch(p.id,"^[a-f0-9]{24}$"))return false;
            return items.TryGetValue(new MongoId(p.id),out var t)&&t.Parent.ToString()==p.parent
                &&t.Properties?.Prefab?.Path==p.path;
        }
        bool Conflict(Part a,Part b)=>items[new MongoId(a.id)].Properties!.ConflictingItems?
            .Any(x=>x.ToString()==b.id||x.ToString()==b.parent)==true;

        foreach(var g in cfg.groups)
        foreach(var t in g.targets)
        foreach(var rule in g.rules)
        {
            var a=rule.anchor;
            var b=rule.variant;
            var key=t.id+" mod_foregrip "+b.id;
            try
            {
                if(!Match(t)||!Match(a)||!Match(b)||a.parent!=grip||b.parent!=grip||
                   t.parent!="55818a104bdc2db9688b4569"||
                   items[new MongoId(b.id)].Properties!.Slots?.Any()==true||
                   g.references.Select(x=>x.id).Distinct().Count()<2)
                {log.Add("skip identity/deny "+key);continue;}
                if(!ColourPair(a,b)){log.Add("skip model "+key);continue;}
                var aid=new MongoId(a.id);
                var bid=new MongoId(b.id);
                Action? add=null;
                foreach(var host in g.references.Append(t))
                {
                    if(!Match(host)||Conflict(host,b)||Conflict(b,host)||Conflict(host,a)||Conflict(a,host))
                        throw new InvalidDataException("identity/conflict");
                    var slot=items[new MongoId(host.id)].Properties!.Slots!.Single(x=>x.Name=="mod_foregrip");
                    var filter=slot.Properties!.Filters!.Single();
                    using var doc=JsonDocument.Parse(json.Serialize(slot)!);
                    var root=doc.RootElement;
                    var f=root.GetProperty("_props").GetProperty("filters")[0];
                    if(shared.Contains(filter.Filter!)) throw new InvalidDataException("shared slot filter");
                    if(filter.Shift!=0 || root.GetProperty("_required").GetBoolean()||
                       root.GetProperty("_isPlateSlot").GetBoolean()||
                       root.GetProperty("_isPatronSlot").GetBoolean()||
                       root.GetProperty("_mergeSlotWithChildren").GetBoolean()||
                       root.GetProperty("_proto").GetString()!="55d30c4c4bdc2db4468b457e"||
                       f.EnumerateObject().Any(x=>x.Name!="Filter"&&x.Name!="Shift")||
                       !filter.Filter!.Contains(aid)) throw new InvalidDataException("restricted/anchor");
                    if(ReferenceEquals(host,t))
                    {
                        if(!filter.Filter.Contains(bid)) add=()=>filter.Filter.Add(bid);
                    }
                    else if(host.id==t.id||!filter.Filter.Contains(bid))throw new InvalidDataException("reference");
                }
                if(add==null)log.Add("present "+key);
                else if(!planned.TryAdd(key,add))log.Add("duplicate "+key);
            }
            catch(Exception e){log.Add("skip "+key+" "+e.Message);}
        }
        if(cfg.discover is {Length:>0}) Discover(cfg,deny,shared,planned,log);
        log.Add($"planned relations={planned.Count} dryRun={cfg.dryRun}");
        foreach(var (key,add) in planned)
        {
            if(!cfg.dryRun)add();
            log.Add((cfg.dryRun?"would-add ":"added ")+key);
        }
    }
}
