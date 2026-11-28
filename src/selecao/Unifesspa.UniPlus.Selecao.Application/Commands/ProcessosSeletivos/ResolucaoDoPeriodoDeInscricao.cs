namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Fatos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O período de inscrição resolvido, antes de entrar nos dados do edital.</summary>
internal readonly record struct PeriodoDeInscricaoResolvido(DateTimeOffset Inicio, DateTimeOffset Fim);

/// <summary>
/// Resolve o período de inscrição do Edital a partir de uma fonte única: o período da fase do cronograma que coleta inscrição,
/// quando o processo coleta; o que o operador informou, quando não coleta.
/// </summary>
/// <remarks>
/// A distinção entre "o operador informou" e "o sistema projetou" mora aqui, e não no
/// <see cref="DadosEdital"/>: o value object recebe o período já resolvido e não teria como
/// saber de onde ele veio. É por isso que o command traz o par anulável. As recusas do período vindo do pedido apontam o
/// campo do pedido; as do período vindo da fase do cronograma não apontam campo, porque o pedido não o informa.
/// </remarks>
internal static class ResolucaoDoPeriodoDeInscricao
{
    internal const string CampoDoInicio = "periodoInscricaoInicio";
    internal const string CampoDoFim = "periodoInscricaoFim";

    private static DomainError Ausente { get; } = new(
        "ProcessoSeletivo.PeriodoInscricaoObrigatorioSemFaseDeColeta",
        "O processo não tem fase do cronograma que colete inscrição, então o período de inscrição precisa ser informado na publicação.");

    /// <returns>
    /// O período resolvido, quando há um válido, e as recusas. Com a fase que define o período sem início ou sem fim, o período
    /// fica nulo sem recusa da fase: a conferência da configuração já recusa a fase.
    /// </returns>
    internal static PeriodoDeInscricaoConferido Resolver(
        ProcessoSeletivo processo,
        DateTimeOffset? periodoInscricaoInicioInformado,
        DateTimeOffset? periodoInscricaoFimInformado)
    {
        ArgumentNullException.ThrowIfNull(processo);
        FaseCronograma? faseDeColeta = ReferenciaTemporalDosFatos.FaseQueAncoraOPeriodoDeInscricao(processo.Declaracao());

        return faseDeColeta is null
            ? SemFaseDeColeta(periodoInscricaoInicioInformado, periodoInscricaoFimInformado)
            : DoPeriodoDaFase(faseDeColeta, periodoInscricaoInicioInformado, periodoInscricaoFimInformado);
    }

    // Sem fase de coleta não há divergência possível, e o período continua sendo o que o ato declara: é o caso do processo
    // cujos candidatos vêm de importação externa. Cada extremo ausente ou zerado é recusado no próprio campo; a ordem entre
    // os dois só se confere com os dois válidos.
    private static PeriodoDeInscricaoConferido SemFaseDeColeta(DateTimeOffset? inicio, DateTimeOffset? fim)
    {
        FieldError[] recusasDosExtremos = [.. RecusaDoExtremo(CampoDoInicio, inicio), .. RecusaDoExtremo(CampoDoFim, fim)];

        return recusasDosExtremos.Length > 0
            ? new PeriodoDeInscricaoConferido(null, recusasDosExtremos)
            : Conferido(inicio!.Value, fim!.Value, CampoDoFim, recusasAnteriores: []);
    }

    // O par (valor, valor) isola a regra do extremo sozinho: só o instante zerado é recusado, pois a ordem não se mede com um extremo só.
    private static IEnumerable<FieldError> RecusaDoExtremo(string campo, DateTimeOffset? valor)
    {
        DomainError? recusa = valor is { } instante ? DadosEdital.RecusaDoPeriodo(instante, instante) : Ausente;

        return recusa is null ? [] : [new FieldError(campo, recusa)];
    }

    // O início e o fim informados indevidamente não mudam o período da fase, que se confere sempre: a conformidade legal depende
    // só dele, e a recusa do informado não deve escondê-la.
    private static PeriodoDeInscricaoConferido DoPeriodoDaFase(FaseCronograma fase, DateTimeOffset? inicio, DateTimeOffset? fim)
    {
        FieldError[] informados = [.. NaoInformavel(fase, CampoDoInicio, inicio), .. NaoInformavel(fase, CampoDoFim, fim)];

        return fase is { Inicio: { } inicioDaFase, Fim: { } fimDaFase }
            ? Conferido(inicioDaFase, fimDaFase, campo: null, informados)
            : new PeriodoDeInscricaoConferido(null, informados);
    }

    private static IEnumerable<FieldError> NaoInformavel(FaseCronograma fase, string campo, DateTimeOffset? informado) =>
        informado is null
            ? []
            :
            [
                new FieldError(campo, new DomainError(
                    "ProcessoSeletivo.PeriodoInscricaoNaoInformavel",
                    $"O período de inscrição vem da janela da fase {fase.Citacao} do cronograma e não pode ser informado na publicação.")),
            ];

    private static PeriodoDeInscricaoConferido Conferido(
        DateTimeOffset inicio, DateTimeOffset fim, string? campo, IReadOnlyList<FieldError> recusasAnteriores) =>
        DadosEdital.RecusaDoPeriodo(inicio, fim) is { } recusa
            ? new PeriodoDeInscricaoConferido(null, [.. recusasAnteriores, new FieldError(campo, recusa)])
            : new PeriodoDeInscricaoConferido(new PeriodoDeInscricaoResolvido(inicio, fim), recusasAnteriores);
}
