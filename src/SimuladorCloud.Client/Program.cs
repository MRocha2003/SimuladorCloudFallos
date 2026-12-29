using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Blazored.LocalStorage;
using SimuladorCloud.Client.Services;
using Microsoft.AspNetCore.Components.Web;
using SimuladorCloud.Client;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

// ── Registrar servicios del simulador ─────────────────────────────────────────

// Persistencia en localStorage (RNF-03, RNF-09)
builder.Services.AddBlazoredLocalStorage();
builder.Services.AddScoped<IKeyValueStore, LocalStorageKeyValueStore>();

// Servicio principal de gestión del grafo G=(V,E) (RF-01, RF-02, RF-03)
builder.Services.AddSingleton<GraphService>();

// Motor de simulación de cascadas por BFS inverso (RF-04, RF-05, RF-12)
builder.Services.AddSingleton<CascadeSimulationService>();

// Detección de SPOFs mediante algoritmo de Tarjan (RF-06) — IT-4
builder.Services.AddSingleton<SpofDetectionService>();

// Rutas críticas (IT-4), reporte de impacto (IT-5) y alertas visuales (IT-6)
builder.Services.AddSingleton<CriticalPathService>();
builder.Services.AddSingleton<ReportService>();
builder.Services.AddSingleton<AlertService>();

// Validación funcional de los algoritmos sobre las topologías predefinidas (IT-7)
builder.Services.AddSingleton<AlgorithmValidationService>();

// Persistencia de topologías y resultados (RF-10, RF-11)
builder.Services.AddScoped<TopologyStorageService>();

await builder.Build().RunAsync();
