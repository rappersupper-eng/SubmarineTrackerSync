using Dalamud.Game.ClientState.Conditions;
using FFXIVClientStructs.FFXIV.Client.UI.Info;

namespace SubmarineTrackerSync;

internal sealed record CompanyBuff(uint Id,string Name,long End);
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

    private static bool SameBuffs(CompanyBuff[]? known,CompanyBuff[] sample) =>
        known!=null && known.Length==sample.Length &&
        sample.All(x=>known.Any(y=>x.Id==y.Id && Math.Abs(x.End-y.End)<=5));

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
                previousBuffs=null;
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
                previousBuffs=null;
                refreshBuffConfig=0;
            }
            if (now>=refreshBuffConfig)
            {
                buffRequest=service.BuffApi.Buffs(buffFc);
                return;
            }
            if (buffState is not {Enabled:true} current) return;
            nextBuffCheck=now+3000;
            var list=new List<CompanyBuff>(2);
            foreach (var status in player.StatusList)
            {
                if (status==null || status.StatusId==0) continue;
                var row=status.GameData.Value;
                if (!row.IsFcBuff) continue;
                var seconds=status.RemainingTime;
                var label=row.Name.ToString().Trim();
                if (!float.IsFinite(seconds) || seconds<=0 || seconds>86405 || label.Length==0 || list.Count>=2)
                {
                    previousBuffs=null;
                    return;
                }
                list.Add(new(status.StatusId,label,utc+(long)Math.Ceiling(seconds)));
            }
            var sample=list.OrderBy(x=>x.Id).ToArray();
            var stable=SameBuffs(previousBuffs,sample);
            previousBuffs=sample;
            if (!stable || (SameBuffs(current.Slots,sample) && utc-current.At<300)) return;
            buffRequest=service.BuffApi.Buffs(buffFc,new {At=utc,Slots=sample},current.Revision);
        }
        catch (Exception)
        {
            // Optional migration or client data unavailable. Keep vessel sync independent and silent.
            buffOwner=null;
            previousBuffs=null;
            nextBuffCheck=now+60000;
        }
    }
}
