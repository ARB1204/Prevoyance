using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using PrevoyanceCH;
using PrevoyanceCH.Services;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

builder.Services.AddScoped(sp => new HttpClient { BaseAddress = new Uri(builder.HostEnvironment.BaseAddress) });
builder.Services.AddSingleton<SwissTaxCatalog>();
builder.Services.AddSingleton<PensionFundCatalog>();
builder.Services.AddSingleton<SwissTaxCalculator>();
builder.Services.AddSingleton<RetirementSimulationEngine>();
builder.Services.AddScoped<AppStateService>();

await builder.Build().RunAsync();
