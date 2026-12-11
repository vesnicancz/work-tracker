using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Logging;
using Microsoft.Identity.Client;
using Microsoft.Identity.Client.Extensions.Msal;
using WorkTracker.Application;
using WorkTracker.Plugin.Abstractions;

namespace WorkTracker.Infrastructure.Auth;

public sealed class MsalTokenProviderFactory(ILoggerFactory loggerFactory) : ITokenProviderFactory
{
	public async Task<ITokenProvider> CreateAsync(string tenantId, string clientId, string[] scopes, InteractiveAuthFlow interactiveFlow, string loopbackRedirectPath = "")
	{
		if (loopbackRedirectPath.Length > 0 && !loopbackRedirectPath.StartsWith('/'))
		{
			throw new ArgumentException("The redirect path must be empty or start with '/'.", nameof(loopbackRedirectPath));
		}

		var authority = $"https://login.microsoftonline.com/{tenantId}";

		// Hash tenantId:clientId to produce a safe filename (prevents path traversal via user-provided values)
		var safeKey = Convert.ToHexString(
			SHA256.HashData(Encoding.UTF8.GetBytes($"{tenantId}:{clientId}")));
		var cacheFileName = $"msal_{safeKey}.bin";

		var logger = loggerFactory.CreateLogger<MsalTokenProvider>();

		var storageProperties = new StorageCreationPropertiesBuilder(cacheFileName, WorkTrackerPaths.MsalCacheDirectory)
			.WithMacKeyChain("WorkTracker", $"msal-{safeKey}")
			.WithLinuxKeyring("worktracker", "default", "MSAL token cache",
				new KeyValuePair<string, string>("app", "worktracker"),
				new KeyValuePair<string, string>("cache", safeKey))
			.Build();

		var cacheHelper = await MsalCacheHelper.CreateAsync(storageProperties);

		try
		{
			cacheHelper.VerifyPersistence();
		}
		catch (MsalCachePersistenceException ex)
		{
			logger.LogWarning(ex, "Encrypted token cache not available, falling back to unprotected file");

			var fallbackProperties = new StorageCreationPropertiesBuilder($"msal_{safeKey}_plain.bin", WorkTrackerPaths.MsalCacheDirectory)
				.WithLinuxUnprotectedFile()
				.Build();

			cacheHelper = await MsalCacheHelper.CreateAsync(fallbackProperties);
		}

		var msalApp = PublicClientApplicationBuilder
			.Create(clientId)
			.WithAuthority(authority)
			.WithDefaultRedirectUri()
			.Build();
		cacheHelper.RegisterCache(msalApp.UserTokenCache);

		IPublicClientApplication CreateLoopbackApp(string redirectUri)
		{
			var loopbackApp = PublicClientApplicationBuilder
				.Create(clientId)
				.WithAuthority(authority)
				.WithRedirectUri(redirectUri)
				.Build();
			cacheHelper.RegisterCache(loopbackApp.UserTokenCache);
			return loopbackApp;
		}

		return new MsalTokenProvider(msalApp, CreateLoopbackApp, scopes, interactiveFlow, loopbackRedirectPath, logger);
	}
}
