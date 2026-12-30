using Enfilade.Tests.Hosts;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;

namespace Enfilade.Tests;

public class FormRevisionTests : PanelContext
{
    [Theory]
    [InlineData(false, false, "ok")]
    [InlineData(true, false, "ok")]
    [InlineData(false, true, "ok")]
    [InlineData(true, true, "ok")]
    [InlineData(false, true, "field")]
    [InlineData(false, true, "panel")]
    public async Task Only_the_submitted_version_can_close_the_sheet(bool reload, bool swap, string outcome)
    {
        var refresh = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var source = Services.GetRequiredService<CurrentPage>().Track(() =>
        {
            entered.TrySetResult();
            return reload ? refresh.Task : Task.CompletedTask;
        });
        var dialogs = Services.GetRequiredService<IDialogService>();
        var ui = Render<MudDialogProvider>();
        var opening = ui.InvokeAsync(() => dialogs.ShowFormAsync<SaveProbe, OrderDraft>("Заказ"));
        ui.WaitForElement("form input").Change("First");
        var probe = ui.FindComponent<SaveProbe>().Instance;
        var first = probe.Draft;
        var original = ui.FindComponent<EditForm>().Instance.EditContext!;
        ui.Find("form").Submit();
        Assert.Same(first, probe.Sent);
        if (reload)
        {
            probe.Pending.SetResult(true);
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        }

        if (swap)
            ui.Find(".swap").Click();
        ui.Find("form input").Change("Second");
        var edit = ui.FindComponent<EditForm>().Instance.EditContext!;
        Assert.Equal(swap, !ReferenceEquals(original, edit));
        var messages = new ValidationMessageStore(edit);
        var field = edit.Field(nameof(OrderDraft.Customer));
        if (swap)
            await ui.InvokeAsync(() => messages.Add(field, "new"));
        ui.Find("form").Submit();
        Assert.Equal(1, probe.Calls);
        Assert.True(ui.Find("form button[type=submit]").HasAttribute("disabled"));

        if (reload)
            refresh.SetResult();
        else if (outcome == "field")
            probe.Pending.SetException(new FieldException(nameof(OrderDraft.Customer), "old"));
        else if (outcome == "panel")
            probe.Pending.SetException(new PanelException("old"));
        else
            probe.Pending.SetResult(true);

        ui.WaitForAssertion(() => Assert.False(ui.Find("form button[type=submit]").HasAttribute("disabled")));
        Assert.False(opening.IsCompleted);
        Assert.Same(edit, ui.FindComponent<EditForm>().Instance.EditContext);
        Assert.Equal("Second", probe.Draft.Customer);
        Assert.Empty(ui.FindAll(".form-error"));
        Assert.Equal(reload || (!swap && outcome == "ok"), entered.Task.IsCompleted);
        var form = ui.FindComponent<Form>().Instance;
        Assert.True(form.IsDirty);
        if (swap)
        {
            Assert.Equal("new", Assert.Single(edit.GetValidationMessages()));
            await ui.InvokeAsync(() => messages.Clear());
        }
        else
        {
            ui.Find("form input").Change("First");
            Assert.False(form.IsDirty);
        }

        refresh.TrySetResult();
        ui.Find("form").Submit();
        Assert.Same(probe.Draft, await opening.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.Equal(2, probe.Calls);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Cancel_or_refuse_then_retry(bool cancel)
    {
        var pending = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var calls = 0;
        var draft = new OrderDraft { Customer = "A" };
        var form = Render<Form>(p => p.Add(x => x.Model, draft)
            .Add(x => x.TrySaveAsync, _ => ++calls == 1 ? pending.Task : Task.FromResult(true)));
        var edit = form.FindComponent<EditForm>().Instance.EditContext!;
        draft.Customer = "B";
        await form.InvokeAsync(() => edit.NotifyFieldChanged(edit.Field(nameof(OrderDraft.Customer))));
        var firstSubmit = form.Find("form").SubmitAsync(EventArgs.Empty);
        form.WaitForAssertion(() => Assert.Equal(1, calls));
        if (cancel)
            pending.SetCanceled();
        else
            pending.SetResult(false);
        await firstSubmit;
        form.WaitForAssertion(() => Assert.False(form.Find("button[type=submit]").HasAttribute("disabled")));
        Assert.True(form.Instance.IsDirty);
        Assert.Empty(Snackbar.ShownSnackbars);
        await form.Find("form").SubmitAsync(EventArgs.Empty);
        Assert.Equal(2, calls);
        Assert.False(form.Instance.IsDirty);
    }

    private sealed class Entry
    {
        [System.ComponentModel.DataAnnotations.Required]
        public string Name { get; set; } = "A";
        public string Peer { get; set; } = "";
        public OrderDraft Child { get; } = new();
    }

    [Theory]
    [InlineData("", "")]
    [InlineData("Child.Missing", "")]
    [InlineData("Child.Customer", "Customer")]
    [InlineData("Peer", "Peer")]
    public void Server_errors_do_not_block_the_next_validation(string path, string name)
    {
        var entry = new Entry();
        var calls = 0;
        var form = Render<Form>(p => p.Add(x => x.Model, entry)
            .Add(x => x.TrySaveAsync, _ => ++calls == 1
                ? throw new FieldException(path, "server")
                : Task.FromResult(true)));
        var edit = form.FindComponent<EditForm>().Instance.EditContext!;
        form.Find("form").Submit();
        var id = name == "Customer" ? new FieldIdentifier(entry.Child, name) : edit.Field(name);
        Assert.Equal("server", Assert.Single(edit.GetValidationMessages(id)));
        if (name.Length == 0)
        {
            Assert.Equal("server", form.Find(".form-error").TextContent);
            Assert.Single(form.FindAll(".form-error + .form-actions button[type=submit]"));
        }

        entry.Name = "";
        form.Find("form").Submit();
        Assert.Equal(1, calls);
        Assert.DoesNotContain("server", edit.GetValidationMessages());
        Assert.NotEmpty(edit.GetValidationMessages(edit.Field(nameof(Entry.Name))));
        entry.Name = "B";
        entry.Child.Customer = "new";
        form.Find("form").Submit();
        Assert.Equal(2, calls);
        Assert.Empty(edit.GetValidationMessages());
        Assert.Empty(form.FindAll(".form-error"));
    }

    [Fact]
    public void Replacing_model_drops_panel_error()
    {
        var form = Render<Form>(p => p.Add(x => x.Model, new Entry())
            .Add(x => x.TrySaveAsync, _ => throw new PanelException("old")));
        form.Find("form").Submit();
        Assert.Equal("old", form.Find(".form-error").TextContent);
        Assert.Single(form.FindAll(".form-error + .form-actions button[type=submit]"));
        form.Render(p => p.Add(x => x.Model, new Entry()));
        Assert.Empty(form.FindAll(".form-error"));
        Assert.False(form.Instance.IsDirty);
    }

    private sealed class Moving
    {
        [System.Text.Json.Serialization.JsonIgnore]
        public string Value { get; set; } = "A";
        public bool Tick { get; init; }
        private int _counter;
        public int Computed => Tick ? ++_counter : 0;
    }

    [Fact]
    public void Custom_key_controls_ignored_and_computed_values()
    {
        var stable = new Moving();
        var json = Render<Form>(p => p.Add(x => x.Model, stable));
        stable.Value = "B";
        json.Render(p => p.Add(x => x.Model, stable));
        Assert.False(json.Instance.IsDirty);
        var model = new Moving { Tick = true };
        json.Render(p => p.Add(x => x.Model, model));
        json.Render(p => p.Add(x => x.Model, model));
        Assert.True(json.Instance.IsDirty);

        var reads = 0;
        string Key(object value)
        {
            reads++;
            return ((Moving)value).Value;
        }

        var form = Render<Form>(p => p.Add(x => x.Model, model)
            .Add(x => x.SnapshotKey, Key).Add(x => x.ChangeVersion, 0L));
        form.Render(p => p.Add(x => x.ChangeVersion, 0L));
        Assert.Equal(1, reads);
        model.Value = "B";
        form.Render(p => p.Add(x => x.ChangeVersion, 1L));
        Assert.True(form.Instance.IsDirty);
        model.Value = "A";
        form.Render(p => p.Add(x => x.ChangeVersion, 2L));
        Assert.False(form.Instance.IsDirty);
    }

    [Fact]
    public void Unsupported_json_stays_dirty_even_after_success()
    {
        var calls = 0;
        var form = Render<Form>(p => p.Add(x => x.Model, new { Type = typeof(Entry) })
            .Add(x => x.TrySaveAsync, _ => Task.FromResult(++calls == 1)));
        Assert.True(form.Instance.IsDirty);
        form.Find("form").Submit();
        Assert.Equal(1, calls);
        Assert.True(form.Instance.IsDirty);
        Assert.Empty(Snackbar.ShownSnackbars);
    }
}
