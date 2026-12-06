namespace CyberAxonDesk.Keys;

/// <summary>
/// Ready-made icons a key can use instead of its action's own: Segoe Fluent Icons glyphs (in Windows, no files to ship),
/// picked one by one from a rendered sheet of the font (2026-12-05). A test checks that each exists in the font.
/// </summary>
public static class IconLibrary
{
    public sealed record Group(string Name, string Glyphs);

    public static readonly IReadOnlyList<Group> Groups =
    [
        new(L.IconsMedia, "\uE768\uE769\uE71A\uE7C8\uE892\uE893\uE8B1\uE8EE\uE767\uE74F\uE720\uF781\uE7F6\uE7F5\uE8D6\uE714\uE722\uE8B2\uE9D9"),
        new(L.IconsPeople, "\uE715\uE717\uE8BD\uE8F2\uED15\uE716\uE77B\uEA8F\uE724\uE789"),
        new(L.IconsComputer, "\uE7F4\uE7F8\uE765\uE962\uE749\uE756\uE943\uEBE8\uEE94\uE950\uE964\uE7FC\uE7E8\uE777\uE708\uE72E\uE785\uEA18\uE713\uE90F\uE701\uE702"),
        new(L.IconsFiles, "\uE8B7\uE8A5\uE8C8\uE8C6\uE77F\uE74E\uE896\uE898\uE71B\uE774\uE721\uE753\uE80F\uE719\uE7BF\uE8C7\uEB9F\uE8F1"),
        new(L.IconsTime, "\uE787\uE917\uE916\uE81C\uE707\uE826\uE804\uE806\uE7C0\uE709\uE909"),
        new(L.IconsSymbols, "\uE734\uE735\uEB51\uEB52\uE8E1\uE8E0\uE76E\uE7C1\uE718\uE73E\uE711\uE710\uE7BA\uE946\uE897\uE945\uECAD\uEA80\uE706\uE9CA\uE790\uE771\uE70F\uEA86\uE7BE\uE95E\uE794"),
    ];

    public static IEnumerable<string> All => Groups.SelectMany(g => g.Glyphs.Select(c => c.ToString()));
}
