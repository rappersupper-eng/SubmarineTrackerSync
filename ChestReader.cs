using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using FFXIVClientStructs.FFXIV.Client.UI.Info;
using System.Text.Json;

namespace SubmarineTrackerSync;

internal sealed class ChestReader
{
    private static readonly InventoryType[] Tabs=[InventoryType.FreeCompanyPage1,InventoryType.FreeCompanyPage2,
        InventoryType.FreeCompanyPage3,InventoryType.FreeCompanyPage4,InventoryType.FreeCompanyPage5];
    private ulong current;
    private long next,stableSince;
    private string previous="",sent="";
    internal string Status {get;private set;}="";
    internal void Reset()
    {
        current=0;
        previous=sent=Status="";
        next=0;
    }

    // Only copy values on the framework thread. Never retain client pointers.
    internal unsafe StockCommand? Scan(long now,long utc,Dictionary<ulong,Group> allowed,Dictionary<ulong,Stock> stock)
    {
        if (now<next) return null;
        if (now-next>800) previous="";
        next=now+400;
        var agent=AgentFreeCompanyChest.Instance();
        if (agent==null || !agent->IsAgentActive() || !agent->IsAddonShown() || !agent->IsAddonReady())
        {
            current=0;
            previous=sent=Status="";
            return null;
        }
        var company=InfoProxyFreeCompany.Instance();
        var inventory=InventoryManager.Instance();
        if (company==null || inventory==null || !allowed.ContainsKey(company->Id))
        {
            Status="Keine Freigabe für diese Truhe.";
            current=0;
            return null;
        }
        if (current!=company->Id)
        {
            current=company->Id;
            previous=sent="";
        }
        var pages=new Dictionary<int,Dictionary<string,int>>();
        for (var index=0;index<Tabs.Length;index++)
        {
            var container=inventory->GetInventoryContainer(Tabs[index]);
            if (container==null || !container->IsLoaded || container->Items==null || container->Size!=50 ||
                container->Type!=Tabs[index]) continue;
            var items=new Dictionary<string,int>();
            var valid=true;
            for (int slot=0;slot<50;slot++)
            {
                var item=container->GetInventorySlot(slot);
                if (item==null) { valid=false; break; }
                if (item->ItemId==0 && item->Quantity==0) continue;
                if (item->ItemId==0 || item->Quantity is <1 or >999 || item->Slot!=slot || item->Container!=Tabs[index])
                { valid=false; break; }
                var id=item->GetBaseItemId();
                if (!Catalog.Tracked(id)) continue;
                var key=Catalog.Key(id,(item->Flags & InventoryItem.ItemFlags.HighQuality)!=0);
                items[key]=items.GetValueOrDefault(key)+item->Quantity;
            }
            if (valid) pages[index+1]=items;
        }
        Status=$"Truhe geöffnet • {pages.Count}/5 Fächer geladen";
        var signature=JsonSerializer.Serialize(pages);
        if (previous!=signature) { previous=signature; stableSince=now; return null; }
        if (pages.Count==0 || now-stableSince<1600 || signature==sent) return null;
        sent=signature;
        return new("capture",current,stock.GetValueOrDefault(current)?.Revision??0,new Capture(utc,pages));
    }
}
