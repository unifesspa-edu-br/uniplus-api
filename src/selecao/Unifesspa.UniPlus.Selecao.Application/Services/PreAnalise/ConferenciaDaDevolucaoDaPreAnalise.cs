namespace Unifesspa.UniPlus.Selecao.Application.Services.PreAnalise;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastroDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using AvaliacaoDaConvocacao = Unifesspa.UniPlus.Selecao.Domain.Entities.AvaliacaoDaConvocacao;

/// <summary>O que se sabe de uma pré-análise para devolvê-la, no instante lido.</summary>
/// <param name="Recusas">As recusas pela situação, todas juntas, na ordem em que a resposta as leva.</param>
/// <param name="Conclusao">A conclusão em vigor; nula sem ela, inclusive depois de reaberta ou devolvida.</param>
/// <param name="Formularios">Todos os formulários que a pré-análise confere.</param>
internal sealed record SituacaoDaPreAnaliseParaDevolver(IReadOnlyList<DomainError> Recusas, ConclusaoDaPreAnalise? Conclusao,
    IReadOnlyList<FormularioDaChamada> Formularios);

/// <summary>
/// Confere se a pré-análise pode ser devolvida. A banca encerrada impede o resto e sai sozinha, como a configuração ou a publicação
/// que não se leem; as demais recusas saem juntas. A consulta usa a mesma conferência sem bloqueios, para avisar antes; quem decide é
/// a devolução, com eles tomados. O limite de cadastros de quem fica com a pré-análise não impede a devolução.
/// </summary>
public sealed class ConferenciaDaDevolucaoDaPreAnalise(LeituraDaSituacaoDaBanca situacaoDaBanca,
    ConferenciaDaInscricaoDoCadastro inscricao, IAvaliacoesDaConvocacaoRepository avaliacoes,
    IDesignacoesDeQuemAvaliaRepository designacoes, FormulariosDaBancaNaConvocacao formularios,
    ICadastroDaBancaRepository cadastros)
{
    /// <summary>A recusa quando a banca de análise ou a da pré-análise está encerrada; nula quando nenhuma está.</summary>
    internal async Task<DomainError?> RecusaDaEncerradaAsync(
        AtoAutorizadoDaBanca ato, PreAnaliseDoConvocadoEncontrada preAnalise, CancellationToken cancellationToken)
    {
        Guid processoId = preAnalise.Cadastro.Encaminhamento.ProcessoSeletivoId;
        return await RecusaDaBancaEncerrada.LerAsync(cadastros, processoId, ato.Vinculos.BancaId, cancellationToken).ConfigureAwait(false)
            ?? await RecusaDaBancaEncerrada.LerAsync(cadastros, processoId, preAnalise.Banca.Id, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Falha quando a configuração ou a publicação não podem ser lidas; essa falha sai sozinha.</summary>
    internal async Task<Result<SituacaoDaPreAnaliseParaDevolver>> LerAsync(AtoAutorizadoDaBanca ato,
        PreAnaliseDoConvocadoEncontrada preAnalise, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        EncaminhamentoDaConvocacao encaminhamento = preAnalise.Cadastro.Encaminhamento;
        Result<SituacaoDaBancaNaChamada> daBanca = await situacaoDaBanca
            .LerAsync(ato, encaminhamento.ProcessoSeletivoId, encaminhamento.ChamadaId, instante, cancellationToken).ConfigureAwait(false);
        return daBanca.IsFailure
            ? Result<SituacaoDaPreAnaliseParaDevolver>.Failure(daBanca.Error!)
            : Result<SituacaoDaPreAnaliseParaDevolver>.Success(
                await ConferirAsync(daBanca.Value!, preAnalise, instante, cancellationToken).ConfigureAwait(false));
    }

    private async Task<SituacaoDaPreAnaliseParaDevolver> ConferirAsync(SituacaoDaBancaNaChamada daBanca,
        PreAnaliseDoConvocadoEncontrada preAnalise, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        EncaminhamentoDaConvocacao encaminhamento = preAnalise.Cadastro.Encaminhamento;
        ConclusaoDaPreAnalise? conclusao = await EmVigorAsync(preAnalise.Cadastro.Avaliacao, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<FormularioDaChamada> conferidos = await formularios.ListarAsync(encaminhamento.ProcessoSeletivoId,
            preAnalise.Banca, encaminhamento.InscricaoId, encaminhamento.ConvocacaoId, cancellationToken).ConfigureAwait(false);
        DomainError?[] recusas =
        [
            daBanca.ConfiguracaoMudou,
            daBanca.RecusaPeloResultado(),
            .. await DaPreAnaliseAsync(preAnalise, (conclusao, conferidos), instante, cancellationToken).ConfigureAwait(false),
            await inscricao.RecusaDaCanceladaAsync(encaminhamento.InscricaoId, cancellationToken).ConfigureAwait(false),
        ];
        return new([.. recusas.OfType<DomainError>()], conclusao, conferidos);
    }

    private async Task<ConclusaoDaPreAnalise?> EmVigorAsync(AvaliacaoDaConvocacao avaliacao, CancellationToken cancellationToken) =>
        avaliacao.SituacaoDaPreAnalise == SituacaoDaPreAnalise.Concluida
            ? await avaliacoes.ObterUltimaConclusaoAsync(avaliacao.Id, cancellationToken).ConfigureAwait(false)
            : null;

    // Sem conclusão em vigor não há prazo de devolução nem quem a concluiu a conferir.
    private async Task<IReadOnlyList<DomainError?>> DaPreAnaliseAsync(PreAnaliseDoConvocadoEncontrada preAnalise,
        (ConclusaoDaPreAnalise? Conclusao, IReadOnlyList<FormularioDaChamada> Conferidos) lidos, DateTimeOffset instante,
        CancellationToken cancellationToken)
    {
        AvaliacaoDaConvocacao avaliacao = preAnalise.Cadastro.Avaliacao;
        return avaliacao.RecusaPorPreAnaliseNaoConcluida() is { } naoConcluida
            ? [naoConcluida]
            :
            [
                FormulariosDaBancaNaConvocacao.PrazoEncerradoEmTodos(lidos.Conferidos, instante) ? PreAnaliseErrors.PrazoEncerradoParaDevolver() : null,
                await ForaDeExercicioAsync(preAnalise, lidos.Conclusao!, instante, cancellationToken).ConfigureAwait(false),
            ];
    }

    // A devolução põe a pré-análise de volta com quem a concluiu, que precisa seguir em exercício, na mesma designação.
    private async Task<DomainError?> ForaDeExercicioAsync(PreAnaliseDoConvocadoEncontrada preAnalise,
        ConclusaoDaPreAnalise conclusao, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        DesignacaoNaBanca? emExercicio = await designacoes.ObterEmExercicioAsync(preAnalise.Banca.Id,
            new(conclusao.RegistradaPorEmissor, conclusao.RegistradaPorContaId), instante, cancellationToken).ConfigureAwait(false);
        return emExercicio is not null && emExercicio.Id == preAnalise.Cadastro.Avaliacao.DesignacaoId
            ? null
            : PreAnaliseErrors.QuemConcluiuForaDeExercicio();
    }
}
