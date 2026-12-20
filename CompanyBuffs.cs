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

    // Read only the displayed commands, never the list of purchased actions.
    // The effect list verifies membership, not rank, order or duration.
    private unsafe CompanyBuff[]? ReadActions(long utc,string[] effects)
    {
        var manager=RaptureAtkUnitManager.Instance();
        if (manager==null) return null;
        var window=manager->GetAddonByName("FreeCompanyAction");
        if (window==null || !window->IsVisible)
        {
            var cached=confirmedActions;
            if (cached==null || cached.Any(x=>x.End<=utc) ||
                !cached.Select(x=>CompanyActionClock.BaseName(x.Name)).Order().SequenceEqual(effects.Order()))
            {
                confirmedActions=null;
                return null;
            }
            return cached;
        }
        confirmedActions=null;
        var agent=AgentFreeCompany.Instance();
        if (agent==null || agent->InfoProxyFreeCompany==null || agent->InfoProxyFreeCompany->Id!=buffFc)
            return null;
        actionNames??=data.GetExcelSheet<Lumina.Excel.Sheets.CompanyAction>()
            .Where(x=>x.RowId!=0).Select(x=>(Name:x.Name.ToString().Trim(),x.RowId))
            .Where(x=>x.Name.Length!=0).GroupBy(x=>x.Name).Where(g=>g.Count()==1)
            .ToDictionary(g=>g.Key,g=>g.First().RowId);

        var names=new List<(float Y,uint Id,string Name)>();
        bool empty=false;
        var ui=&window->UldManager;
        if (ui->NodeList==null || ui->NodeListCount==0) return null;
        for (int i=0;i<ui->NodeListCount;i++)
        {
            var node=ui->NodeList[i];
            if (node==null || !node->IsVisible()) continue;
            var text=node->GetAsAtkTextNode();
            if (text==null) continue;
            var label=text->NodeText.ToString().Trim();
            if (label.Replace(" ","")=="0/2") empty=true;
            if (actionNames.TryGetValue(label,out var id))
                names.Add((node->ScreenY,id,label));
        }
        if (names.Count==0 && !empty || names.Count==2 && names[0].Y==names[1].Y) return null;
        var rows=names.OrderBy(x=>x.Y).Select(x=>(x.Id,x.Name)).ToArray();
        var clock=agent->ActionTimeRemaining;
        uint[] remaining=new uint[2];
        for (int i=0;i<2;i++)
        {
            var raw=clock.TimeRemainingAtUpdate[i];
            remaining[i]=raw>clock.TimeSinceUpdate ? raw-clock.TimeSinceUpdate : 0;
        }
        return CompanyActionClock.Read(utc,effects,rows,remaining);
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
            }
            var player=objects.LocalPlayer;
            var company=InfoProxyFreeCompany.Instance();
            if (!client.IsLoggedIn || player==null || InDuty || condition[ConditionFlag.BetweenAreas] ||
                condition[ConditionFlag.BetweenAreas51] || player.CurrentWorld.RowId!=player.HomeWorld.RowId ||
                company==null || company->Id==0 || service==null || leaving || connecting ||
                health.Failures!=0 || state is not {Rights.Secured:true} || !state.Team.ContainsKey(company->Id))
            {
                previousBuffs=confirmedActions=null;
                buffOwner=null;
                return;
            }
            if (buffRequest!=null || job!=null || service.Pacing.BlockedFor(now)>0) return;
            if (buffOwner!=service || buffFc!=company->Id || buffPlayer!=player.GameObjectId)
            {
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
                previousBuffs=confirmedActions=null;
                return;
            }
            nextBuffCheck=now+3000;
            var effects=new List<string>();
            foreach (var status in player.StatusList)
            {
                if (status==null || status.StatusId==0) continue;
                var row=status.GameData.Value;
                if (row.IsFcBuff) effects.Add(row.Name.ToString().Trim());
            }
            var sample=ReadActions(utc,effects.ToArray());
            if (sample==null)
            {
                previousBuffs=null;
                return;
            }
            var stable=CompanyActionClock.Matches(previousBuffs,sample,1);
            previousBuffs=sample;
            if (!stable) return;
            confirmedActions=sample;
            if (CompanyActionClock.Matches(current.Slots,sample,5) && utc-current.At<300) return;
            buffRequest=service.BuffApi.Buffs(buffFc,new {At=utc,Slots=sample},current.Revision);
        }
        catch (Exception)
        {
            // Optional migration or client data unavailable. Keep vessel sync independent and silent.
            buffOwner=null;
            previousBuffs=confirmedActions=null;
            nextBuffCheck=now+60000;
        }
    }
}
