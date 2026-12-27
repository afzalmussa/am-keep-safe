using AMKeepSafe.Core.Browsers;

namespace AMKeepSafe.Core.Platform;

/// <summary>Reads the apps installed only for one Windows account, from that account's own list.</summary>
public interface IAccountAppsReader
{
    /// <summary>
    /// The names in the account's list of installed apps. Null if it can't be read, for example
    /// because the account isn't signed in, so its settings aren't loaded.
    /// </summary>
    IReadOnlyList<string>? InstalledProgramNames(string account);
}

/// <summary>The apps installed only for the person signed in at the screen.</summary>
/// <param name="Names">Null if their list couldn't be read.</param>
public sealed record SignedInPersonApps(string RunningAs, string SignedIn, IReadOnlyList<string>? Names)
{
    public bool CouldRead => Names is not null;
}

public interface ISignedInPersonApps
{
    /// <summary>Null when the app runs as the person signed in, so their apps are already the ones it sees.</summary>
    Task<SignedInPersonApps?> GetAsync(CancellationToken cancellationToken);
}

/// <summary>
/// When someone approves the administrator prompt with another account, the app sees that account's
/// apps, not the signed-in person's. This also reads the signed-in person's own list, which Windows
/// keeps loaded while they're signed in, so an app installed only for them isn't missed.
/// </summary>
public sealed class SignedInPersonAppsReader(IPcContextInfo account, IAccountAppsReader reader) : ISignedInPersonApps
{
    public async Task<SignedInPersonApps?> GetAsync(CancellationToken cancellationToken)
    {
        PcContext context;
        try
        {
            context = await account.GetAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // If the account can't be told, assume it's the person's own, as the other checks do.
            return null;
        }

        if (context is not { IsDifferentAccount: true, SignedInUser: { } signedInUser })
        {
            return null;
        }

        var signedIn = signedInUser.Trim();
        IReadOnlyList<string>? names;
        try
        {
            names = reader.InstalledProgramNames(signedIn);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            names = null;
        }

        return new SignedInPersonApps(context.RunningAs.Trim(), signedIn, names);
    }
}
