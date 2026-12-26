namespace Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

/// <summary>
/// A ordem das conferências de agendar, alterar e incluir. As que não dependem de dado recusado somam as recusas; o pedido que não
/// altera nada e o momento da sessão interrompem as demais.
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
        .. DaQuantidadeDePessoas(regras?.Forma, participantes.PessoasDaSessao([]), SessaoDaBancaErrors.UmaPessoaPorVideoconferencia()),
        .. participantes.ComParticipacaoQueMudou(),
        .. participantes.Indisponiveis(destino: null, agora),
        .. ConferenciaDoMotivoDaRemarcacao.De(participantes.ParaRemarcar(destino: null), motivoInformado),
    ];

    /// <summary>
    /// Quando falta um extremo do período, não se sabe o que o pedido muda, e só o local e o registro da banca são conferidos.
    /// </summary>
    internal static IEnumerable<FieldError> DaAlteracao(SessaoAgendada sessao, SessaoPedida pedida, PrimeiroDiaPermitido primeiroDia,
        RemarcacaoDaSessao remarcacao, DateTimeOffset agora)
    {
        IEnumerable<FieldError> doRegistro =
        [
            .. SemCampo(SessaoAgendada.RecusaParaRemarcarASessao(remarcacao.Situacao)),
            .. ConferenciaDoMotivoDaRemarcacao.De([remarcacao.Situacao], remarcacao.MotivoInformado),
        ];
        IEnumerable<FieldError> doLocal = ConferenciaDosDadosDaSessao.DoLocal(pedida.Local, sessao.Forma);
        if (!pedida.Periodo.Completa) return [.. doRegistro, .. doLocal];
        if (sessao.JaEstaComo(pedida)) return [new(null, SessaoDaBancaErrors.SemAlteracao())];
        return sessao.RecusaParaAlterarDados(agora) is { } recusa
            ? [new(null, recusa)]
            : [.. doRegistro, .. ConferenciaDosDadosDaSessao.DoPeriodo(pedida.Periodo, agora), .. doLocal,
                .. ConferenciaDosDadosDaSessao.DoPrimeiroDia(pedida.Periodo, primeiroDia, agora)];
    }

    internal static IEnumerable<FieldError> DaInclusao(SessaoAgendada sessao, ConferenciaDosParticipantes participantes,
        PrimeiroDiaPermitido primeiroDia, IReadOnlyCollection<Guid> convocacoesQueJaParticiparam, bool motivoInformado, DateTimeOffset agora) =>
    [
        .. participantes.Repetidas(),
        .. participantes.ForaDaChamada(),
        .. SemCampo(sessao.RecusaPeloPrimeiroDia(primeiroDia)),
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
