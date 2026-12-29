using SimuladorCloud.Client.Models;
using SimuladorCloud.Client.Services;
using SimuladorCloud.Tests.Helpers;

namespace SimuladorCloud.Tests.Integration;

/// <summary>
/// Pruebas de integración de la persistencia (IT-2, HU-04): GraphService +
/// TopologyStorageService + serialización JSON sobre un almacén clave–valor
/// en memoria que sustituye al localStorage del navegador.
/// </summary>
public class TopologyStorageServiceTests
{
    private readonly InMemoryKeyValueStore _store = new();
    private readonly TopologyStorageService _storage;

    public TopologyStorageServiceTests()
    {
        _storage = new TopologyStorageService(_store);
    }

    [Fact]
    public async Task ListaVacia_CuandoNoHayNadaGuardado()
    {
        Assert.Empty(await _storage.GetTopologyListAsync());
    }

    [Fact]
    public async Task GuardarYCargar_ConservaNodosAristasYPosiciones()
    {
        var graph = new GraphService();
        graph.LoadPredefinedTopology(0);
        graph.Graph.Name = "Prod-v1";
        var gateway = TestGraphs.ByName(graph, "API Gateway");
        graph.UpdateVertexPosition(gateway.Id, 333, 222);

        await _storage.SaveTopologyAsync(graph.Graph);
        var cargada = await _storage.LoadTopologyAsync(graph.Graph.TopologyId);

        Assert.NotNull(cargada);
        Assert.Equal("Prod-v1", cargada!.Name);
        Assert.Equal(8, cargada.NodeCount);
        Assert.Equal(10, cargada.EdgeCount);
        var gw = cargada.Vertices.Single(v => v.Name == "API Gateway");
        Assert.Equal(333, gw.PositionX);
        Assert.Equal(222, gw.PositionY);
        Assert.Equal(NodeType.API, gw.NodeType);
    }

    [Fact]
    public async Task ElContenidoSeGuardaComoJsonDeLista()
    {
        var graph = new GraphService();
        graph.AddVertex("A", NodeType.Service);

        await _storage.SaveTopologyAsync(graph.Graph);

        var raw = _store.Data["simulador_topologies"];
        Assert.StartsWith("[", raw);   // JSON de una lista, no un texto doblemente serializado
    }

    [Fact]
    public async Task GuardarDosVeces_ReemplazaLaMismaTopologia()
    {
        var graph = new GraphService();
        graph.AddVertex("A", NodeType.Service);
        await _storage.SaveTopologyAsync(graph.Graph);

        graph.AddVertex("B", NodeType.Service);
        await _storage.SaveTopologyAsync(graph.Graph);

        var lista = await _storage.GetTopologyListAsync();
        Assert.Single(lista);
        Assert.Equal(2, lista[0].NodeCount);
    }

    [Fact]
    public async Task VariasTopologias_SeListanTodas()
    {
        var g1 = new GraphModel { Name = "Uno" };
        var g2 = new GraphModel { Name = "Dos" };

        await _storage.SaveTopologyAsync(g1);
        await _storage.SaveTopologyAsync(g2);

        var nombres = (await _storage.GetTopologyListAsync()).Select(t => t.Name).OrderBy(n => n);
        Assert.Equal(new[] { "Dos", "Uno" }, nombres);
    }

    [Fact]
    public async Task Eliminar_QuitaSoloLaTopologiaIndicada()
    {
        var g1 = new GraphModel { Name = "Uno" };
        var g2 = new GraphModel { Name = "Dos" };
        await _storage.SaveTopologyAsync(g1);
        await _storage.SaveTopologyAsync(g2);

        Assert.True(await _storage.DeleteTopologyAsync(g1.TopologyId));
        Assert.False(await _storage.DeleteTopologyAsync("no-existe"));

        var lista = await _storage.GetTopologyListAsync();
        Assert.Equal("Dos", Assert.Single(lista).Name);
    }

    [Fact]
    public async Task CargarTopologiaGuardada_EnGraphService_PermiteSimular()
    {
        var original = new GraphService();
        original.LoadPredefinedTopology(0);
        await _storage.SaveTopologyAsync(original.Graph);

        var nuevaSesion = new GraphService();
        nuevaSesion.LoadGraph((await _storage.LoadTopologyAsync(original.Graph.TopologyId))!);
        var db = TestGraphs.ByName(nuevaSesion, "Product DB");
        var result = new CascadeSimulationService(nuevaSesion).SimulateCascade(db.Id);

        Assert.Equal(5, result.AffectedCount);
    }

