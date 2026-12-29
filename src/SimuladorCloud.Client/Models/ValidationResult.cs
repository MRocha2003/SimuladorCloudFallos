namespace SimuladorCloud.Client.Models;

/// <summary>
/// Resultado de la validación funcional de los algoritmos sobre una
/// topología predefinida (IT-7 · HU-13; IT-8 · HU-15 para los tiempos).
/// </summary>
public class ValidationResult
{
    /// <summary>Nombre de la topología validada.</summary>
    public string TopologyName { get; set; } = string.Empty;

    /// <summary>Número de nodos de la topología.</summary>
    public int NodeCount { get; set; }

    /// <summary>Número de aristas de la topología.</summary>
    public int EdgeCount { get; set; }

    /// <summary>Número de SPOF esperados según los valores de referencia.</summary>
    public int ExpectedSpofCount { get; set; }

    /// <summary>Número de SPOF detectados por el algoritmo de Tarjan.</summary>
    public int DetectedSpofCount { get; set; }

    /// <summary>SPOF esperados que el algoritmo no detectó.</summary>
    public List<string> MissingSpofs { get; set; } = new();

    /// <summary>SPOF detectados que no estaban en los valores de referencia.</summary>
    public List<string> UnexpectedSpofs { get; set; } = new();

    /// <summary>Indica si los SPOF coinciden exactamente con los valores de referencia.</summary>
    public bool SpofsMatch => MissingSpofs.Count == 0 && UnexpectedSpofs.Count == 0;

    /// <summary>Comprobaciones de la propagación en cascada.</summary>
    public List<CascadeCheck> CascadeChecks { get; set; } = new();

    /// <summary>Indica si todas las cascadas alcanzaron exactamente el conjunto de nodos esperado.</summary>
    public bool CascadeMatch => CascadeChecks.All(c => c.Passed);

    /// <summary>Indica si ejecuciones sucesivas produjeron resultados idénticos.</summary>
    public bool Reproducible { get; set; }

    /// <summary>Mediana del tiempo de la propagación en cascada, en milisegundos.</summary>
    public double CascadeMs { get; set; }

    /// <summary>Mediana del tiempo de detección de SPOF y su impacto, en milisegundos.</summary>
    public double SpofMs { get; set; }

    /// <summary>Mediana del tiempo de identificación de rutas críticas, en milisegundos.</summary>
    public double CriticalPathMs { get; set; }

    /// <summary>Indica si todas las operaciones se mantienen bajo el límite de tiempo.</summary>
    public bool WithinTimeLimit { get; set; }

    /// <summary>Indica si la topología superó todas las comprobaciones.</summary>
    public bool Passed => SpofsMatch && CascadeMatch && Reproducible && WithinTimeLimit;
}

/// <summary>
/// Comprobación de una cascada contra los valores de referencia: compara el
/// conjunto exacto de nodos afectados, no solo su número.
/// </summary>
public class CascadeCheck
{
    /// <summary>Nombre del nodo de origen del fallo.</summary>
    public string Origin { get; set; } = string.Empty;

    /// <summary>Nombres de los nodos afectados según los valores de referencia.</summary>
    public List<string> ExpectedNodes { get; set; } = new();

    /// <summary>Nombres de los nodos afectados obtenidos por el simulador.</summary>
    public List<string> ActualNodes { get; set; } = new();

    /// <summary>Número de nodos afectados esperado.</summary>
    public int ExpectedAffected => ExpectedNodes.Count;

    /// <summary>Número de nodos afectados obtenido.</summary>
    public int ActualAffected => ActualNodes.Count;

    /// <summary>Nodos esperados que el simulador no marcó como afectados.</summary>
    public List<string> MissingNodes => ExpectedNodes.Except(ActualNodes).OrderBy(n => n, StringComparer.Ordinal).ToList();

    /// <summary>Nodos marcados como afectados que no estaban en los valores de referencia.</summary>
    public List<string> UnexpectedNodes => ActualNodes.Except(ExpectedNodes).OrderBy(n => n, StringComparer.Ordinal).ToList();

    /// <summary>Indica si el conjunto de nodos afectados coincide exactamente con el esperado.</summary>
    public bool Passed => MissingNodes.Count == 0 && UnexpectedNodes.Count == 0;
}
