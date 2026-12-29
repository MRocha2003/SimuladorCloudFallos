using System.Diagnostics;
using SimuladorCloud.Client.Models;

namespace SimuladorCloud.Client.Services;

/// <summary>
/// Validación funcional de los algoritmos (BFS, Tarjan y rutas críticas)
/// sobre las cuatro topologías predefinidas, contra valores de referencia
/// calculados con una implementación independiente en NetworkX: el conjunto
/// exacto de SPOF y el conjunto exacto de nodos afectados por cada cascada.
/// Trabaja sobre copias propias de las topologías: no modifica el grafo que
/// el usuario tiene abierto en el simulador.
/// IT-7 · HU-13 (PT-26 a PT-29) e IT-8 · HU-15 (PT-30 y PT-34).
/// </summary>
public class AlgorithmValidationService
{
    /// <summary>Límite de tiempo de respuesta por operación, en milisegundos (HU-15).</summary>
    public const double TimeLimitMs = 120.0;

    /// <summary>Número de ejecuciones usadas para comprobar la reproducibilidad.</summary>
    public const int ReproducibilityRuns = 3;

    /// <summary>Número de mediciones de las que se toma la mediana del tiempo.</summary>
    public const int TimingRuns = 5;

    /// <summary>
    /// Valores de referencia de un escenario: SPOF esperados y, por cada origen
    /// de fallo, el conjunto exacto de nodos que deben fallar en cascada.
    /// Se obtuvieron con un programa independiente en NetworkX
    /// (docs/oraculo/oraculo_networkx.py), que calcula los puntos de
    /// articulación del grafo no dirigido y los ancestros de cada origen.
    /// </summary>
    private sealed record Reference(int Scenario, string[] Spofs, (string Origin, string[] Affected)[] Cascades);

    private static readonly Reference[] References =
    {
        new(0, new[] { "Cache Service" },
            new (string, string[])[]
            {
                ("Product DB", new[] { "API Gateway", "Auth Service", "Cache Service", "Load Balancer", "Product Service" }),
                ("Load Balancer", new[] { "API Gateway", "Auth Service", "Product Service" }),
                ("API Gateway", Array.Empty<string>())
            }),
        new(1, new[] { "Load Balancer B", "Order Service", "Payment Service" },
            new (string, string[])[]
            {
                ("Cache Redis", new[] { "API Gateway", "Auth Service", "Load Balancer A", "Load Balancer B", "Product Service", "User Service" }),
                ("Monitoring", new[] { "API Gateway", "Load Balancer A", "Load Balancer B", "Log Service", "Product Service", "Search Service" }),
                ("Product DB", new[] { "API Gateway", "Load Balancer A", "Load Balancer B", "Product Service", "Search Service" })
            }),
        new(2, new[]
            {
                "Analytics Service", "Auth Service", "Cart Service", "Email Queue", "Inventory Service",
                "Log Service", "Notification Service", "Order Service", "Payment Service", "Product Service",
                "Promotion Service", "Review Service", "Shipping Service", "User Service"
            },
            new (string, string[])[]
            {
                ("Product DB", new[] { "API Gateway", "Cart Service", "Catalog Service", "Load Balancer Norte", "Load Balancer Sur", "Order Service", "Product Service", "Wishlist Service" }),
                ("Session Cache", new[] { "API Gateway", "Auth Service", "Cart Service", "Load Balancer Norte", "Load Balancer Sur", "Order Service", "Review Service", "User Service", "Wishlist Service" }),
                ("Event Bus", new[] { "API Gateway", "Analytics Service", "Load Balancer Norte", "Load Balancer Sur", "Order Queue", "Order Service", "Recommendation Service" })
            }),
        new(3, RegionalSpofs().Concat(new[] { "Global API Gateway", "Global DNS", "Global Monitoring" }).ToArray(),
            new (string, string[])[]
            {
                ("Identity Provider", new[] { "Account Service (R1)", "Account Service (R2)", "Account Service (R3)", "Auth Service (R1)", "Auth Service (R2)", "Auth Service (R3)", "Global API Gateway", "Global DNS", "Load Balancer (R1)", "Load Balancer (R2)", "Load Balancer (R3)" }),
                ("Disaster Recovery Storage", new[] { "Global API Gateway", "Global Billing DB", "Global Billing Service", "Global DNS", "Load Balancer (R1)", "Load Balancer (R2)", "Load Balancer (R3)", "Order DB (R1)", "Order DB (R2)", "Order DB (R3)", "Order Service (R1)", "Order Service (R2)", "Order Service (R3)", "Payment Service (R1)", "Payment Service (R2)", "Payment Service (R3)", "Report Service (R1)", "Report Service (R2)", "Report Service (R3)" }),
                ("Global Billing DB", new[] { "Global API Gateway", "Global Billing Service", "Global DNS", "Load Balancer (R1)", "Load Balancer (R2)", "Load Balancer (R3)", "Order Service (R1)", "Order Service (R2)", "Order Service (R3)", "Payment Service (R1)", "Payment Service (R2)", "Payment Service (R3)" })
            }),
    };

