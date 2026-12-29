using SimuladorCloud.Client.Models;
using System.Diagnostics;

namespace SimuladorCloud.Client.Services;

/// <summary>
/// Servicio de simulación de fallos en cascada mediante un recorrido en
/// anchura (BFS) en sentido inverso a las dependencias.
/// Implementa RF-04, RF-05 y RF-12.
/// Opera íntegramente en WebAssembly — sin conexión a nubes reales.
/// Complejidad temporal: O(V+E).
/// HU-05: Inyección controlada de fallos.
/// HU-06: Propagación de fallos en cascada por BFS inverso.
/// </summary>
public class CascadeSimulationService
{
    private readonly GraphService _graphService;

    /// <summary>Crea el servicio.</summary>
    /// <param name="graphService">Servicio que contiene el grafo actual.</param>
    public CascadeSimulationService(GraphService graphService)
    {
        _graphService = graphService;
    }

    /// <summary>
    /// Ejecuta la simulación de fallo en cascada a partir de un nodo inicial.
    /// </summary>
    /// <param name="originVertexId">ID del nodo donde se inyecta el fallo.</param>
    /// <returns>Resultado de la simulación con nodos afectados y métricas.</returns>
    public SimulationResult SimulateCascade(string originVertexId) =>
        SimulateCascade(new[] { originVertexId });

    /// <summary>
    /// Ejecuta la simulación de fallos simultáneos en uno o varios nodos
    /// (HU-05, RF-04). Todos los orígenes se marcan como fallidos y la cascada
    /// se propaga desde ellos con un único recorrido en anchura (BFS) en
    /// sentido inverso a las dependencias, por lo que la complejidad sigue
    /// siendo O(V+E). Los nodos de origen no se cuentan como afectados.
    /// </summary>
    /// <param name="originVertexIds">IDs de los nodos donde se inyectan los fallos.</param>
    /// <returns>Resultado de la simulación con nodos afectados y métricas.</returns>
    public SimulationResult SimulateCascade(IEnumerable<string> originVertexIds)
    {
        var graph   = _graphService.Graph;
        var origins = originVertexIds.Distinct()
                                     .Select(id => graph.GetVertex(id))
                                     .Where(v => v is not null)
                                     .Cast<Vertex>()
                                     .ToList();

        if (origins.Count == 0)
        {
            var missing = originVertexIds.FirstOrDefault() ?? string.Empty;
            return new SimulationResult { FailureOrigin = missing, FailureOrigins = new List<string> { missing } };
        }

        var stopwatch = Stopwatch.StartNew();

        // Reiniciar estado de simulación anterior
        graph.ResetSimulation();

        // Marcar los nodos iniciales como fallidos (HU-05)
        var queue = new Queue<string>();
        foreach (var origin in origins)
        {
            origin.Status = NodeStatus.Failed;
            graph.FailedNodes.Add(origin.Id);
            queue.Enqueue(origin.Id);
        }

        // BFS para propagar el fallo en cascada (HU-06)
        var affected = new List<string>();
        while (queue.Count > 0)
        {
            var currentId = queue.Dequeue();

            // Propagar hacia todos los nodos que dependen del nodo actual.
            // Una arista e(u,v) significa que u depende de v: si v falla,
            // el fallo se propaga a u (origen de las aristas entrantes de v).
            foreach (var edge in graph.GetIncomingEdges(currentId).ToList())
            {
                var dependent = graph.GetVertex(edge.SourceId);
                if (dependent is null || dependent.Status == NodeStatus.Failed)
                    continue;

                // Marcar arista como parte de la cascada
                edge.IsCascadePath = true;

                // Marcar nodo dependiente como fallido
                dependent.Status = NodeStatus.Failed;
                affected.Add(dependent.Id);
                graph.FailedNodes.Add(dependent.Id);

                queue.Enqueue(dependent.Id);
            }
        }

        stopwatch.Stop();

        int    totalNodes      = graph.NodeCount;
        double affectedPercent = totalNodes > 0
            ? (affected.Count / (double)totalNodes) * 100.0
            : 0.0;

        return new SimulationResult
        {
            Type            = SimulationType.CascadeFailure,
            FailureOrigin   = origins[0].Id,
            FailureOrigins  = origins.Select(o => o.Id).ToList(),
            AffectedNodes   = affected,
            AffectedPercent = affectedPercent,
            ExecutionTimeMs = stopwatch.Elapsed.TotalMilliseconds
        };
    }

    /// <summary>
    /// Calcula los nodos que fallarían en cascada sin modificar el estado
    /// del grafo (útil para estimar el impacto de un nodo).
    /// </summary>
    public HashSet<string> ComputeAffected(string originVertexId) =>
        _graphService.Graph.GetTransitiveDependents(originVertexId);

    /// <summary>
    /// Inyecta un fallo en un nodo sin propagar la cascada.
    /// Útil para marcar múltiples nodos fallidos antes de iniciar la simulación.
    /// HU-05 — Criterio de aceptación 2.
    /// </summary>
    public void InjectFault(string vertexId)
    {
        var vertex = _graphService.Graph.GetVertex(vertexId);
        if (vertex is null) return;
        vertex.Status = NodeStatus.Failed;
        _graphService.Graph.FailedNodes.Add(vertexId);
    }
}
