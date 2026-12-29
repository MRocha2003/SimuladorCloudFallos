using Bunit;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;
using SimuladorCloud.Client.Models;
using SimuladorCloud.Client.Pages;
using SimuladorCloud.Client.Services;
using SimuladorCloud.Tests.Helpers;

namespace SimuladorCloud.Tests.Integration;

/// <summary>
/// Pruebas de integración de las páginas Historial, Topologías (importación
/// y exportación JSON), Acerca de y Validación, con bUnit y un almacén en
/// memoria en lugar del localStorage.
/// </summary>
public class AuxiliaryPagesTests : TestContext
{
    private readonly GraphService _graph = new();
    private readonly InMemoryKeyValueStore _store = new();
    private readonly TopologyStorageService _storage;

    public AuxiliaryPagesTests()
    {
        _storage = new TopologyStorageService(_store);
        Services.AddSingleton(_graph);
        Services.AddSingleton<IKeyValueStore>(_store);
        Services.AddSingleton(_storage);
        Services.AddSingleton<AlgorithmValidationService>();
        JSInterop.Mode = JSRuntimeMode.Loose;   // descarga de archivos e InputFile
    }

    // ── RF-10: historial de resultados ──────────────────────────────────────

    [Fact]
    public void Historial_SinResultados_MuestraMensajeVacio()
    {
        var cut = RenderComponent<History>();

        Assert.NotNull(cut.Find("#history-empty"));
    }

    [Fact]
    public async Task Historial_MuestraLosResultadosGuardados()
    {
        await _storage.SaveResultAsync(new SimulationResult
        {
            TopologyName  = "Topología Pequeña (8 nodos)",
            OriginNames   = { "Product DB" },
            AffectedNodes = { "1", "2", "3", "4", "5" },
            TotalNodes    = 8,
            AffectedPercent = 62.5
        });

        var cut = RenderComponent<History>();

        var row = Assert.Single(cut.FindAll(".history-row"));
        Assert.Contains("Topología Pequeña (8 nodos)", row.TextContent);
        Assert.Contains("Product DB", row.TextContent);
        Assert.Contains("5 de 8", row.TextContent);
    }

    [Fact]
    public async Task Historial_Borrar_EliminaLosResultados()
    {
        await _storage.SaveResultAsync(new SimulationResult { TopologyName = "T" });
        var cut = RenderComponent<History>();

        cut.Find("#btn-clear-history").Click();

        Assert.Empty(await _storage.GetResultListAsync());
        Assert.NotNull(cut.Find("#history-empty"));
    }

    // ── HU-04: exportación e importación JSON ───────────────────────────────

    [Fact]
    public async Task Exportar_DescargaLaTopologiaComoJson()
    {
        _graph.LoadPredefinedTopology(0);
        await _storage.SaveTopologyAsync(_graph.Graph);
        var cut = RenderComponent<Topologies>();

        cut.Find(".btn-export").Click();

        var call = JSInterop.VerifyInvoke("simuladorDownload");
        Assert.EndsWith(".json", (string)call.Arguments[0]!);
        Assert.Contains("Cache Service", (string)call.Arguments[1]!);
    }

    [Fact]
    public async Task Importar_ArchivoValido_GuardaUnaNuevaTopologia()
    {
        var origen = new GraphService();
        origen.LoadPredefinedTopology(1);
        var json = _storage.ExportTopologyJson(origen.Graph);
        var cut = RenderComponent<Topologies>();

        cut.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromText(json, "mediana.json"));
        cut.WaitForState(() => _store.Data.ContainsKey("simulador_topologies"));

        var guardadas = await _storage.GetTopologyListAsync();
        var importada = Assert.Single(guardadas);
        Assert.Equal(20, importada.NodeCount);
        Assert.Empty(cut.FindAll("#import-error"));
    }

    [Fact]
    public async Task Importar_ArchivoInvalido_MuestraElError()
    {
        var cut = RenderComponent<Topologies>();

        cut.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromText("{no es json", "malo.json"));

        cut.WaitForAssertion(() => Assert.Contains("JSON", cut.Find("#import-error").TextContent));
        Assert.Empty(await _storage.GetTopologyListAsync());
    }

    // ── Alcance del modelo (SPOF no dirigido y redundancia) ─────────────────

    [Fact]
    public void AcercaDe_ExplicaElAlcanceDelModelo()
    {
        var cut = RenderComponent<About>();

        var limits = cut.Find("#model-limits").TextContent;
        Assert.Contains("punto de articulación", limits);
        Assert.Contains("réplicas", limits);
        Assert.Contains("orden", limits);
    }

    // ── IT-7 · HU-13: detalle de los conjuntos de nodos de cada cascada ─────

    [Fact]
    public void Validacion_MuestraLosNodosEsperadosYObtenidos()
    {
        var cut = RenderComponent<Validation>();

        cut.Find("#btn-run-validation").Click();
        cut.WaitForAssertion(() => Assert.Equal(4, cut.FindAll(".validation-row").Count));

        var detail = cut.Find("#cascade-details").TextContent;
        Assert.Contains("Product DB", detail);
        Assert.Contains("Cache Service", detail);
        Assert.Equal(12, cut.FindAll(".cascade-detail-table tbody tr").Count);
        Assert.Contains("NetworkX", cut.Markup);
        Assert.Contains("Chrome, Edge y Brave", cut.Markup);
        Assert.DoesNotContain("Firefox", cut.Markup);
    }
}
