using FmCli;
using Xunit;

namespace FmCli.Tests;

/// <summary>How a typed name is held against a person's (T246): marks inside a name, the game's id.</summary>
public class PersonNamesTests
{
	[Theory]
	[InlineData("Luca Williams-Barnett", "Luca Williams-Barnett")]
	[InlineData("Luca Williams-Barnett", "Williams-Barnett")]
	[InlineData("Luca Williams-Barnett", "Williams Barnett")]
	[InlineData("Luca Williams-Barnett", "williamsbarnett")]
	[InlineData("Jun'ai Byfield", "Jun'ai Byfield")]
	[InlineData("Jun'ai Byfield", "Junai Byfield")]
	[InlineData("Jun'ai Byfield", "Jun ai Byfield")]
	[InlineData("Jun’ai Byfield", "Jun'ai Byfield")]   // the typographic apostrophe
	[InlineData("Jun'ai Byfield", "Byfield")]
	[InlineData("Souza", "souza")]
	[InlineData("João Victor de Souza Menezes", "Souza")]
	[InlineData("Dorgéles Néné", "nene")]
	[InlineData("Luka Čerin", "cerin")]
	public void HasTheWords(string name, string typed) => Assert.True(Program.NameHasWords(name, typed));

	[Theory]
	[InlineData("Simone Nocerino", "cerin")]      // held inside a word, not one of its words
	[InlineData("Darren Byfield", "Jun'ai Byfield")]
	[InlineData("Matteo Zazza", "zzzq")]
	[InlineData("Luca Williams-Barnett", "Williams Barnet Luca X")]
	[InlineData("Anyone", "")]
	public void LacksTheWords(string name, string typed) => Assert.False(Program.NameHasWords(name, typed));

	[Theory]
	[InlineData("Jun'ai Byfield", "Junai Byfield", true)]
	[InlineData("Jun'ai Byfield", "jun ai byfield", true)]
	[InlineData("Luca Williams-Barnett", "Luca Williams Barnett", true)]
	[InlineData("Jun'ai Byfield", "Byfield", false)]       // a part of the name is not the whole
	[InlineData("Nenê", "néné", true)]
	[InlineData("Dorgéles Néné", "néné", false)]
	public void SameName(string name, string typed, bool same) => Assert.Equal(same, Program.SameName(name, typed));

	[Theory]
	[InlineData("Luca Williams-Barnett", "will barn", true)]
	[InlineData("Jun'ai Byfield", "jun byf", true)]
	[InlineData("Matteo Zazza", "zzzq", false)]
	public void StartsTheWords(string name, string typed, bool starts) => Assert.Equal(starts, Program.NameStartsWords(name, typed));

	[Theory]
	[InlineData("#2000485995", "", "2000485995")]
	[InlineData("Byfield #2000485995", "Byfield", "2000485995")]
	[InlineData("Jun'ai Byfield", "Jun'ai Byfield", null)]
	[InlineData("Player 2000", "Player 2000", null)]      // a number in a name is not an id
	public void TheIdIsTakenOff(string wanted, string name, string? id) =>
		Assert.Equal((name, id), Program.PersonId(wanted));

	[Theory]
	[InlineData(new[] { "actions", "--uid", "2000485995" }, "#2000485995")]
	[InlineData(new[] { "actions", "--uid", "#2000485995", "Praise" }, "#2000485995")]
	[InlineData(new[] { "actions", "--uid", "Byfield" }, "")]
	[InlineData(new[] { "actions", "--uid" }, "")]
	[InlineData(new[] { "actions", "Byfield" }, null)]
	public void TheUidFlag(string[] args, string? want) => Assert.Equal(want, Program.UidFlag(args));
}
