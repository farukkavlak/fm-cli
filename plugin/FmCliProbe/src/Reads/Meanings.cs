using System.Collections.Generic;
using System.Text;

namespace FmCliProbe;

/// <summary>
/// What each instruction and tweak means, in the game's own words and language: every player instruction
/// option, team instruction option and tactical tweak from the game's ScriptableObjects, by its id, with its
/// name, full name, description, pros and cons. The CLI matches what a player types against these instead of
/// its own phrase lists. A question: it changes nothing.
/// </summary>
internal static class Meanings
{
	public static string Read()
	{
		var rows = new List<string>();

		foreach (var all in UnityEngine.Resources.FindObjectsOfTypeAll<PlayerInstructionEntries>())
		{
			if (all == null) continue;
			var groups = all.PlayerInstructionGroups;
			if (groups == null) continue;
			for (var g = 0; g < groups.Length; g++)
			{
				var group = groups[g];
				if (group?.PlayerInstructionOptionEntries is not { } options) continue;
				for (var o = 0; o < options.Length; o++)
				{
					var e = options[o];
					if (e == null) continue;
					rows.Add(Row("player", group.GroupID.ToString(), e.InstructionID.ToString(), (long)group.GroupID, (long)e.InstructionID,
						T(group.GroupName), T(e.InstructionTranslation), T(e.FullContextName),
						Join(T(e.InstructionDescriptionTranslation), e.DescriptionTranslationIDList),
						e.InstructionProsTranslations, e.InstructionConsTranslations));
				}
			}
		}

		foreach (var i in UnityEngine.Resources.FindObjectsOfTypeAll<FM.UI.TacticTeamInstructionEntry>())
		{
			if (i?.InstructionOptionEntries is not { } options) continue;
			for (var o = 0; o < options.Length; o++)
			{
				var e = options[o];
				if (e == null) continue;
				rows.Add(Row("team", i.InstructionID.ToString(), e.OptionID.ToString(), (long)i.InstructionID, (long)e.OptionID,
					T(i.NameTranslationID), T(e.NameTranslationID), T(e.FullContextName),
					Join(T(e.MainDescriptionTranslationID), e.DescriptionTranslationIDList),
					e.ProsTranslations, e.ConsTranslations));
			}
		}

		foreach (var e in UnityEngine.Resources.FindObjectsOfTypeAll<FM.UI.TacticalTweakEntry>())
		{
			if (e == null) continue;
			rows.Add(Row("tweak", "", e.TweakID.ToString(), -1, (long)e.TweakID, "", T(e.NameTranslationID), "", T(e.DescriptionTranslationID), null, null));
		}

		return "[" + string.Join(",\n", rows) + "]\n";
	}

	/// <param name="groupNo">the instruction's number, as the tactic's data holds it (-1: none)</param>
	/// <param name="no">the option's number, as the tactic's data holds it</param>
	private static string Row(string kind, string group, string id, long groupNo, long no, string groupName, string name, string full, string description,
		Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<SI.Translation.TranslationID>? pros,
		Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<SI.Translation.TranslationID>? cons) =>
		$"{{\"Kind\": \"{kind}\", \"Group\": \"{Report.Escape(group)}\", \"Id\": \"{Report.Escape(id)}\", \"GroupNo\": {groupNo}, \"No\": {no}, \"GroupName\": \"{Report.Escape(groupName)}\", "
		+ $"\"Name\": \"{Report.Escape(name)}\", \"Full\": \"{Report.Escape(full)}\", \"Description\": \"{Report.Escape(description)}\", "
		+ $"\"Pros\": \"{Report.Escape(Join("", pros))}\", \"Cons\": \"{Report.Escape(Join("", cons))}\"}}";

	private static string T(SI.Translation.TranslationID id)
	{
		try { return Text.Shown(id.GetTranslatedString() ?? ""); } catch { return ""; }
	}

	/// <summary>The first text and every one of the list, one sentence each, without repeats.</summary>
	private static string Join(string first, Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<SI.Translation.TranslationID>? more)
	{
		var seen = new List<string>();
		if (first.Length > 0) seen.Add(first);
		if (more != null)
			for (var i = 0; i < more.Length; i++)
				if (T(more[i]) is { Length: > 0 } s && !seen.Contains(s)) seen.Add(s);
		var sb = new StringBuilder();
		foreach (var s in seen) sb.Append(sb.Length > 0 ? " | " : "").Append(s);
		return sb.ToString();
	}
}
