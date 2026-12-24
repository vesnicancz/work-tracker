namespace WorkTracker.Avalonia.Models;

/// <summary>
/// How much work the user aims for: a number of hours a day, in steps of <see cref="HoursStep"/>, and
/// <see cref="WorkDaysPerWeek"/> such days a week.
/// </summary>
public static class WorkTarget
{
	public const double DefaultDailyHours = 8;
	public const double MinDailyHours = 0.5;
	public const double MaxDailyHours = 24;
	public const double HoursStep = 0.5;
	public const int WorkDaysPerWeek = 5;

	/// <summary>
	/// <paramref name="hours"/> when it is a daily target the settings allow, <see cref="DefaultDailyHours"/>
	/// otherwise, as for a hand-edited value in the settings file.
	/// </summary>
	public static double Normalize(double hours) =>
		hours is >= MinDailyHours and <= MaxDailyHours && hours % HoursStep == 0 ? hours : DefaultDailyHours;

	/// <summary>
	/// The daily target the settings allow nearest to <paramref name="hours"/>, for a value the user typed.
	/// </summary>
	public static double Coerce(double hours) =>
		double.IsNaN(hours)
			? DefaultDailyHours
			: Math.Clamp(Math.Round(hours / HoursStep, MidpointRounding.AwayFromZero) * HoursStep, MinDailyHours, MaxDailyHours);

	public static TimeSpan Daily(double dailyHours) => TimeSpan.FromHours(dailyHours);

	public static TimeSpan Weekly(double dailyHours) => Daily(dailyHours) * WorkDaysPerWeek;
}
