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
    private ulong visitAddon;
    private long next,stableSince;
    private string previous="",sent="";
    private readonly VisitEvidence visit=new();
    private readonly PageChecks checks=new();
    private Dictionary<int,Dictionary<string,int>> candidates=new();
    private bool automatic;
    internal ulong Current=>current;
    internal IReadOnlyDictionary<int,Dictionary<string,int>> Candidates=>candidates;
    internal bool NeedsCheck(int index)=>candidates.TryGetValue(index,out var items) && checks.Evidence(index,items.Count>0,automatic)==null;
    internal void Confirm(int index) { if (NeedsCheck(index)) checks.Confirm(index); }
    private void ClearVisit()
    {
        visit.Clear();
        previous=sent="";
        checks.Clear();
        candidates.Clear();
    }
    internal string Status {get;private set;}="";
    internal void Reset()
    {
        current=0;
        ClearVisit();
        Status="";
        next=0;
    }

    internal unsafe void CheckVisit()
    {
        if (current==0) return;
        var agent=AgentFreeCompanyChest.Instance();
        var company=InfoProxyFreeCompany.Instance();
        if (company==null || company->Id!=current || agent==null || !agent->IsAgentActive() ||
            !agent->IsAddonShown() || visitAddon!=agent->GetAddonId()) Reset();
    }

    // Only copy values on the framework thread. Never retain client pointers.
    internal unsafe StockCommand? Scan(long now,long utc,Dictionary<ulong,Group> allowed,Dictionary<ulong,Stock> stock,bool automaticPages)
    {
        if (automatic!=automaticPages) { ClearVisit(); automatic=automaticPages; }
        if (now<next) return null;
        if (now-next>800) previous="";
        next=now+400;
        var agent=AgentFreeCompanyChest.Instance();
        if (agent==null || !agent->IsAgentActive() || !agent->IsAddonShown() || !agent->IsAddonReady())
        {
            current=0;
            ClearVisit();
            Status="";
            return null;
        }
        var company=InfoProxyFreeCompany.Instance();
        var inventory=InventoryManager.Instance();
        if (company==null || inventory==null || !allowed.ContainsKey(company->Id))
        {
            Status="Keine Freigabe für diese Truhe.";
            current=0;
            ClearVisit();
            return null;
        }
        if (current!=company->Id || visitAddon!=agent->GetAddonId())
        {
            current=company->Id;
            visitAddon=agent->GetAddonId();
            ClearVisit();
        }
        int activePage=Plugin.VisibleChestPage(agent);
        if(activePage==0)
        {
            visit.Interrupt();
            previous="";
            candidates.Clear();
            Status="Auf eindeutige Fachauswahl warten";
            return null;
        }
        var pages=new Dictionary<int,Dictionary<string,int>>();
        var signatures=new Dictionary<int,string>();
        for (var index=0;index<Tabs.Length;index++)
        {
            var container=inventory->GetInventoryContainer(Tabs[index]);
            if (container==null || !container->IsLoaded || container->Items==null || container->Size!=50 ||
                container->Type!=Tabs[index]) continue;
            var items=new Dictionary<string,int>();
            var valid=true;
            var contents=new System.Text.StringBuilder();
            for (int slot=0;slot<50;slot++)
            {
                var item=container->GetInventorySlot(slot);
                if (item==null) { valid=false; break; }
                if (item->ItemId==0 && item->Quantity==0) continue;
                if (item->ItemId==0 || item->Quantity is <1 or >999 || item->Slot!=slot || item->Container!=Tabs[index])
                { valid=false; break; }
                if(item->IsSymbolic) { valid=false; break; }
                var id=item->GetBaseItemId();
                if(id==0) { valid=false; break; }
                contents.Append(slot).Append('/').Append(id).Append('/').Append(item->Quantity).Append('/').Append((int)item->Flags).Append(';');
                if (!Catalog.Tracked(id)) continue;
                var key=Catalog.Key(id,(item->Flags & InventoryItem.ItemFlags.HighQuality)!=0);
                items[key]=items.GetValueOrDefault(key)+item->Quantity;
            }
            if (valid) { pages[index+1]=items; signatures[index+1]=contents.ToString(); }
        }
        for(int i=1;i<=5;i++)
        {
            var observed=signatures.GetValueOrDefault(i);
            visit.Observe(i,observed,activePage,now);
            if(!visit.Trusted(i)) pages.Remove(i);
            checks.Observe(i,visit.Trusted(i)?observed:null);
        }
        var signature=JsonSerializer.Serialize(signatures);
        if (previous!=signature)
        {
            previous=signature;
            stableSince=now;
            candidates=new();
            Status="Truhe wird geprüft …";
            return null;
        }
        if (pages.Count==0 || now-stableSince<1600)
        {
            candidates.Clear();
            Status="Aktives Fach für die Bestätigung geöffnet lassen";
            return null;
        }
        candidates=pages;
        var evidence=new Dictionary<int,string>();
        foreach (var (index,items) in pages)
            if (checks.Evidence(index,items.Count>0,automatic) is string proof) evidence[index]=proof;
        Status=$"Truhe geöffnet • {evidence.Count} Fächer bestätigt • FC-Rang {company->Rank}";
        if (evidence.Count==0) return null;
        var verified=pages.Where(x=>evidence.ContainsKey(x.Key)).ToDictionary();
        var captureKey=JsonSerializer.Serialize(verified);
        if (captureKey==sent) return null;
        // The server rejects a second capture in the same UTC second.
        var existing=stock.GetValueOrDefault(current);
        if (existing!=null && utc<=existing.At)
        {
            Status="Warte auf neueren Zeitstempel • bei längerer Wartezeit Systemzeit prüfen.";
            return null;
        }
        sent=captureKey;
        return new("capture_checked",current,existing?.Revision??0,new Capture(utc,verified,evidence,company->Rank));
    }
}
