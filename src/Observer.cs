using HarmonyLib;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Services.Modding.Custom;
using SPTarkov.Server.Core.Models.Spt.Mod;
using System.Collections.Concurrent;
namespace HanaAutoCompat;

[Injectable(TypePriority=1)]
public sealed class CloneObserver(IReadOnlyList<SptMod> loaded):IOnLoad
{
    const string Owner="hana.auto.compat.observe";
    static readonly ConcurrentQueue<(string child,string source)> trace=new();
    static HashSet<System.Reflection.Assembly> registered=new();
    // Preserve SPT's implicit caller when Harmony inserts a dynamic method.
    static void Caller(ref System.Reflection.Assembly? __1)
    {
        if(__1!=null)return;
        foreach(var frame in new System.Diagnostics.StackTrace(false).GetFrames())
        {
            var a=frame.GetMethod()?.DeclaringType?.Assembly;
            if(a!=null && a!=typeof(CloneObserver).Assembly && registered.Contains(a))
            { __1=a;return; }
        }
    }
    static Harmony? hook;
    static string? failure;
    public Task OnLoadAsync(CancellationToken token=default)
    {
        try
        {
            var config=Path.Combine(Path.GetDirectoryName(typeof(CloneObserver).Assembly.Location)!,"config.json");
            using var doc=System.Text.Json.JsonDocument.Parse(File.ReadAllText(config));
            if(!doc.RootElement.GetProperty("enabled").GetBoolean())return Task.CompletedTask;
            registered=loaded.SelectMany(m=>m.Assemblies).ToHashSet();
            hook=new Harmony(Owner);
            hook.Patch(AccessTools.Method(typeof(CustomItemService),"CreateItemFromClone"),
                prefix:new HarmonyMethod(typeof(CloneObserver),nameof(Caller)),
                postfix:new HarmonyMethod(typeof(CloneObserver),nameof(Observe)));
        }
        catch(Exception e){failure=e.GetBaseException().Message;}
        return Task.CompletedTask;
    }
    static void Observe(NewItemFromCloneDetails __0, CreateItemResult __result)
    {
        if(__result?.Success==true && __0!=null)
            trace.Enqueue((__result.ItemId.ToString(),__0.ItemTplToClone.ToString()));
    }
    internal static (string child,string source)[] Finish(List<string> log)
    {
        try{hook?.Unpatch(AccessTools.Method(typeof(CustomItemService),"CreateItemFromClone"),HarmonyPatchType.All,Owner);}
        catch(Exception e){failure=e.GetBaseException().Message;}
        if(failure!=null)log.Add("observer warning "+failure);
        var observed=trace.ToArray();
        log.Add($"observed clones={observed.Length}");
        return observed;
    }
}

