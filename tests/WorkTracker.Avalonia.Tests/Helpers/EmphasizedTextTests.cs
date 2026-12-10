using FluentAssertions;
using WorkTracker.Avalonia.Helpers;

namespace WorkTracker.Avalonia.Tests.Helpers;

public class EmphasizedTextTests
{
	[Theory]
	[InlineData("zbývá {0}", "zbývá ", "")]
	[InlineData("{0} left", "", " left")]
	[InlineData("still {0} to go", "still ", " to go")]
	public void Format_SplitsTheTemplateAroundTheEmphasis(string template, string before, string after)
	{
		EmphasizedText.Format(template, "18 min").Should().Be(new EmphasizedText(before, "18 min", after));
	}

	[Fact]
	public void Format_TemplateWithoutPlaceholder_IsFollowedByTheEmphasis()
	{
		EmphasizedText.Format("DailyGoalRemaining", "18 min").Should().Be(new EmphasizedText("DailyGoalRemaining", "18 min", ""));
	}
}
