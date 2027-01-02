namespace Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>
/// A ordem das conferências de agendar, alterar e incluir. As que não dependem de dado recusado somam as recusas; o pedido que não
/// altera nada e o momento da sessão são conferidos junto às demais recusas da alteração.
/// </summary>
internal static class ConferenciaDaAgenda
{
    internal static IEnumerable<FieldError> DoAgendamento(SessaoPedida pedida, ConferenciaDosParticipantes participantes,
        RegrasDaChamada? regras, bool motivoInformado, DateTimeOffset agora) =>
    [
        .. participantes.Repetidas(),
        .. ConferenciaDosDadosDaSessao.DoPeriodo(pedida.Periodo, agora),
        .. DaFormaEDoLocal(pedida, regras),
        .. participantes.ForaDaChamada(),
        .. regras is null ? [] : ConferenciaDosDadosDaSessao.DoPrimeiroDia(pedida.Periodo, regras.PrimeiroDia, agora),
        .. regras is null ? [] : ConferenciaDosDadosDaSessao.DaBanca(regras.Banca, pedida.Periodo, "inicio", agora),
        .. DaQuantidadeDePessoas(regras?.Forma, participantes.PessoasDaSessao([]), SessaoDaBancaErrors.UmaPessoaPorVideoconferencia()),
        .. participantes.ComParticipacaoQueMudou(),
        .. participantes.Indisponiveis(destino: null, agora),
        .. ConferenciaDoMotivoDaRemarcacao.De(participantes.ParaRemarcar(destino: null), motivoInformado),
    ];

    /// <summary>
    /// Quando falta um extremo do período, não se sabe se há remarcação.
    /// </summary>
    internal static IEnumerable<FieldError> DaAlteracao(SessaoAgendada sessao, SessaoPedida pedida, RegrasDaChamada regras,
        RemarcacaoDaSessao remarcacao, IReadOnlyList<FieldError> recusasDoPedido, DateTimeOffset agora)
    {
        IEnumerable<FieldError> doLocal = ConferenciaDosDadosDaSessao.DoLocal(pedida.Local, sessao.Forma);
        bool mudouPeriodo = sessao.MudouOPeriodo(pedida);
        bool conferirPeriodo = mudouPeriodo || !pedida.Periodo.Completa;
        FieldError[] campos = [.. recusasDoPedido,
            .. conferirPeriodo ? ConferenciaDosDadosDaSessao.DoPeriodo(pedida.Periodo, agora) : [], .. doLocal];
        return [.. CamposNaOrdemDaTela(campos),
            .. conferirPeriodo ? ConferenciaDosDadosDaSessao.DoPrimeiroDia(pedida.Periodo, regras.PrimeiroDia, agora) : [],
            .. mudouPeriodo ? ConferenciaDosDadosDaSessao.DaBanca(regras.Banca, pedida.Periodo, "inicio", agora) : [],
            .. SemCampo(sessao.RecusaParaAlterarDados(agora)),
            .. pedida.Periodo.Completa && sessao.JaEstaComo(pedida) ? new[] { new FieldError(null, SessaoDaBancaErrors.SemAlteracao()) } : Array.Empty<FieldError>(),
            .. mudouPeriodo ? SemCampo(SessaoAgendada.RecusaParaRemarcarASessao(remarcacao.Situacao)) : [],
            .. mudouPeriodo ? ConferenciaDoMotivoDaRemarcacao.De([remarcacao.Situacao], remarcacao.MotivoInformado)
                : pedida.Periodo.Completa ? ConferenciaDoMotivoDaRemarcacao.De([], remarcacao.MotivoInformado) : []];
    }

    private static IEnumerable<FieldError> CamposNaOrdemDaTela(IReadOnlyList<FieldError> campos) =>
    [
        .. campos.Where(static erro => erro.Field == "inicio"),
        .. campos.Where(static erro => erro.Field == "termino"),
        .. campos.Where(static erro => erro.Field == "local"),
        .. campos.Where(static erro => erro.Field != "inicio" && erro.Field != "termino" && erro.Field != "local"),
    ];

    internal static IEnumerable<FieldError> DaInclusao(SessaoAgendada sessao, ConferenciaDosParticipantes participantes,
        RegrasDaChamada regras, IReadOnlyCollection<Guid> convocacoesQueJaParticiparam, bool motivoInformado, DateTimeOffset agora) =>
    [
        .. participantes.Repetidas(),
        .. participantes.ForaDaChamada(),
        .. SemCampo(sessao.RecusaPeloPrimeiroDia(regras.PrimeiroDia)),
        .. ConferenciaDosDadosDaSessao.DaBanca(regras.Banca, new(sessao.IniciaEm, sessao.TerminaEm), null),
        .. DaQuantidadeDePessoas(sessao.Forma, participantes.PessoasDaSessao(convocacoesQueJaParticiparam), SessaoDaBancaErrors.SalaDeOutraPessoa()),
        .. participantes.ComParticipacaoQueMudou(),
        .. participantes.Indisponiveis(sessao, agora),
        .. ConferenciaDoMotivoDaRemarcacao.De(participantes.ParaRemarcar(sessao), motivoInformado),
    ];

    /// <summary>Se a sessão desta forma comporta essa quantidade de pessoas, contando as que já saíram dela.</summary>
    internal static bool Comporta(FormaDaSessao? forma, int pessoas) => forma != FormaDaSessao.Videoconferencia || pessoas <= 1;

    private static IEnumerable<FieldError> DaFormaEDoLocal(SessaoPedida pedida, RegrasDaChamada? regras)
    {
        if (regras is null)
        {
            return [];
        }

        return regras.Forma is { } forma
            ? ConferenciaDosDadosDaSessao.DoLocal(pedida.Local, forma)
            : [new(null, SessaoDaBancaErrors.FormaNaoDeclarada())];
    }

    private static IEnumerable<FieldError> DaQuantidadeDePessoas(FormaDaSessao? forma, int pessoas, DomainError recusa) =>
        Comporta(forma, pessoas) ? [] : [new("participantes", recusa)];

    private static IEnumerable<FieldError> SemCampo(DomainError? recusa) => recusa is null ? [] : [new(null, recusa)];
}
