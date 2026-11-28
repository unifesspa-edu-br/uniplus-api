namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Fatos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O período de inscrição resolvido, antes de entrar nos dados do edital.</summary>
internal readonly record struct PeriodoDeInscricaoResolvido(DateTimeOffset Inicio, DateTimeOffset Fim);

/// <summary>
/// Resolve o período de inscrição do Edital a partir de uma fonte única (issue #1350):
/// a janela da fase do cronograma que coleta inscrição, quando o certame coleta; o que o
/// operador informou, quando não coleta.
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
    /// O período resolvido ou as recusas dele, ou nulo quando a fase que ancora o período está sem janela: não há período a
    /// resolver, e a conferência da configuração recusa a fase.
    /// </returns>
    internal static Result<PeriodoDeInscricaoResolvido>? Resolver(
        ProcessoSeletivo processo,
        DateTimeOffset? periodoInscricaoInicioInformado,
        DateTimeOffset? periodoInscricaoFimInformado)
    {
        ArgumentNullException.ThrowIfNull(processo);
        FaseCronograma? ancora = ReferenciaTemporalDosFatos.FaseQueAncoraOPeriodoDeInscricao(processo.Declaracao());

        return ancora is null
            ? SemFaseDeColeta(periodoInscricaoInicioInformado, periodoInscricaoFimInformado)
            : DaJanelaDaFase(ancora, periodoInscricaoInicioInformado, periodoInscricaoFimInformado);
    }

    // Sem fase de coleta não há divergência possível, e o período continua sendo o que o ato declara: é o caso do certame
    // cujos candidatos vêm de importação externa. Cada extremo ausente ou zerado é recusado no próprio campo; a ordem entre
    // os dois só se confere com os dois válidos.
    private static Result<PeriodoDeInscricaoResolvido> SemFaseDeColeta(DateTimeOffset? inicio, DateTimeOffset? fim)
    {
        FieldError[] recusasDosExtremos = [.. RecusaDoExtremo(CampoDoInicio, inicio), .. RecusaDoExtremo(CampoDoFim, fim)];

        return recusasDosExtremos.Length > 0
            ? Result<PeriodoDeInscricaoResolvido>.ValidationFailure(recusasDosExtremos)
            : Conferido(inicio!.Value, fim!.Value, CampoDoFim);
    }

    // O par (valor, valor) isola a regra do extremo sozinho: só o instante zerado é recusado, pois a ordem não se mede com um extremo só.
    private static IEnumerable<FieldError> RecusaDoExtremo(string campo, DateTimeOffset? valor)
    {
        DomainError? recusa = valor is { } instante ? DadosEdital.RecusaDoPeriodo(instante, instante) : Ausente;

        return recusa is null ? [] : [new FieldError(campo, recusa)];
    }

    private static Result<PeriodoDeInscricaoResolvido>? DaJanelaDaFase(FaseCronograma ancora, DateTimeOffset? inicio, DateTimeOffset? fim)
    {
        FieldError[] informados = [.. NaoInformavel(ancora, CampoDoInicio, inicio), .. NaoInformavel(ancora, CampoDoFim, fim)];
        if (informados.Length > 0)
        {
            return Result<PeriodoDeInscricaoResolvido>.ValidationFailure(informados);
        }

        return ancora is { Inicio: { } inicioDaFase, Fim: { } fimDaFase }
            ? Conferido(inicioDaFase, fimDaFase, campo: null)
            : null;
    }

    private static IEnumerable<FieldError> NaoInformavel(FaseCronograma ancora, string campo, DateTimeOffset? informado) =>
        informado is null
            ? []
            :
            [
                new FieldError(campo, new DomainError(
                    "ProcessoSeletivo.PeriodoInscricaoNaoInformavel",
                    $"O período de inscrição vem da janela da fase {ancora.Citacao} do cronograma e não pode ser informado na publicação.")),
            ];

    private static Result<PeriodoDeInscricaoResolvido> Conferido(DateTimeOffset inicio, DateTimeOffset fim, string? campo) =>
        DadosEdital.RecusaDoPeriodo(inicio, fim) is { } recusa
            ? Result<PeriodoDeInscricaoResolvido>.ValidationFailure([new FieldError(campo, recusa)])
            : Result<PeriodoDeInscricaoResolvido>.Success(new PeriodoDeInscricaoResolvido(inicio, fim));
}
