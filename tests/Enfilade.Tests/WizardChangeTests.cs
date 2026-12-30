using Enfilade.Tests.Hosts;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;

namespace Enfilade.Tests;

public class WizardChangeTests : PanelContext
{
    private static void Expect(IRenderedComponent<FlowProbe> wizard, string titles, int current)
    {
        Assert.Equal(titles, string.Concat(wizard.FindAll(".step-title").Select(item => item.TextContent)));
        Assert.Equal(current, wizard.Instance.Current);
        Assert.Equal(titles[current].ToString(), Assert.Single(wizard.FindAll(".visible-step")).TextContent);
    }

    [Fact]
    public void Insertion_checks_steps_in_declared_order_and_finishes_on_C()
    {
        var wizard = Render<FlowProbe>(p => p.Add(host => host.Sequence, "AC"));
        wizard.Render(p => p.Add(host => host.Sequence, "ABC"));
        Expect(wizard, "ABC", 0);
        foreach (var index in new[] { 1, 2 })
        {
            wizard.Find(".btn-k").Click();
            wizard.WaitForAssertion(() => Expect(wizard, "ABC", index));
        }
        Assert.Equal(EnfiladeText.Finish, wizard.Find(".btn-k").TextContent);
        wizard.Find(".btn-k").Click();
        wizard.WaitForAssertion(() => Assert.Equal(1, wizard.Instance.Finished));
        Assert.Equal("ABC", wizard.Instance.Checks);
    }

    [Fact]
    public void Reorder_and_removal_keep_the_active_instance()
    {
        var wizard = Render<FlowProbe>(p => p.Add(host => host.Current, 1));
        wizard.Render(p => p.Add(host => host.Sequence, "ACB"));
        wizard.WaitForAssertion(() => Expect(wizard, "ACB", 2));
        wizard.Render(p => p.Add(host => host.Sequence, "AB"));
        wizard.WaitForAssertion(() => Expect(wizard, "AB", 1));
        wizard.Render(p => p.Add(host => host.Sequence, "BA"));
        wizard.WaitForAssertion(() => Expect(wizard, "BA", 0));
        wizard.Find(".btn-k").Click();
        wizard.WaitForAssertion(() => Expect(wizard, "BA", 1));
        Assert.Equal("B", wizard.Instance.Checks);
    }

    [Fact]
    public void Metadata_changes_in_one_parent_update()
    {
        var wizard = Render<FlowProbe>();
        wizard.Render(p => p.Add(host => host.FirstTitle, "New").Add(host => host.Detail, "Details"));
        Assert.Equal("New", wizard.Find(".step-title").TextContent);
        Assert.Equal("Details", Assert.Single(wizard.FindAll(".step-detail")).TextContent);
        Assert.Equal("New", wizard.Find(".wizard-body").GetAttribute("aria-label"));
    }

    [Fact]
    public void Empty_wizard_has_no_transition()
    {
        var wizard = Render<FlowProbe>(p => p.Add(host => host.Sequence, ""));
        Assert.Empty(wizard.FindAll(".wizard-actions button"));
        Assert.Empty(wizard.FindAll(".visible-step"));
        Assert.Equal(0, wizard.Instance.Finished);
    }

    [Theory]
    [InlineData("external", 0, "ABC", 1)]
    [InlineData("return", 2, "ABC", 2)]
    [InlineData("back", 2, "ABC", 1)]
    [InlineData("remove", 2, "AB", 1)]
    [InlineData("reorder", 2, "BAC", 2)]
    [InlineData("refuse", 0, "ABC", 1)]
    [InlineData("cancel", 0, "ABC", 0)]
    public async Task Pending_leave_cannot_apply_a_stale_result(string change, int start, string sequence, int expected)
    {
        var refreshed = 0;
        using var source = Services.GetRequiredService<CurrentPage>().Track(() => { refreshed++; return Task.CompletedTask; });
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var wizard = Render<FlowProbe>(p => p.Add(host => host.Current, start)
            .Add(host => host.Gate, gate.Task));
        var click = wizard.Find(".btn-k").ClickAsync(new MouseEventArgs());
        var started = await wizard.Instance.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal("ABC"[start], started);

        switch (change)
        {
            case "back":
                wizard.Find("button.link").Click();
                wizard.WaitForAssertion(() => Expect(wizard, "ABC", 1));
                break;
            case "return":
                wizard.Render(p => p.Add(host => host.Current, 0));
                wizard.Render(p => p.Add(host => host.Current, 2));
                break;
            case "remove":
            case "reorder":
                wizard.Render(p => p.Add(host => host.Sequence, sequence));
                break;
            case "external":
            case "refuse":
                wizard.Render(p => p.Add(host => host.Current, 1));
                break;
        }

        if (change == "refuse")
            gate.SetException(new PanelException("Old step"));
        else if (change == "cancel")
            gate.SetCanceled();
        else
            gate.SetResult();
        await click;

        Expect(wizard, sequence, expected);
        Assert.Equal(started.ToString(), wizard.Instance.Checks);
        Assert.Equal(0, wizard.Instance.Finished);
        Assert.Empty(wizard.FindAll(".step.failed"));
        Assert.Empty(Snackbar.ShownSnackbars);
        Assert.Equal(0, refreshed);
    }
}
