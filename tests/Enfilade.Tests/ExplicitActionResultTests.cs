using Microsoft.Extensions.DependencyInjection;

namespace Enfilade.Tests;

public class ExplicitActionResultTests : PanelContext
{
    [Theory]
    [InlineData(ActResult.Done, true, 1)]
    [InlineData(ActResult.Failed, true, 1)]
    [InlineData(ActResult.Cancelled, true, 0)]
    [InlineData(ActResult.Declined, true, 0)]
    [InlineData(ActResult.Done, false, 0)]
    [InlineData(ActResult.Failed, false, 0)]
    public void Explicit_result_controls_success_and_refresh(ActResult result, bool refresh, int expected)
    {
        var calls = 0;
        var refreshes = 0;
        using var source = Services.GetRequiredService<CurrentPage>().Track(() =>
        {
            refreshes++;
            return Task.CompletedTask;
        });

        async Task<ActResult> Run()
        {
            calls++;
            await Task.Yield();
            return result;
        }

        var button = Render<Button>(parameters => parameters
            .Add(button => button.OnClickResult, (Func<Task<ActResult>>)Run)
            .Add(button => button.Done, "saved")
            .Add(button => button.Refresh, refresh));

        button.Find("button").Click();
        button.WaitForAssertion(() => Assert.False(button.Find("button").HasAttribute("disabled")));
        Assert.Equal(1, calls);
        Assert.Equal(expected, refreshes);
        if (result == ActResult.Done)
            Assert.Equal("saved", Assert.Single(Snackbar.ShownSnackbars).Message);
        else
            Assert.Empty(Snackbar.ShownSnackbars);
    }
}
