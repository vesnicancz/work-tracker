namespace WorkTracker.Plugin.Abstractions;

public interface ITokenProviderFactory
{
	/// <param name="loopbackRedirectPath">
	/// Path of the redirect URI for <see cref="InteractiveAuthFlow.SystemBrowser"/>, e.g. <c>/callback</c> when the Entra app
	/// registration lists <c>http://localhost/callback</c>. Empty for a registration with plain <c>http://localhost</c>.
	/// Entra ignores the port of a loopback redirect URI, but the path has to match.
	/// </param>
	Task<ITokenProvider> CreateAsync(string tenantId, string clientId, string[] scopes, InteractiveAuthFlow interactiveFlow, string loopbackRedirectPath = "");
}
