using System.Text.Json.Nodes;
using FmCli.Nl;
using Xunit;

namespace FmCli.Tests;

/// <summary>The talk log (T236): one line a sentence, with what ran and the start of its answer; nothing when off.</summary>
[Collection("console")]
public sealed class TalkLogTests : IDisposable
{
	private readonly string _file = Path.Combine(Path.GetTempPath(), $"fm-talk-{Guid.NewGuid():N}.jsonl");

	public TalkLogTests() => Environment.SetEnvironmentVariable("FM_TALK_LOG", _file);

	public void Dispose()
	{
		Environment.SetEnvironmentVariable("FM_TALK_LOG", null);
		File.Delete(_file);
	}

	[Fact]
	public async Task A_sentence_is_kept_with_what_ran_and_what_it_said()
	{
		var screen = Console.Out;
		var shown = new StringWriter();
		Console.SetOut(shown);
		try
		{
			TalkLog.Begin("koşar yavaşlasın biraz", tried: false);
			TalkLog.Picked("tweak: KeepItSimple");
			var code = await TalkLog.Ran(["tweak", "KeepItSimple", "--player", "Koşar"], _ => { Console.WriteLine("Basit Oyna açıldı"); return Task.FromResult(0); });
			TalkLog.End(code, inMatch: true);
		}
		finally { Console.SetOut(screen); }

		Assert.Contains("Basit Oyna açıldı", shown.ToString());
		var line = JsonNode.Parse(Assert.Single(File.ReadAllLines(_file)))!;
		Assert.Equal("koşar yavaşlasın biraz", line["sentence"]!.GetValue<string>());
		Assert.True(line["in_match"]!.GetValue<bool>());
		Assert.Equal(0, line["code"]!.GetValue<int>());
		Assert.Equal("tweak: KeepItSimple", line["picked"]![0]!.GetValue<string>());
		var ran = line["ran"]![0]!;
		Assert.Equal("tweak KeepItSimple --player Koşar", ran["command"]!.GetValue<string>());
		Assert.Contains("Basit Oyna açıldı", ran["answer"]!.GetValue<string>());
	}

	[Fact]
	public void Off_keeps_nothing()
	{
		Environment.SetEnvironmentVariable("FM_TALK_LOG", "off");
		TalkLog.Begin("kadro", tried: false);
		TalkLog.End(0, inMatch: false);
		Assert.False(File.Exists(_file));
	}
}
