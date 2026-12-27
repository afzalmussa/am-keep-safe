using AMKeepSafe.Core.Browsers;
using AMKeepSafe.Core.Platform;
using AMKeepSafe.Tests.Support;

namespace AMKeepSafe.Tests.Checks.Rules;

public class SignedInPersonAppsTests
{
    [Fact]
    public async Task Reads_the_signed_in_persons_list_when_another_account_approved_the_prompt()
    {
        var reader = new FakeAccountApps("AnyDesk");
        var apps = new SignedInPersonAppsReader(new FakePcContext(new PcContext(false, @"PC\Admin", @" PC\Pat ")), reader);

        var person = await apps.GetAsync(CancellationToken.None);

        Assert.NotNull(person);
        Assert.Equal(@"PC\Admin", person.RunningAs);
        Assert.Equal(@"PC\Pat", person.SignedIn);
        Assert.True(person.CouldRead);
        Assert.Equal(["AnyDesk"], person.Names);
        Assert.Equal([@"PC\Pat"], reader.Accounts);
    }

    [Theory]
    [InlineData(@"PC\Pat", @"PC\Pat")]
    [InlineData(@"PC\Pat", @"pc\pat")]
    [InlineData(@"PC\Pat", null)]
    [InlineData("", @"PC\Pat")]
    public async Task Nothing_extra_is_read_on_the_persons_own_account_or_when_it_cant_be_told(string runningAs, string? signedIn)
    {
        var reader = new FakeAccountApps("AnyDesk");
        var apps = new SignedInPersonAppsReader(new FakePcContext(new PcContext(false, runningAs, signedIn)), reader);

        Assert.Null(await apps.GetAsync(CancellationToken.None));
        Assert.Equal(0, reader.Reads);
    }

    [Fact]
    public async Task A_list_that_cant_be_read_is_reported_rather_than_treated_as_empty()
    {
        var apps = new SignedInPersonAppsReader(new FakePcContext(new PcContext(false, @"PC\Admin", @"PC\Pat")), FakeAccountApps.CantRead());

        var person = await apps.GetAsync(CancellationToken.None);

        Assert.NotNull(person);
        Assert.False(person.CouldRead);
    }

    [Fact]
    public async Task A_reader_that_fails_counts_as_couldnt_read()
    {
        var apps = new SignedInPersonAppsReader(new FakePcContext(new PcContext(false, @"PC\Admin", @"PC\Pat")), FakeAccountApps.Failing());

        Assert.False((await apps.GetAsync(CancellationToken.None))!.CouldRead);
    }

    [Fact]
    public async Task If_the_account_cant_be_told_it_carries_on_as_the_persons_own()
    {
        var apps = new SignedInPersonAppsReader(new FailingPcContext(), new FakeAccountApps("AnyDesk"));

        Assert.Null(await apps.GetAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Cancelling_still_cancels()
    {
        using var cancel = new CancellationTokenSource();
        await cancel.CancelAsync();
        var apps = new SignedInPersonAppsReader(new CancellingPcContext(), new FakeAccountApps("AnyDesk"));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => apps.GetAsync(cancel.Token));
    }

    private sealed class FailingPcContext : IPcContextInfo
    {
        public Task<PcContext> GetAsync(CancellationToken cancellationToken) => throw new InvalidOperationException("PowerShell failed");
    }

    private sealed class CancellingPcContext : IPcContextInfo
    {
        public Task<PcContext> GetAsync(CancellationToken cancellationToken) => Task.FromCanceled<PcContext>(cancellationToken);
    }
}
