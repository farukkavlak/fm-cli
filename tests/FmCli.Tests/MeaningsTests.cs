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
			 {"Kind": "player", "Group": "3", "Id": "PI_STAY_WIDER", "Name": "Geniş Alanda Oyna", "Pros": "a | b"},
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
	}

	[Fact]
	public void Not_an_array_is_none() =>
		Assert.Empty(Meanings.Parse(JsonDocument.Parse("""{"Error": "x"}""").RootElement));
}
