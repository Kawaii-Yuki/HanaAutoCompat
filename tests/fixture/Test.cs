using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Services.Modding.Custom;
using SPTarkov.Server.Core.Models.Spt.Mod;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Utils.Cloners;

[Injectable(TypePriority=OnLoadOrder.Preload)]
public class Fixture(TemplateTable db,CustomItemService service,ICloner cloner):IOnLoad
{
 public Task OnLoadAsync(CancellationToken token=default)
 {
  var source=new MongoId("648067db042be0705c0b3009");
  var host=new MongoId("5cdaa99dd7f00c002412d0b2");
  var h=new MongoId("fafafafafafafafafafafa10");
  var template=db.Items[source];
  for(int i=1;i<=5;i++)
  {
   var id=new MongoId("fafafafafafafafafafafa0"+i);
   var result=service.CreateItemFromClone(new NewItemFromCloneDetails{
    ItemTplToClone=source,NewId=id,ParentId=template.Parent,NewItemName="fixture"+i,
    AddToHandbook=false,AddToFleaPriceDb=false,AddToWeaponShelf=false,Locales=new()
   },typeof(Fixture).Assembly);
   if(!result.Success)throw new Exception("fixture clone");
   var p=db.Items[id].Properties!;
   p.ConflictingItems=[];
   if(i==2)p.Prefab=cloner.Clone(p.Prefab)! with {Path="dedicated.bundle"};
   if(i==5)p.Prefab=cloner.Clone(p.Prefab)! with {Path=p.Prefab!.Path![..^7]+"_gold.bundle"};
   if(i==3)p.ConflictingItems.Add(host);
  }
  var copy=cloner.Clone(db.Items[host])! with {Id=h};
  db.Items[h]=copy;
  var filter=copy.Properties!.Slots!.Single(x=>x.Name=="mod_foregrip").Properties!.Filters!.Single();
  filter.Filter!.Remove(new MongoId("64806bdd26c80811d408d37a"));
  Console.WriteLine("[Fixture] ready");
  return Task.CompletedTask;
 }
}