    [Fact]
    public async Task JsonCorrupto_DevuelveListaVacia()
    {
        _store.Data["simulador_topologies"] = "{esto no es json";

        Assert.Empty(await _storage.GetTopologyListAsync());
    }

    [Fact]
    public async Task Resultados_SeConservanLosUltimos50()
    {
        for (int i = 0; i < 55; i++)
            await _storage.SaveResultAsync(new SimulationResult { Timestamp = DateTime.UtcNow.AddMinutes(i) });

        Assert.Equal(50, (await _storage.GetResultListAsync()).Count);

        await _storage.ClearResultsAsync();
        Assert.Empty(await _storage.GetResultListAsync());
    }

    // ── HU-04: exportación e importación JSON ───────────────────────────────

    [Fact]
    public void ExportarEImportar_ConservaNodosAristasYPosiciones()
    {
        var graph = new GraphService();
        graph.LoadPredefinedTopology(1);
        new CascadeSimulationService(graph).SimulateCascade(TestGraphs.ByName(graph, "Product DB").Id);

        var json      = _storage.ExportTopologyJson(graph.Graph);
        var importada = _storage.ImportTopologyJson(json);

        Assert.Equal(20, importada.NodeCount);
        Assert.Equal(28, importada.EdgeCount);
        Assert.NotEqual(graph.Graph.TopologyId, importada.TopologyId);   // no sobrescribe la original
        Assert.All(importada.Vertices, v => Assert.Equal(NodeStatus.Operative, v.Status));
        var original = TestGraphs.ByName(graph, "API Gateway");
        var copia    = importada.Vertices.Single(v => v.Name == "API Gateway");
        Assert.Equal(original.PositionX, copia.PositionX);
        Assert.Equal(original.PositionY, copia.PositionY);
    }

    [Theory]
    [InlineData("{esto no es json")]
    [InlineData("{\"Vertices\": []}")]
    [InlineData("{\"Vertices\": [{\"Id\":\"a\"},{\"Id\":\"a\"}]}")]
    [InlineData("{\"Vertices\": [{\"Id\":\"a\"}], \"Edges\": [{\"SourceId\":\"a\",\"TargetId\":\"x\"}]}")]
    public void Importar_ContenidoInvalido_LanzaInvalidDataException(string json)
    {
        Assert.Throws<InvalidDataException>(() => _storage.ImportTopologyJson(json));
    }

    [Fact]
    public void Importar_DescartaAutoBuclesYDuplicados()
    {
        const string json = "{\"Name\":\"T\",\"Vertices\":[{\"Id\":\"a\",\"Name\":\"A\"},{\"Id\":\"b\",\"Name\":\"B\"}]," +
                            "\"Edges\":[{\"SourceId\":\"a\",\"TargetId\":\"b\"},{\"SourceId\":\"a\",\"TargetId\":\"b\"},{\"SourceId\":\"a\",\"TargetId\":\"a\"}]}";

        var graph = _storage.ImportTopologyJson(json);

        var edge = Assert.Single(graph.Edges);
        Assert.Equal(("a", "b"), (edge.SourceId, edge.TargetId));
    }

    // ── RF-10: historial de resultados entre sesiones ───────────────────────

    [Fact]
    public async Task Historial_SeRecuperaEnUnaNuevaSesionDelMasRecienteAlMasAntiguo()
    {
        await _storage.SaveResultAsync(new SimulationResult { TopologyName = "Antigua", Timestamp = DateTime.UtcNow.AddMinutes(-5) });
        await _storage.SaveResultAsync(new SimulationResult { TopologyName = "Reciente", Timestamp = DateTime.UtcNow, OriginNames = { "Product DB" } });

        // Una nueva instancia del servicio sobre el mismo almacén simula reabrir el navegador.
        var historial = await new TopologyStorageService(_store).GetResultListAsync();

        Assert.Equal(new[] { "Reciente", "Antigua" }, historial.Select(r => r.TopologyName));
        Assert.Equal(new[] { "Product DB" }, historial[0].OriginNames);
    }
}
