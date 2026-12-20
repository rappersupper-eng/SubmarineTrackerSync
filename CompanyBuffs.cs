using FFXIVClientStructs.FFXIV.Component.GUI;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using Dalamud.Game.ClientState.Conditions;
using FFXIVClientStructs.FFXIV.Client.UI.Info;

namespace SubmarineTrackerSync;

internal sealed record BuffState(bool Enabled,int Revision,long At,CompanyBuff[]? Slots);
internal sealed record BuffReply(Dictionary<ulong,BuffState> Buffs);

public sealed partial class Plugin
{
    private Task<BuffReply>? buffRequest;
    private Service? buffOwner;
    private ulong buffFc, buffPlayer;
    private long nextBuffCheck, refreshBuffConfig;
    private BuffState? buffState;
    private CompanyBuff[]? previousBuffs;

    private Dictionary<string,uint>? actionNames;
    private CompanyBuff[]? confirmedActions;

    private string buffDiagnostic="Noch keine Prüfung";
    private string buffLastWindow="Noch kein Kommandofenster erkannt";
    private string buffTransfer="Noch keine Übertragung";
    private long lastBuffSample;

    private unsafe CompanyBuff[]? ReadActions(long utc,string[] effects)
    {
        var manager=RaptureAtkUnitManager.Instance();
        if (manager==null) { buffDiagnostic="Spieloberfläche fehlt"; return null; }
        var window=manager->GetAddonByName("FreeCompanyAction");
        var source="Kommandos";
        if (window==null || !window->IsVisible)
        {
            window=manager->GetAddonByName("FreeCompanyStatus");
            source="Status";
        }
        if (window==null || !window->IsVisible)
        {
            var cached=confirmedActions;
            if (cached==null || cached.Any(x=>x.End<=utc) ||
                !cached.Select(x=>CompanyActionClock.BaseName(x.Name)).Order().SequenceEqual(effects.Order()))
            {
                confirmedActions=null;
                buffDiagnostic=$"Fenster nicht erkannt • Effekte {effects.Length} • Kommandos öffnen";
                return null;
            }
            buffDiagnostic="Bestätigte Endzeiten aus der letzten Messung";
            return cached;
        }
        confirmedActions=null;
        var agent=AgentFreeCompany.Instance();
        var prefix=$"{DateTime.Now:HH:mm:ss} • {source} • Effekte {effects.Length}";
        buffLastWindow=prefix;
        if (agent==null || agent->InfoProxyFreeCompany==null || agent->InfoProxyFreeCompany->Id!=buffFc)
        {
            buffDiagnostic="Zuordnung zur aktiven Gesellschaft fehlt";
            return null;
        }
        actionNames??=data.GetExcelSheet<Lumina.Excel.Sheets.CompanyAction>()
            .Where(x=>x.RowId!=0).Select(x=>(Name:CompanyActionClock.Normalize(x.Name.ToString()),x.RowId))
            .Where(x=>x.Name.Length!=0).GroupBy(x=>x.Name).Where(g=>g.Count()==1)
            .ToDictionary(g=>g.Key,g=>g.First().RowId);

        var names=new List<(float Y,uint Id,string Name)>();
        bool empty=false;
        int texts=0,nested=0;
        var visited=new HashSet<nint>();
        var seenRows=new HashSet<nint>();
        int lists=0,cellCount=0,catalogHits=0;
        void ReadRow(AtkComponentListItemRenderer* row)
        {
            if (row==null || !seenRows.Add((nint)row)) return;
            var owner=row->OwnerNode;
            if (owner==null || !owner->IsVisible()) return;
            var layout=&row->UldManager;
            if (layout->NodeList==null || layout->NodeListCount>512) return;
            var cells=new List<string>();
            for(int j=0;j<layout->NodeListCount;j++)
            {
                var cell=layout->NodeList[j];
                if (cell==null || !cell->IsVisible()) continue;
                var textNode=cell->GetAsAtkTextNode();
                if (textNode==null) continue;
                var value=CompanyActionClock.Normalize(textNode->NodeText.ToString());
                cells.Add(value);
                if (actionNames.ContainsKey(value)) catalogHits++;
            }
            cellCount+=cells.Count;
            var active=CompanyActionClock.ActiveLabel(cells,actionNames);
            if (active!=null) names.Add((owner->ScreenY,actionNames[active],active));
        }
        void Scan(AtkUldManager* ui,int depth)
        {
            if (depth>4 || ui->NodeList==null || ui->NodeListCount>2048) return;
            for (int i=0;i<ui->NodeListCount;i++)
            {
                var node=ui->NodeList[i];
                if (node==null || !visited.Add((nint)node) || !node->IsVisible()) continue;
                var text=node->GetAsAtkTextNode();
                if (text==null)
                {
                    if (node->GetAsAtkComponentNode()==null) continue;
                    var list=node->GetAsAtkComponentList();
                    if (list!=null)
                    {
                        lists++;
                        // Limit reads to visible items. Also handle standalone renderers.
                        if (list->ListLength is >0 and <=128)
                            for (int j=0;j<list->ListLength;j++)
                                if (list->IsItemVisible(j)) ReadRow(list->GetItemRenderer(j));
                        continue;
                    }
                    var renderer=node->GetAsAtkComponentListItemRenderer();
                    if (renderer!=null) { ReadRow(renderer); continue; }
                    var component=node->GetComponent();
                    if (component==null || component->GetComponentType().ToString().Contains("List")) continue;
                    Scan(&component->UldManager,depth+1);
                    continue;
                }
                texts++;
                if (depth>0) nested++;
                var label=CompanyActionClock.Normalize(text->NodeText.ToString());
                if (label.Replace(" ","")=="0/2") empty=true;
                if (actionNames.TryGetValue(label,out var id)) names.Add((node->ScreenY,id,label));
            }
        }
        Scan(&window->UldManager,0);
        var clock=agent->ActionTimeRemaining;
        uint[] remaining=new uint[2];
        for (int i=0;i<2;i++)
        {
            var raw=clock.TimeRemainingAtUpdate[i];
            remaining[i]=raw>clock.TimeSinceUpdate ? raw-clock.TimeSinceUpdate : 0;
        }
        buffLastWindow=$"{prefix} • Texte {texts}/{nested} • Listen {lists} • Zeilen {seenRows.Count} • Zellen {cellCount} • Namen {catalogHits} • Treffer {names.Count} • Timer {remaining[0]} / {remaining[1]} • Takt {clock.TimeSinceUpdate}";
        if (names.Count==0 && !empty || names.Count>2 || names.Count==2 && names[0].Y==names[1].Y)
        {
            buffDiagnostic="Aktive Kommandos nicht eindeutig erkannt";
            return null;
        }
        var rows=names.OrderBy(x=>x.Y).Select(x=>(x.Id,x.Name)).ToArray();
        if (!rows.Select(x=>CompanyActionClock.BaseName(x.Name)).Order().SequenceEqual(effects.Order()))
        {
            buffDiagnostic="Kommandonamen und Charaktereffekte stimmen nicht überein";
            return null;
        }
        var sample=CompanyActionClock.Read(utc,effects,rows,remaining);
        buffDiagnostic=sample==null ? "Timer fehlt oder passt nicht zu den aktiven Plätzen" : "Messung gültig";
        return sample;
    }

