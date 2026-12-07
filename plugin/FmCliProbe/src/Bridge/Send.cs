using System;
using System.Collections.Specialized;
using System.Linq;
using System.Reflection;
using System.Text;
using Il2CppInterop.Runtime.InteropTypes;

namespace FmCliProbe;

/// <summary>
/// Sends any of the game's events by type name, with its payload taken from query parameters.
///
/// The action surface is a closed set of ~275 event types (docs/reference/events.txt), all
/// carrying plain fields. So rather than hand-writing a route per action, one route builds the
/// event by reflection: a reference-typed field is filled from a binding path, everything else
/// is parsed from the string. That makes every catalogued action reachable the moment it is
/// catalogued.
/// </summary>
internal static class Send
{
	public static string Event(NameValueCollection query)
	{
		var dry = query["dry"] == "1";
		var typeName = query["event"];
		if (string.IsNullOrEmpty(typeName)) return "error: ?event=<TypeName> required";

		var events = Game.Events;
		if (events == null) return "error: event subsystem unavailable";

		var type = FindEventType(typeName);
		if (type == null) return $"error: no event type matching '{typeName}'";

		object instance;
		try { instance = Activator.CreateInstance(type); }
		catch (Exception ex) { return $"error: cannot construct {type.FullName}: {ex.InnerException?.Message ?? ex.Message}"; }

		var log = new StringBuilder();
		var failed = false;
		foreach (string name in query)
		{
			if (name is null or "event" or "dry") continue;

			var assigned = Assign(instance, type, name, query[name]);
			if (assigned.StartsWith("<", StringComparison.Ordinal)) failed = true;
			log.AppendLine($"  {name} = {assigned}");
		}

		var payload = (instance as Il2CppObjectBase)?.TryCast<SI.Core.EventBase>();
		if (payload == null) return $"error: {type.FullName} is not an EventBase";

		// A dry run resolves the whole payload and reports it without sending, which is how a
		// new event gets checked without putting anything into the save.
		if (dry) return $"dry run, NOT sent: {type.FullName}\n{log}";
		if (failed) return $"error: field could not be resolved, not sent: {type.FullName}\n{log}";

		events.SendEvent(payload);
		return $"sent {type.FullName}\n{log}";
	}

	/// <summary>Accepts a full name, or a bare type name when it is unambiguous.</summary>
	private static Type FindEventType(string name)
	{
		var candidates = AppDomain.CurrentDomain.GetAssemblies()
			.SelectMany(TypesOf)
			.Where(t => t.FullName == name || t.Name == name)
			.ToList();

		return candidates.FirstOrDefault(t => t.FullName == name) ?? candidates.FirstOrDefault();
	}

	private static string Assign(object instance, Type type, string name, string raw)
	{
		// Interop stores an auto-property's value in a property named after the backing field,
		// so both spellings are tried before giving up.
		var member = type.GetProperty(name, BindingFlags.Public | BindingFlags.Instance)
			?? type.GetProperty($"_{name}_k__BackingField", BindingFlags.Public | BindingFlags.Instance);
		var field = member == null
			? type.GetField(name, BindingFlags.Public | BindingFlags.Instance)
			: null;

		var target = member?.PropertyType ?? field?.FieldType;
		if (target == null) return "<no such field>";

		object value;
		try { value = Convert(target, raw); }
		catch (Exception ex) { return $"<{ex.Message}>"; }

		try
		{
			if (member != null) member.SetValue(instance, value);
			else field.SetValue(instance, value);
		}
		catch (Exception ex) { return $"<set failed: {ex.InnerException?.Message ?? ex.Message}>"; }

		return Describe(target, raw, value);
	}

	/// <summary>
	/// A reference-typed field is addressed the way everything else in this bridge is: by
	/// binding path. Primitives come straight from the string.
	/// </summary>
	private static object Convert(Type target, string raw)
	{
		if (target == typeof(string)) return raw;
		if (target == typeof(int)) return int.Parse(raw);
		if (target == typeof(uint)) return uint.Parse(raw);
		if (target == typeof(bool)) return bool.Parse(raw);
		if (target == typeof(float)) return float.Parse(raw);

		// An enum field takes the member name as the game spells it, which is the whole value of
		// having the enum catalogue: InteropEventIDs and the tactical roles are all enums.
		if (target.IsEnum)
		{
			return Enum.TryParse(target, raw, ignoreCase: true, out var member)
				? member
				: throw new Exception($"'{raw}' is not a {target.Name}; see docs/reference/fm27/enums.txt");
		}

