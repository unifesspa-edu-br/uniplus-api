namespace Unifesspa.UniPlus.Selecao.Application.Commands.Recursos;

/// <summary>Como a rotina procura os recursos que ficaram sem julgamento.</summary>
public sealed class RepublicacaoDosRecursosSemJulgamentoOptions
{
    public const string SectionName = "Selecao:RepublicacaoDosRecursosSemJulgamento";

    public static readonly TimeSpan IntervaloMinimo = TimeSpan.FromMinutes(1);

    public TimeSpan Intervalo { get; set; } = TimeSpan.FromHours(1);

    /// <summary>Quanto o recurso espera pelo julgamento aberto ao recebê-lo antes de ser enviado de novo.</summary>
    public TimeSpan IdadeMinima { get; set; } = TimeSpan.FromMinutes(15);

    /// <summary>
    /// Quantos recursos, no máximo, uma execução envia. É folgado de propósito: a procura começa sempre pelos mais antigos, e um
    /// grupo que falhasse sempre e enchesse o limite deixaria os mais novos sem envio.
    /// </summary>
    public int Limite { get; set; } = 10_000;
}
