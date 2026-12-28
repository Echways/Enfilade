namespace Enfilade.Tests;

public class CopyButtonTests : PanelContext
{
    [Fact]
    public void Text_copy_keeps_both_labels_in_the_layout_and_announces_success()
    {
        var copy = Render<CopyButton>(parameters => parameters
            .Add(button => button.Label, "Copy message")
            .Add(button => button.Text, "Copy message")
            .Add(button => button.Value, "message"));

        var label = copy.Find(".copy-label");
        Assert.Equal("true", label.GetAttribute("aria-hidden"));
        Assert.Equal("Copy message", label.QuerySelector(".copy-idle")!.TextContent);
        Assert.Equal(EnfiladeText.Copied, label.QuerySelector(".copy-confirmation")!.TextContent);
        Assert.Empty(copy.Find("[role=status]").TextContent.Trim());

        copy.Find("button").Click();

        copy.WaitForAssertion(() =>
        {
            Assert.Equal(EnfiladeText.Copied, copy.Find("[role=status]").TextContent.Trim());
            Assert.Equal("Copy message", copy.Find("button").GetAttribute("aria-label"));
            Assert.Contains("copied", copy.Find("button").ClassList);
        });
    }

    [Fact]
    public void Copy_line_uses_a_compact_button_with_the_supplied_accessible_name()
    {
        var copy = Render<CopyLine>(parameters => parameters
            .Add(line => line.Label, "Address")
            .Add(line => line.Value, "https://example.test/mcp")
            .Add(line => line.CopyLabel, "Copy address"));

        var button = copy.Find("button.copy-icon");

        Assert.Equal("Copy address", button.GetAttribute("aria-label"));
        Assert.Equal("Copy address", button.GetAttribute("title"));
    }
}