		// "path:<binding path>" sends what the tree holds there — a choice out of a list, as a
		// dropdown sends the entry itself and not its number.
		if (target == typeof(SI.Core.TypedValue) && raw.StartsWith("path:", StringComparison.Ordinal))
		{
			var key = PathKey.Of(raw[5..]);
			var b = Game.Bindings;
			return b.Exists(ref key) && b.Get(ref key) is { IsNull: false } held ? held : throw new Exception($"'{raw[5..]}' holds no value");
		}
		if (target == typeof(SI.Core.TypedValue)) return TypedValue(raw);

		// A panel is addressed by its asset name, not by a binding path: it is a
		// ScriptableObject that exists before anything binds it.
		if (target == typeof(SI.Bindable.PanelID))
		{
			var panel = Panels.ByName(raw);
			if (panel == null) throw new Exception($"no panel named '{raw}'");
			return panel;
		}

		if (typeof(Il2CppObjectBase).IsAssignableFrom(target))
		{
			var value = FmApi.ValueAt(raw, out var error);
			if (value == null) throw new Exception(error ?? $"'{raw}' holds no value");

			var cast = typeof(Il2CppObjectBase)
				.GetMethod(nameof(Il2CppObjectBase.TryCast))!
				.MakeGenericMethod(target)
				.Invoke(value, null);
			if (cast == null) throw new Exception($"'{raw}' is not a {target.Name}");

			return cast;
		}

		throw new Exception($"unsupported field type {target.Name}");
	}

	/// <summary>
	/// Wraps a scalar as a TypedValue, which is what the game's own payload fields carry.
	///
	/// TypedValue.Create is generic, and generic il2cpp calls are the unreliable part on arm64,
	/// so a failure is reported as such rather than left to look like a bad argument.
	/// </summary>
	internal static object TypedValue(string raw)
	{
		try
		{
			if (int.TryParse(raw, out var number))
				return SI.Core.TypedValue.Create<int>(number);

			if (bool.TryParse(raw, out var flag))
				return SI.Core.TypedValue.Create<bool>(flag);

			return SI.Core.TypedValue.Create<string>(raw);
		}
		catch (Exception ex)
		{
			throw new Exception($"TypedValue could not be created ({ex.GetType().Name}); the generic call may not work on arm64");
		}
	}

	private static string Describe(Type target, string raw, object value) =>
		typeof(Il2CppObjectBase).IsAssignableFrom(target) ? $"{target.Name} '{raw}'" : value.ToString();

	private static Type[] TypesOf(Assembly assembly)
	{
		try { return assembly.GetTypes(); }
		catch { return new Type[0]; }
	}

	/// <summary>
	/// Opens the person at a path as a click on his name in the game's own text does: the value is packed as the
	/// click event packs it (EmbeddedDataClickedEvent.PackValueInRecordForEvent) and the event sent, which the
	/// game's person handler answers with the player's (or staff member's) page. No search, no list on screen.
	/// </summary>
	public static string Person(string path)
	{
		if (string.IsNullOrEmpty(path)) return "error: ?path= required";
		var events = Game.Events;
		if (events == null) return "error: event subsystem unavailable";
		var node = FmApi.NodeAt(path, out var error);
		if (error != null) return error;
		if (node.Value is not { IsNull: false } value) return $"error: '{path}' holds no value";
		try
		{
			var click = new SI.Bindable.EmbeddedDataClickedEvent { Record = SI.Bindable.EmbeddedDataClickedEvent.PackValueInRecordForEvent(value) };
			events.SendEvent(click);
			return $"sent a click on '{path}'";
		}
		catch (Exception ex) { return $"error: the click could not be sent: {ex.Message}"; }
	}

	/// <summary>A record's entries by name, for the callers that read what a control or menu row carries.</summary>
	internal static System.Collections.Generic.Dictionary<string, SI.Core.TypedValue> Entries(
		SI.Bindable.DynamicReference record)
	{
		// There is no name lookup without a span, so the record's own keys are named through the
		// registry and matched here.
		var entries = new System.Collections.Generic.Dictionary<string, SI.Core.TypedValue>();
		var keys = new Il2CppSystem.Collections.Generic.List<SI.Bindable.Reference.Core.PropertyID>();
		record.GetProperties(keys);

		foreach (var key in keys)
		{
			var name = Schema.PlainNameOf(key);
			if (!string.IsNullOrEmpty(name)) entries[name] = record[key.ID];
		}
		return entries;
	}
}
