using FluentAssertions;
using WorkTracker.Avalonia.Models;
using WorkTracker.Avalonia.ViewModels;

namespace WorkTracker.Avalonia.Tests.ViewModels;

public class AlertViewModelTests
{
	[Theory]
	[InlineData(AlertKind.Information, "Cancel", true)]
	[InlineData(AlertKind.Warning, "Cancel", true)]
	[InlineData(AlertKind.Destructive, "Cancel", false)]
	[InlineData(AlertKind.Destructive, null, true)]
	public void DefaultButton_IsCancel_OnlyBeforeSomethingThatCantBeUndone(AlertKind kind, string? cancel, bool primaryDefault)
	{
		new AlertViewModel(new Alert("Title", null, kind, "OK", cancel)).IsPrimaryDefault.Should().Be(primaryDefault);
	}

	[Fact]
	public void Details_AreShownOnlyWhenThereAreAny()
	{
		new AlertViewModel(new Alert("Title", null, AlertKind.Error, "OK", Details: " ")).HasDetails.Should().BeFalse();
		new AlertViewModel(new Alert("Title", null, AlertKind.Error, "OK", Details: "Boom")).HasDetails.Should().BeTrue();
	}

	[Fact]
	public void Confirm_AndCancel_CloseWithTheirAnswer()
	{
		var viewModel = new AlertViewModel(new Alert("Title", null, AlertKind.Destructive, "Delete", "Cancel"));
		var closed = 0;
		viewModel.CloseAction = () => closed++;

		viewModel.ConfirmCommand.Execute(null);
		viewModel.DialogResult.Should().BeTrue();
		viewModel.CancelCommand.Execute(null);
		viewModel.DialogResult.Should().BeFalse();
		closed.Should().Be(2);
	}
}
