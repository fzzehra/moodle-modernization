using Bunit;
using Microsoft.AspNetCore.Components;
using MudBlazor;
using MudBlazor.Services;

namespace Moodle.UnitTests;

/// <summary>
/// YZ destekli (Claude Code): MudBlazor bUnit kurulumu ve dönüşümde güvendiğimiz işaretleme davranışları
/// (başlık düzeyi, gönderen düğme, role=alert, tablo satırları). MudBlazor servisleri yalnız eşzamansız
/// kapatılabildiği için bağlam "await using" ile açılır.
/// </summary>
public sealed class MudBlazorSetupTests
{
    private static BunitContext Context()
    {
        var context = new BunitContext();
        context.Services.AddMudServices();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        return context;
    }

    private static RenderFragment Text(string value) => builder => builder.AddContent(0, value);

    [Fact]
    public async Task Text_keeps_the_requested_heading_level()
    {
        await using var context = Context();
        var text = context.Render<MudText>(p => p.Add(x => x.Typo, Typo.h6).Add(x => x.HtmlTag, "h1").Add(x => x.ChildContent, Text("Courses")));
        Assert.Equal("Courses", text.Find("h1").TextContent);
    }

    [Fact]
    public async Task Button_can_still_submit_a_form()
    {
        await using var context = Context();
        var button = context.Render<MudButton>(p => p.Add(x => x.ButtonType, ButtonType.Submit).Add(x => x.ChildContent, Text("Save")));
        Assert.Equal("submit", button.Find("button").GetAttribute("type"));
    }

    [Fact]
    public async Task Alert_accepts_role_and_test_id()
    {
        await using var context = Context();
        var alert = context.Render<MudAlert>(p => p.AddUnmatched("role", "alert").AddUnmatched("data-testid", "notice").Add(x => x.ChildContent, Text("Failed")));
        Assert.Contains("Failed", alert.Find("[role=alert][data-testid=notice]").TextContent);
    }

    [Fact]
    public async Task Simple_table_keeps_native_rows_inside_a_paper()
    {
        await using var context = Context();
        RenderFragment rows = builder => builder.AddMarkupContent(0, "<tbody><tr data-row=\"1\"><td>A</td></tr></tbody>");
        var paper = context.Render<MudPaper>(p => p.Add(x => x.ChildContent, (RenderFragment)(builder =>
        {
            builder.OpenComponent<MudSimpleTable>(0);
            builder.AddComponentParameter(1, nameof(MudSimpleTable.ChildContent), rows);
            builder.CloseComponent();
        })));
        Assert.Single(paper.FindAll("table tbody tr[data-row='1']"));
    }
}
