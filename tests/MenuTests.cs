using SubmarineTrackerSync;
internal static class MenuTests
{
    internal static void Run()
    {
        Page[] persisted=[Page.Home,Page.Boats,Page.Storage,Page.Pay,Page.Team,Page.Admin,Page.Overlay,
            Page.Alerts,Page.Settings,Page.Automation,Page.Statistics,Page.Diagnostics,Page.Plugins];
        var pages=MenuLayout.Groups.SelectMany(x=>x.Items).ToArray();
        if(!pages.Order().SequenceEqual(persisted) || !Enum.GetValues<Page>().SequenceEqual(persisted) ||
           MenuLayout.Titles.Length!=pages.Length || MenuLayout.Sections.Length!=Enum.GetValues<AutomationSection>().Length)
            throw new Exception("Navigation coverage");
        for(int i=0;i<persisted.Length;i++)
        {
            Page p=persisted[i];
            if((int)p!=i || !MenuLayout.Visible(p,true) || MenuLayout.Visible(p,false)!=(p!=Page.Admin) ||
                !MenuLayout.Matches(p,"") || !MenuLayout.Matches(p,MenuLayout.Titles[i])) throw new Exception("Saved menu ID or role");
        }
        if(!PluginSource.All.All(x=>MenuLayout.Matches(Page.Plugins,x.SearchName)) ||
           !MenuLayout.Matches(Page.Plugins,"repo") || !MenuLayout.Matches(Page.Automation,"TRUHE") || !MenuLayout.Matches(Page.Statistics,"reparatur") ||
           MenuLayout.Matches(Page.Storage,"xxxx") || !MenuLayout.Compact(46,45,13) ||
           !MenuLayout.Compact(80,30,13) || MenuLayout.Compact(65,42,13)) throw new Exception("Layout/filter");
        Console.WriteLine("Menu OK: 13 pages, 4 sections, saved IDs, admin access, keyword search and compact layout");
    }
}
