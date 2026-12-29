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

    private Dictionary<int,(uint Id,string Name)>? actionIcons;
    private readonly Dictionary<string,(uint Id,string Name,long At)> activations=new();
    private long previousAt;
    private readonly BuffSchedule buffSchedule=new();
    private readonly BuffHistory buffHistory=new();
    private bool sawLiveTimers;

    // Dalamud supplies the event on the game thread. Keep only the action
    // identifier/name, never the chat text, sender, or a reference to the event.
    private void OnCompanyAction(Dalamud.Game.Chat.ILogMessage message)
    {
        if(message.LogMessageId is not (3126 or 3127 or 3128 or 3129 or 3130 or 3131)) return;
        buffSchedule.Trigger("Kommandoänderung");
        nextBuffCheck=0;
        previousBuffs=null;
        if(buffOwner==null || buffState is not {Enabled:true} || actionNames==null) return;
        if(message.LogMessageId is 3127 or 3130 or 3131)
        {
            activations.Clear();
            return;
        }
        try
        {
            string? name=null;
            if(message.TryGetStringParameter(0,out var text))
                name=CompanyActionClock.Normalize(text.ExtractText());
            else if(message.TryGetIntParameter(0,out int id) && id>0)
                name=actionNames.FirstOrDefault(x=>x.Value==(uint)id).Key;
            var lastActivation=Environment.TickCount64;
            if(name!=null && actionNames.TryGetValue(name,out var action))
                activations[CompanyActionClock.BaseName(name)]=(action,name,lastActivation);
        }
        catch(Exception) { buffDiagnostic="Kommandoereignis erkannt • prüfe Timer"; }
    }

    private unsafe (uint Id,string Name)[] ActiveIcons()
    {
        var stage=AtkStage.Instance();
        if(stage==null || actionIcons==null) return [];
        var numbers=stage->GetNumberArrayData(NumberArrayType.FreeCompanyAction);
        if(numbers==null || numbers->IntArray==null || numbers->Size<11) return [];
        // Never scan the purchasable inventory (count at 11, rows from 12).
        // Accept only unique CompanyAction icons in the active header.
        var result=new List<(uint Id,string Name)>(2);
        foreach(var value in numbers->Span[..11])
            if(actionIcons.TryGetValue(value,out var action) && !result.Contains(action))
                result.Add(action);
        return result.Count<=2 ? result.ToArray() : [];
    }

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

        actionIcons??=data.GetExcelSheet<Lumina.Excel.Sheets.CompanyAction>()
            .Where(x=>x.RowId!=0 && x.Icon!=0)
            .Select(x=>(Icon:(int)x.Icon,Id:x.RowId,Name:CompanyActionClock.Normalize(x.Name.ToString())))
            .Where(x=>actionNames.ContainsKey(x.Name)).GroupBy(x=>x.Icon).Where(g=>g.Count()==1)
            .ToDictionary(g=>g.Key,g=>(g.First().Id,g.First().Name));

        var clock=agent->ActionTimeRemaining;
        uint[] remaining=new uint[2];
        for (int i=0;i<2;i++)
        {
            var raw=clock.TimeRemainingAtUpdate[i];
            remaining[i]=raw>clock.TimeSinceUpdate ? raw-clock.TimeSinceUpdate : 0;
        }
        if(window==null || !window->IsVisible)
        {
            var icons=ActiveIcons();
            var now=Environment.TickCount64;
            var recent=activations.Values.Where(x=>now-x.At<=75000).ToArray();
            buffLastWindow=$"{DateTime.Now:HH:mm:ss} • Hintergrund • Effekte {effects.Length} • Symbole {icons.Length} • Ereignisse {recent.Length} • Timer {remaining[0]} / {remaining[1]} • Takt {clock.TimeSinceUpdate}";
            if(effects.Length==0 && remaining.All(x=>x==0) && sawLiveTimers &&
               confirmedActions is {Length:>0} last && last.All(x=>x.End<=utc))
            {
                buffDiagnostic="Letztes bestätigtes Kommando abgelaufen";
                return [];
            }
            var known=previousBuffs??confirmedActions??buffState?.Slots;
            if(known!=null && !known.All(x=>actionNames.GetValueOrDefault(x.Name)==x.Id)) known=null;
            var measured=CompanyActionClock.Background(utc,effects,remaining,icons,known,recent);
            buffDiagnostic=measured!=null ? "Gildentimer im Hintergrund erkannt" :
                remaining.Any(x=>x>86400) ? "Timer über 24 Stunden • unplausibler Wert" :
                remaining.All(x=>x==0) ? "Keine aktiven Gildentimer geladen • Serverstand bleibt erhalten" :
                remaining.Count(x=>x>0)!=effects.Length ? $"Effekte ({effects.Length}) passen nicht zu Timern ({remaining.Count(x=>x>0)})" :
                effects.Distinct().Count()!=effects.Length ? "Doppelte Gildeneffekte • Zuordnung unklar" :
                "Zuordnung von Rang und Timer unklar • Serverstand bleibt erhalten";
            return measured;
        }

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
                buffHistory.Record(buffDiagnostic,true);
                previousBuffs=confirmedActions=null;
                activations.Clear();
                sawLiveTimers=false;
                buffSchedule.Trigger();
                buffOwner=null;
                return;
            }
            if (buffRequest!=null) return;
            if (job!=null || service.Pacing.BlockedFor(now)>0)
            {
                if (now>=buffSchedule.Due && now-lastBuffSample>15000)
                {
                    buffDiagnostic=job!=null ? "Warte auf Teamsynchronisierung" : "Warte auf Serverfreigabe";
                    buffHistory.Record(buffDiagnostic,true);
                }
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
                activations.Clear();
                sawLiveTimers=false;
                buffSchedule.Trigger();
                refreshBuffConfig=0;
            }
            if (buffState is {Enabled:true})
            {
                var manager=RaptureAtkUnitManager.Instance();
                var window=manager==null ? null : manager->GetAddonByName("FreeCompanyAction");
                if(!buffSchedule.Ready(now,window!=null && window->IsVisible)) return;
            }
            if (now>=refreshBuffConfig)
            {
                buffRequest=service.BuffApi.Buffs(buffFc);
                return;
            }
            if (buffState is not {Enabled:true} current)
            {
                buffDiagnostic=buffState==null?"FC-Konfiguration fehlt":"Überwachung für diese FC nicht aktiviert";
                buffHistory.Record(buffDiagnostic,true);
                previousBuffs=confirmedActions=null;
                activations.Clear();
                sawLiveTimers=false;
                buffSchedule.Trigger();
                return;
            }
            lastBuffSample=now;
            var effects=new List<string>();
            foreach (var status in player.StatusList)
            {
                if (status==null || status.StatusId==0) continue;
                var row=status.GameData.Value;
                if (row.IsFcBuff) effects.Add(CompanyActionClock.Normalize(row.Name.ToString()));
            }
            var sample=ReadActions(utc,effects.ToArray());
            var stable=sample!=null && now-previousAt is >=1900 and <=15000 &&
                CompanyActionClock.Matches(previousBuffs,sample,1);
            var cause=buffSchedule.Cause;
            var checking=buffSchedule.Confirming;
            buffSchedule.Measured(now,sample!=null,stable);
            previousAt=now;
            previousBuffs=buffSchedule.Confirming ? sample : null;
            if (sample==null || !stable)
            {
                if(buffSchedule.Confirming)
                    buffDiagnostic="Warte auf zweite Messung mit gleicher Endzeit";
                else
                {
                    if(checking && sample!=null)
                        buffDiagnostic="Kontrollmessung abweichend • Timer steht oder Buff geändert";
                    buffHistory.Record($"{cause} • {buffDiagnostic} • nächste Prüfung in {(buffSchedule.Due-now+999)/1000} s");
                }
                return;
            }
            buffDiagnostic=$"{cause} • Messung bestätigt";
            buffHistory.Record(buffDiagnostic);
            confirmedActions=sample;
            sawLiveTimers=sample.Length>0;
            activations.Clear();
            if (CompanyActionClock.Matches(current.Slots,sample,5) && utc-current.At<300) return;
            buffTransfer="Sende bestätigte Messung";
            buffRequest=service.BuffApi.Buffs(buffFc,new {At=utc,Slots=sample},current.Revision);
        }
        catch (Exception ex)
        {
            buffDiagnostic=$"Prüfung fehlgeschlagen • {ex.GetType().Name} • neuer Versuch in 60 s";
            buffHistory.Record(buffDiagnostic);
            // Optional migration or client data unavailable. Keep vessel sync independent and silent.
            buffOwner=null;
            previousBuffs=confirmedActions=null;
            activations.Clear();
            sawLiveTimers=false;
            buffSchedule.Trigger();
            nextBuffCheck=now+60000;
        }
    }
}
