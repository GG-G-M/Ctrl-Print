using CtrlPrint.App.Components;
using CtrlPrint.App.Services;
using CtrlPrint.Storage;

var builder = WebApplication.CreateBuilder(args);

var dataDirectory = Environment.GetEnvironmentVariable("CTRLPRINT_DATA")
    ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CtrlPrint");
Directory.CreateDirectory(dataDirectory);

var store = new CtrlPrintStore(Path.Combine(dataDirectory, "ctrlprint.db"));
store.Initialize();
builder.Services.AddSingleton(store);
builder.Services.AddSingleton(new AnalysisService(Path.Combine(dataDirectory, "uploads")));
builder.Services.AddScoped<ShopNotifier>();

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("ASPNETCORE_URLS"))
    && string.IsNullOrWhiteSpace(builder.Configuration["urls"]))
{
    builder.WebHost.UseUrls("http://127.0.0.1:5188");
}

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
}

app.UseStaticFiles();
app.UseAntiforgery();

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
