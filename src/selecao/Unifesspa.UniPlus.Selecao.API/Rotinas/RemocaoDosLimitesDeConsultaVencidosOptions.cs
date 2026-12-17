namespace Unifesspa.UniPlus.Selecao.API.Rotinas;

/// <summary>
/// Configuração da rotina que remove as contagens de consulta de conta com o período vencido (seção
/// <c>Selecao:RemocaoDosLimitesDeConsultaVencidos</c>). Opcional: sem a seção, vale o padrão. O intervalo só limita o
/// tamanho da tabela; a contagem vencida recomeça do zero na consulta seguinte, com ou sem a remoção.
/// </summary>
internal sealed class RemocaoDosLimitesDeConsultaVencidosOptions
{
    public const string SectionName = "Selecao:RemocaoDosLimitesDeConsultaVencidos";

    /// <summary>Menor intervalo aceito: abaixo dele a remoção vira carga constante sem ganho.</summary>
    public static readonly TimeSpan IntervaloMinimo = TimeSpan.FromMinutes(1);

    /// <summary>Maior intervalo aceito: um dia já deixa a sobra por tempo demais.</summary>
    public static readonly TimeSpan IntervaloMaximo = TimeSpan.FromDays(1);

    /// <summary>Intervalo entre as execuções.</summary>
    public TimeSpan Intervalo { get; set; } = TimeSpan.FromHours(1);
}