    // Copy client data only on the framework thread. An unavailable sample is never an empty slot.
    private unsafe void PollCompanyBuffs(long now,long utc)
    {
        if (now<nextBuffCheck) return;
        nextBuffCheck=now+1000;
        try
        {
            if (buffRequest is {IsCompleted:true} completed)
            {
                buffRequest=null;
                var response=completed.GetAwaiter().GetResult();
                buffState=response.Buffs.GetValueOrDefault(buffFc);
                refreshBuffConfig=now+60000;
                buffTransfer=buffState==null ? "Keine Konfiguration vom Server" :
                    $"Serverstand • Revision {buffState.Revision} • Messung "+(buffState.At>0 ? DateTimeOffset.FromUnixTimeSeconds(buffState.At).LocalDateTime.ToString("HH:mm:ss") : "fehlt");
            }
            var player=objects.LocalPlayer;
            var company=InfoProxyFreeCompany.Instance();
            if (!client.IsLoggedIn || player==null || InDuty || condition[ConditionFlag.BetweenAreas] ||
                condition[ConditionFlag.BetweenAreas51] || player.CurrentWorld.RowId!=player.HomeWorld.RowId ||
                company==null || company->Id==0 || service==null || leaving || connecting ||
                health.Failures!=0 || state is not {Rights.Secured:true} || !state.Team.ContainsKey(company->Id))
            {
                buffDiagnostic=!client.IsLoggedIn || player==null ? "Kein Charakter" : InDuty ? "Im Inhalt" :
                    condition[ConditionFlag.BetweenAreas] || condition[ConditionFlag.BetweenAreas51] ? "Gebietswechsel" :
                    player.CurrentWorld.RowId!=player.HomeWorld.RowId ? "Außerhalb der Heimatwelt" :
                    company==null || company->Id==0 ? "Keine Gesellschaft" :
                    service==null || connecting || leaving || health.Failures!=0 ? "Teamverbindung fehlt" :
                    "FC nicht im Team oder Rechte fehlen";
                previousBuffs=confirmedActions=null;
                buffOwner=null;
                return;
            }
            if (buffRequest!=null) return;
            if (job!=null || service.Pacing.BlockedFor(now)>0)
            {
                if (now-lastBuffSample>15000) buffDiagnostic=job!=null ? "Warte auf Teamsynchronisierung" : "Warte auf Serverfreigabe";
                return;
            }
            if (buffOwner!=service || buffFc!=company->Id || buffPlayer!=player.GameObjectId)
            {
                buffLastWindow="Noch kein Kommandofenster erkannt";
                buffTransfer="Konfiguration wird geladen";
                buffDiagnostic="Prüfe FC-Freigabe";
                buffOwner=service;
                buffFc=company->Id;
                buffPlayer=player.GameObjectId;
                buffState=null;
                previousBuffs=confirmedActions=null;
                refreshBuffConfig=0;
            }
            if (now>=refreshBuffConfig)
            {
                buffRequest=service.BuffApi.Buffs(buffFc);
                return;
            }
            if (buffState is not {Enabled:true} current)
            {
                buffDiagnostic="Überwachung für diese FC nicht aktiviert";
                previousBuffs=confirmedActions=null;
                return;
            }
            lastBuffSample=now;
            nextBuffCheck=now+3000;
            var effects=new List<string>();
            foreach (var status in player.StatusList)
            {
                if (status==null || status.StatusId==0) continue;
                var row=status.GameData.Value;
                if (row.IsFcBuff) effects.Add(CompanyActionClock.Normalize(row.Name.ToString()));
            }
            var sample=ReadActions(utc,effects.ToArray());
            if (sample==null)
            {
                previousBuffs=null;
                return;
            }
            var stable=CompanyActionClock.Matches(previousBuffs,sample,1);
            previousBuffs=sample;
            if (!stable)
            {
                buffDiagnostic="Warte auf zweite Messung mit gleicher Endzeit";
                return;
            }
            confirmedActions=sample;
            if (CompanyActionClock.Matches(current.Slots,sample,5) && utc-current.At<300) return;
            buffTransfer="Sende bestätigte Messung";
            buffRequest=service.BuffApi.Buffs(buffFc,new {At=utc,Slots=sample},current.Revision);
        }
        catch (Exception ex)
        {
            buffDiagnostic=$"Prüfung fehlgeschlagen • {ex.GetType().Name} • neuer Versuch in 60 s";
            // Optional migration or client data unavailable. Keep vessel sync independent and silent.
            buffOwner=null;
            previousBuffs=confirmedActions=null;
            nextBuffCheck=now+60000;
        }
    }
}
