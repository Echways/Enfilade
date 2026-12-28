using System.Security.Claims;
using Enfilade;
using Enfilade.Account;
using Enfilade.Account.Demo;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

var builder = WebApplication.CreateBuilder(args);
if (!builder.Environment.IsDevelopment())
    throw new InvalidOperationException("Run the account demo locally in the Development environment.");

const string scheme = CookieAuthenticationDefaults.AuthenticationScheme;
builder.Services.AddAuthentication(scheme).AddCookie(options => options.LoginPath = "/login");
builder.Services.AddAuthorization();
builder.Services.AddSingleton(new DemoCustomer(builder.Configuration.GetValue<bool>("Demo:WithoutSubscription")));
builder.Services.AddEnfilade(shell =>
{
    shell.Brand = "Fieldwork";
    shell.Appearance = Appearance.System;
    shell.TimeZone = "UTC";
    shell.Languages = ["en", "ru"];
    shell.LoginPath = "login";
    shell.ShowVersion = false;
})
.AddAccount<DemoAccountService>()
.AddSection<AccountPage>(() => DemoText.Account);

var app = builder.Build();
app.UseAuthentication();
app.UseAuthorization();
app.MapEnfilade();
app.MapGet("/", () => Results.Redirect("account"));
app.MapPost("/demo/sign-in", async (HttpContext http, IAntiforgery antiforgery) =>
{
    if (!await antiforgery.IsRequestValidAsync(http))
        return Results.BadRequest();

    await http.SignInAsync(scheme, new ClaimsPrincipal(new ClaimsIdentity(
        [new(ClaimTypes.NameIdentifier, DemoCustomer.Id), new(ClaimTypes.Name, "Alex Morgan")], scheme)));
    return Results.LocalRedirect("~/account");
});
app.MapGet("/demo/invoice", (HttpContext http) => http.User.FindFirstValue(ClaimTypes.NameIdentifier) == DemoCustomer.Id
    ? Results.Text("FW-2026-0124\nFieldwork Studio · 24.00 USD\nPaid\nDemonstration invoice")
    : Results.Forbid()).RequireAuthorization();
app.Run();
