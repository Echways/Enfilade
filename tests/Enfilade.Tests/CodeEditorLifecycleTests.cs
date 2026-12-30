using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.JSInterop;
using Microsoft.Extensions.DependencyInjection;

namespace Enfilade.Tests;

public class CodeEditorLifecycleTests : PanelContext
{
    private const string Module = "http://localhost/_content/Enfilade/editor.js";
    private readonly TaskCompletionSource<IJSObjectReference> _import = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public CodeEditorLifecycleTests() => Services.AddSingleton<IJSRuntime>(new ImportRuntime(_import.Task));

    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(5);

    [Fact]
    public async Task Removing_during_import_releases_only_the_module()
    {
        var module = new Probe();
        var host = Render<Host>();
        var instance = host.FindComponent<CodeEditor>().Instance;

        host.Render(p => p.Add(h => h.Visible, false));
        Assert.Empty(host.FindComponents<CodeEditor>());
        _import.SetResult(module);
        await module.Released.Task.WaitAsync(Limit);
        await instance.DisposeAsync();

        Assert.Null(module.Reference);
        Assert.Empty(module.Calls);
        Assert.Equal(1, module.Releases);
    }

    [Fact]
    public async Task Creation_remembers_the_mode_supplied_after_import()
    {
        var module = new Probe();
        var editor = Render<CodeEditor>();
        editor.Render(p => p.Add(e => e.ReadOnly, true));

        _import.SetResult(module);
        await module.Created.Task.WaitAsync(Limit);
        editor.Render(p => p.Add(e => e.ReadOnly, true));
        editor.Render(p => p.Add(e => e.ReadOnly, false));
        await module.FirstChange.Task.WaitAsync(Limit);

        Assert.Equal(new[] { "create:True", "setReadOnly:False" }, module.Calls);
    }

    [Fact]
    public async Task Changes_during_create_and_reconfiguration_are_serialized()
    {
        var create = Gate();
        var change = Gate();
        var module = new Probe { Creating = create.Task, Changing = change.Task };
        _import.SetResult(module);
        var editor = Render<CodeEditor>();
        await module.Created.Task.WaitAsync(Limit);

        editor.Render(p => p.Add(e => e.ReadOnly, true));
        Assert.Single(module.Calls);
        create.SetResult();
        await module.FirstChange.Task.WaitAsync(Limit);
        editor.Render(p => p.Add(e => e.ReadOnly, false));
        Assert.Equal(new[] { "create:False", "setReadOnly:True" }, module.Calls);
        change.SetResult();
        await module.SecondChange.Task.WaitAsync(Limit);

        Assert.Equal(new[] { "create:False", "setReadOnly:True", "setReadOnly:False" }, module.Calls);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Removing_the_component_releases_the_view_and_reference_once(bool pending)
    {
        var create = Gate();
        var module = new Probe { Creating = pending ? create.Task : Task.CompletedTask };
        _import.SetResult(module);
        var host = Render<Host>();
        var instance = host.FindComponent<CodeEditor>().Instance;
        await module.Created.Task.WaitAsync(Limit);
        var reference = Assert.IsType<DotNetObjectReference<CodeEditor>>(module.Reference);
        Assert.Same(instance, reference.Value);

        host.Render(p => p.Add(h => h.Visible, false));
        Assert.Empty(host.FindComponents<CodeEditor>());
        if (pending)
        {
            Assert.Single(module.Calls);
            create.SetResult();
        }
        await module.Released.Task.WaitAsync(Limit);
        await instance.DisposeAsync();

        Assert.Throws<ObjectDisposedException>(() => reference.Value);
        Assert.Equal(new[] { "create:False", "dispose" }, module.Calls);
        Assert.Equal(1, module.Releases);
    }

    public sealed class Host : ComponentBase
    {
        [Parameter] public bool Visible { get; set; } = true;

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            if (!Visible)
                return;

            builder.OpenComponent<CodeEditor>(0);
            builder.CloseComponent();
        }
    }

    private static TaskCompletionSource Gate() =>
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    private sealed class ImportRuntime(Task<IJSObjectReference> import) : IJSRuntime
    {
        public ValueTask<TResult> InvokeAsync<TResult>(string identifier, object?[]? args) =>
            InvokeAsync<TResult>(identifier, CancellationToken.None, args);

        public async ValueTask<TResult> InvokeAsync<TResult>(string identifier, CancellationToken cancellationToken, object?[]? args)
        {
            Assert.Equal("import", identifier);
            Assert.Equal(Module, Assert.Single(args!));
            return (TResult)await import.WaitAsync(cancellationToken);
        }
    }

    private sealed class Probe : IJSObjectReference
    {
        public Task Creating { get; init; } = Task.CompletedTask;
        public Task Changing { get; init; } = Task.CompletedTask;
        public TaskCompletionSource Created { get; } = Gate();
        public TaskCompletionSource FirstChange { get; } = Gate();
        public TaskCompletionSource SecondChange { get; } = Gate();
        public TaskCompletionSource Released { get; } = Gate();
        public List<string> Calls { get; } = [];
        public object? Reference { get; private set; }
        public int Releases { get; private set; }

        public ValueTask<TResult> InvokeAsync<TResult>(string identifier, object?[]? args) =>
            InvokeAsync<TResult>(identifier, CancellationToken.None, args);

        public async ValueTask<TResult> InvokeAsync<TResult>(string identifier, CancellationToken cancellationToken, object?[]? args)
        {
            switch (identifier)
            {
                case "create":
                    Reference = args![1];
                    Calls.Add($"create:{args![3]}");
                    Created.SetResult();
                    await Creating;
                    break;
                case "setReadOnly":
                    Calls.Add($"setReadOnly:{args![1]}");
                    if (FirstChange.TrySetResult())
                        await Changing;
                    else
                        SecondChange.SetResult();
                    break;
                case "dispose":
                    Calls.Add(identifier);
                    break;
                default:
                    throw new InvalidOperationException(identifier);
            }
            return default!;
        }

        public ValueTask DisposeAsync()
        {
            Releases++;
            Released.TrySetResult();
            return ValueTask.CompletedTask;
        }
    }
}
