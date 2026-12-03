using System.Text.Json;
using FmCli.Nl;
using Xunit;

namespace FmCli.Tests;

/// <summary>The game's choices as the plugin answers them (/meanings): rows by kind and id, a row without either left out.</summary>
public sealed class MeaningsTests
{
	[Fact]
	public void Rows_are_read_by_kind_and_id_and_one_without_them_is_left_out()
	{
		using var doc = JsonDocument.Parse("""
			[{"Kind": "tweak", "Group": "", "Id": "TakeABreather", "GroupName": "", "Name": "Soluklan", "Full": "", "Description": "Oyunu yavaşlat", "Pros": "", "Cons": ""},
			 {"Kind": "player", "Group": "3", "Id": "PI_STAY_WIDER", "GroupNo": 0, "No": 25, "Name": "Geniş Alanda Oyna", "Pros": "a | b"},
			 {"Kind": "team", "Id": ""},
			 {"Id": "x"}]
			""");
		var all = Meanings.Parse(doc.RootElement);
		Assert.Equal(["TakeABreather", "PI_STAY_WIDER"], all.Select(m => m.Id));
		Assert.Equal(Meanings.Tweak, all[0].Kind);
		Assert.Equal("Soluklan", all[0].Name);
		Assert.Equal("3", all[1].Group);
		Assert.Equal("", all[1].Description);
		Assert.Equal("a | b", all[1].Pros);
		Assert.Equal((0L, 25L), (all[1].GroupNo, all[1].No));
		Assert.Equal((-1L, -1L), (all[0].GroupNo, all[0].No));
	}

	[Fact]
	public void Not_an_array_is_none() =>
		Assert.Empty(Meanings.Parse(JsonDocument.Parse("""{"Error": "x"}""").RootElement));

	[Fact]
	public void A_default_is_told_by_its_id()
	{
		static Meaning M(string id) => new("team", "g", id, "", "", "", "", "", "");
		Assert.True(Meanings.IsDefault(M("TempoNone")));
		Assert.True(Meanings.IsDefault(M("PI_NONE")));
		Assert.True(Meanings.IsDefault(M("DefensiveLineStandard")));
		Assert.False(Meanings.IsDefault(M("DefensiveLineDeeper")));
	}
}