    private static IEnumerable<string> RegionalSpofs()
    {
        var services = new[] { "Account", "Audit", "Auth", "Catalog", "Inventory", "Payment", "Report", "Search", "Shipping" };
        foreach (var r in new[] { "R1", "R2", "R3" })
        {
            foreach (var s in services) yield return $"{s} Service ({r})";
            yield return $"Load Balancer ({r})";
        }
    }

    /// <summary>Indica si el código se está ejecutando en WebAssembly dentro del navegador.</summary>
    public static bool RunningInBrowser => OperatingSystem.IsBrowser();

    /// <summary>Valida los cuatro escenarios predefinidos.</summary>
    public List<ValidationResult> RunAll() => References.Select(r => Validate(r)).ToList();

    /// <summary>Valida un escenario predefinido (0 = pequeño … 3 = complejo).</summary>
    public ValidationResult Run(int scenario) => Validate(References.Single(r => r.Scenario == scenario));

    private static ValidationResult Validate(Reference reference)
    {
        var graph = new GraphService();
        graph.LoadPredefinedTopology(reference.Scenario);
        var cascade = new CascadeSimulationService(graph);
        var spof    = new SpofDetectionService(graph);
        var paths   = new CriticalPathService(graph);
        string IdOf(string name) => graph.Graph.Vertices.Single(v => v.Name == name).Id;

        var result = new ValidationResult
        {
            TopologyName = graph.Graph.Name,
            NodeCount    = graph.Graph.NodeCount,
            EdgeCount    = graph.Graph.EdgeCount,
            ExpectedSpofCount = reference.Spofs.Length
        };

        // PT-26 a PT-28: SPOF frente a los valores de referencia
        var detected = spof.DetectSpofs().Select(v => v.Name).ToHashSet();
        result.DetectedSpofCount = detected.Count;
        result.MissingSpofs      = reference.Spofs.Where(s => !detected.Contains(s)).OrderBy(s => s).ToList();
        result.UnexpectedSpofs   = detected.Where(s => !reference.Spofs.Contains(s)).OrderBy(s => s).ToList();

        // HU-13 · criterio 3: la propagación alcanza exactamente los nodos esperados
        string NameOf(string id) => graph.Graph.GetVertex(id)!.Name;
        foreach (var (origin, affected) in reference.Cascades)
        {
            result.CascadeChecks.Add(new CascadeCheck
            {
                Origin        = origin,
                ExpectedNodes = affected.OrderBy(n => n, StringComparer.Ordinal).ToList(),
                ActualNodes   = cascade.SimulateCascade(IdOf(origin)).AffectedNodes
                                       .Select(NameOf).OrderBy(n => n, StringComparer.Ordinal).ToList()
            });
        }

        // PT-29: reproducibilidad de la cascada y de la detección de SPOF
        var mainOrigin = IdOf(reference.Cascades.OrderByDescending(c => c.Affected.Length).First().Origin);
        var cascadeRuns = Enumerable.Range(0, ReproducibilityRuns)
            .Select(_ => string.Join(",", cascade.SimulateCascade(mainOrigin).AffectedNodes.OrderBy(x => x)));
        var spofRuns = Enumerable.Range(0, ReproducibilityRuns)
            .Select(_ => string.Join(",", spof.DetectSpofs().Select(v => v.Id).OrderBy(x => x)));
        result.Reproducible = cascadeRuns.Distinct().Count() == 1 && spofRuns.Distinct().Count() == 1;

        // PT-30 y PT-34: tiempos (mediana de varias mediciones)
        result.CascadeMs      = Median(() => cascade.SimulateCascade(mainOrigin));
        result.SpofMs         = Median(() => { spof.DetectSpofs(); spof.AnalyzeAllImpacts(); });
        result.CriticalPathMs = Median(() => paths.FindCriticalPaths());
        result.WithinTimeLimit = result.CascadeMs < TimeLimitMs && result.SpofMs < TimeLimitMs && result.CriticalPathMs < TimeLimitMs;

        graph.ResetSimulation();
        return result;
    }

    /// <summary>Mediana del tiempo de ejecución de una acción, tras una ejecución de calentamiento.</summary>
    private static double Median(Action action)
    {
        action();
        var times = new double[TimingRuns];
        for (int i = 0; i < TimingRuns; i++)
        {
            var sw = Stopwatch.StartNew();
            action();
            sw.Stop();
            times[i] = sw.Elapsed.TotalMilliseconds;
        }
        Array.Sort(times);
        return times[TimingRuns / 2];
    }
}
