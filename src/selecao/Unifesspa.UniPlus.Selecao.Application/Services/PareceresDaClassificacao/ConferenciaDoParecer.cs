namespace Unifesspa.UniPlus.Selecao.Application.Services.PareceresDaClassificacao;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Commands.PareceresDaClassificacao;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.DecisaoDaHomologacao;
using Unifesspa.UniPlus.Selecao.Application.Services.ParecerDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <param name="Calculo">Nulo quando o cálculo não pode receber parecer; então há recusa.</param>
/// <param name="Anteriores">O parecer que o novo substitui, para cada inscrição que já tem um, mesmo que ele não valha mais.</param>
internal sealed record ParecerConferido(
    CalculoDaClassificacao? Calculo, IReadOnlyDictionary<Guid, ParecerVigente> Anteriores, IReadOnlyList<FieldError> Recusas);

/// <summary>Confere, na versão do edital que autorizou o ato, o cálculo, o motivo e as inscrições do pedido, e junta as recusas.</summary>
internal sealed class ConferenciaDoParecer(DisponibilidadeDasInscricoes disponibilidade, ConferenciaDoCalculoDoParecer conferenciaDoCalculo,
    ConferenciaDoMotivoDoParecer conferenciaDoMotivo, ConferenciaDasPessoasDoParecer conferenciaDasPessoas)
{
    internal async Task<ParecerConferido> ConferirAsync(EmitirPareceresDaClassificacaoCommand command, ConfiguracaoVigente versao, CancellationToken ct)
    {
        IReadOnlyCollection<Guid> alcancadas = await AlcancadasPelaBancaAsync(command, versao, ct).ConfigureAwait(false);
        CalculoConferido calculo = await conferenciaDoCalculo.ConferirAsync(command, versao, alcancadas, ct).ConfigureAwait(false);
        (SentidoDoMotivo? sentido, IReadOnlyList<FieldError> doMotivo) = await ConferirMotivoAsync(command, versao, calculo.Lugar, ct).ConfigureAwait(false);
        List<FieldError> recusas = [.. calculo.Recusas, .. doMotivo];
        if (calculo.Recusas.Count > 0 || calculo.Calculo is null)
            return new(null, new Dictionary<Guid, ParecerVigente>(), recusas);
        PessoasConferidas pessoas = await conferenciaDasPessoas.ConferirAsync(command.Pedido, calculo.Calculo, sentido, ct).ConfigureAwait(false);
        return new(calculo.Calculo, pessoas.Vigentes, [.. recusas, .. pessoas.Recusas]);
    }

    // Do cálculo só se leem as inscrições que a banca alcança: a resposta não diz nada sobre as outras.
    private async Task<IReadOnlyCollection<Guid>> AlcancadasPelaBancaAsync(
        EmitirPareceresDaClassificacaoCommand command, ConfiguracaoVigente versao, CancellationToken ct)
    {
        FiltroDeModalidades filtro = AlcanceDaBancaNasInscricoes.FiltroDa(versao, command.AtoAutorizado)
            ?? throw new InvalidOperationException("A banca do ato não está na versão que o autorizou.");
        InscricoesDisponiveis selecionadas = await disponibilidade
            .SelecionarAsync(command.ProcessoSeletivoId, filtro, command.Pedido.Inscricoes.Ids, ct).ConfigureAwait(false);
        return [.. selecionadas.Disponiveis.Select(static inscricao => inscricao.Resumo.Id)];
    }

    // O motivo vale no lugar do item do cálculo. Sem cálculo aceito, confere-se em todos os lugares da classificação na fase, para
    // que a recusa do motivo saia junto com a do cálculo.
    private async Task<(SentidoDoMotivo? Sentido, IReadOnlyList<FieldError> Recusas)> ConferirMotivoAsync(
        EmitirPareceresDaClassificacaoCommand command, ConfiguracaoVigente versao, LugarDaDecisao? doCalculo, CancellationToken ct)
    {
        if (command.Pedido.MotivoId == Guid.Empty)
            return (null, []);
        IReadOnlyList<LugarDaDecisao> lugares = doCalculo is not null
            ? [doCalculo]
            : ConferenciaDoCalculoDoParecer.LugaresNaFase(command.AtoAutorizado.TipoFaseOrigemId, versao.Configuracao);
        Result<MotivoDeDecisaoDoProcesso> motivo = await ProcurarMotivoAsync(command, versao, lugares, ct).ConfigureAwait(false);
        return motivo.IsFailure
            ? (null, [new("motivoId", motivo.Error!)])
            : (motivo.Value!.Sentido, command.Pedido.RecusasDoSentido(motivo.Value.Sentido));
    }

    /// <returns>O motivo no primeiro lugar que o aceita; se nenhum aceita, ou se não há lugar, a recusa.</returns>
    private async Task<Result<MotivoDeDecisaoDoProcesso>> ProcurarMotivoAsync(EmitirPareceresDaClassificacaoCommand command,
        ConfiguracaoVigente versao, IReadOnlyList<LugarDaDecisao> lugares, CancellationToken ct)
    {
        Result<MotivoDeDecisaoDoProcesso>? recusa = null;
        foreach (LugarDaDecisao lugar in lugares)
        {
            Result<MotivoDeDecisaoDoProcesso> motivo = await conferenciaDoMotivo.ConferirAsync(command.Pedido.MotivoId, command.ProcessoSeletivoId,
                versao.NumeroDaVersao, TipoMotivoDeDecisao.Classificacao, lugar, ct).ConfigureAwait(false);
            if (motivo.IsSuccess)
                return motivo;
            recusa ??= motivo;
        }

        return recusa ?? Result<MotivoDeDecisaoDoProcesso>.Failure(new DomainError(
            ParecerDaInscricaoErrorCodes.MotivoNaoAceito, "O motivo informado não pode ser usado nesta fase."));
    }
}
