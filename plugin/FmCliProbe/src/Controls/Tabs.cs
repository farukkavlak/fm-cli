using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Linq;
using SI.Bindable;

namespace FmCliProbe;

/// <summary>
/// Tab groups (SI.Bindable.TabGroup): a window's or page's tabs, each known by the game's own tab id
/// (GetTabId), the same in every language. Their headers have no name and are no button of their own:
/// a tab is chosen through the group's button group (ButtonGroup.Select), as a click on its header does,
/// and the game binds the tab's content then.
///
///   /tabs                       every shown group: pointer, its tabs' ids, the one selected
///   /tabs?ptr=&lt;group&gt;&amp;id=&lt;tab id&gt;   selects that tab
/// </summary>
internal static class Tabs
{
	private static IEnumerable<TabGroup> Groups()
	{
		foreach (var element in Buttons.Elements())
		{
			TabGroup group;
			try { group = element.TryCast<TabGroup>(); }
			catch { continue; }
			if (group == null) continue;
			bool shown;
			try { shown = group.panel != null && group.worldBound.width > 0; } catch { shown = false; }
			if (shown) yield return group;
		}
	}

	private static List<string> Ids(TabGroup group)
	{
		var ids = new List<string>();
		int count;
		try { count = group.m_buttons?.Count ?? 0; } catch { count = 0; }
		for (var i = 0; i < count; i++)
		{
			string id;
			try { id = group.GetTabId(i) ?? ""; } catch { id = ""; }
			ids.Add(id);
		}
		return ids;
	}

	private static int Selected(TabGroup group)
	{
		try { return group.m_buttons?.GetSelectedIndex() ?? -1; } catch { return -1; }
	}

	public static string Handle(NameValueCollection q)
	{
		var groups = Groups().ToList();
		if (string.IsNullOrEmpty(q["ptr"]))
		{
			var rows = groups.Select(g =>
			{
				string name;
				try { name = g.name ?? ""; } catch { name = ""; }
				var ids = Ids(g);
				return $"{{\"Pointer\": \"0x{g.Pointer.ToInt64():x}\", \"Name\": \"{Report.Escape(name)}\", "
					+ $"\"Selected\": {Selected(g)}, \"Ids\": [{string.Join(", ", ids.Select(i => $"\"{Report.Escape(i)}\""))}]}}";
			});
			return "[" + string.Join(",\n", rows) + "]\n";
		}

		if (!Buttons.TryPointer(q["ptr"], out var pointer)) return "error: ?ptr=<tab group> (see /tabs)";
		var group = groups.FirstOrDefault(g => g.Pointer == pointer);
		if (group == null) return "error: no shown tab group at that pointer";
		var wanted = q["id"] ?? "";
		var at = Ids(group).IndexOf(wanted);
		if (at < 0) return $"error: no tab '{wanted}' in that group: {string.Join(", ", Ids(group))}";
		if (Selected(group) == at) return $"already {wanted}";
		group.m_buttons.Select(at, true, SI.UI.AuditInteractionSource.User);
		return $"selected {wanted}";
	}
}
