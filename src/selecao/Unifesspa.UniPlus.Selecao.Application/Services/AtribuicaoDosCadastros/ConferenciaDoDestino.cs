namespace Unifesspa.UniPlus.Selecao.Application.Services.AtribuicaoDosCadastros;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>A designação de destino, nula quando não foi informada ou não é da banca, e as recusas que dependem só dela.</summary>
internal sealed record DestinoConferido(DesignacaoNaBanca? Designacao, IReadOnlyList<FieldError> Recusas);

/// <summary>
/// Confere quem vai receber o trabalho da banca, seja cadastro ou recurso: está em exercício nela e não tem inscrição enviada no
/// processo. As duas recusas são independentes quando a designação é da banca.
/// </summary>
public sealed class ConferenciaDoDestino(IDesignacoesDeQuemAvaliaRepository designacoes, IInscricaoDoSujeitoNoProcesso inscricoes)
{
    /// <param name="processoSeletivoId">O processo da banca.</param>
    /// <param name="bancaId">A banca de quem atribui.</param>
    /// <param name="informada">A designação escolhida, ou nula quando o pedido não a informou.</param>
    /// <param name="instante">O instante do ato, lido depois das travas.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    internal async Task<DestinoConferido> ConferirAsync(
        Guid processoSeletivoId, Guid bancaId, Guid? informada, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        if (informada is not { } designacaoId)
        {
            return new(null, []);
        }

        DesignacaoNaBanca? designacao = await designacoes.ObterDaBancaAsync(designacaoId, bancaId, cancellationToken).ConfigureAwait(false);
        return designacao is null
            ? new(null, [Recusa(AvaliacaoDaConvocacaoErrors.DestinoIndisponivel())])
            : new(designacao, await RecusasAsync(processoSeletivoId, designacao, instante, cancellationToken).ConfigureAwait(false));
    }

    /// <summary>
    /// As designações em exercício na banca cuja pessoa não tem inscrição enviada no processo, e por isso pode receber o trabalho.
    /// </summary>
    internal async Task<IReadOnlyList<DesignacaoNaBanca>> ListarSemInscricaoAsync(
        Guid processoSeletivoId, Guid bancaId, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        List<DesignacaoNaBanca> semInscricao = [];
        foreach (DesignacaoNaBanca designacao in await designacoes
            .ListarEmExercicioAsync([bancaId], instante, cancellationToken).ConfigureAwait(false))
        {
            if (!await TemInscricaoAsync(processoSeletivoId, designacao, cancellationToken).ConfigureAwait(false)) semInscricao.Add(designacao);
        }

        return semInscricao;
    }

    private Task<bool> TemInscricaoAsync(Guid processoId, DesignacaoNaBanca designacao, CancellationToken cancellationToken) =>
        inscricoes.TemInscricaoEnviadaAsync(designacao.Pessoa.Emissor, designacao.Pessoa.ContaId, processoId, cancellationToken);

    private async Task<IReadOnlyList<FieldError>> RecusasAsync(Guid processoId, DesignacaoNaBanca designacao, DateTimeOffset instante,
        CancellationToken cancellationToken)
    {
        DesignacaoNaBanca? emExercicio = await designacoes
            .ObterEmExercicioAsync(designacao.BancaId, designacao.Pessoa, instante, cancellationToken).ConfigureAwait(false);
        bool inscrita = await TemInscricaoAsync(processoId, designacao, cancellationToken).ConfigureAwait(false);
        List<FieldError> recusas = [];
        if (emExercicio?.Id != designacao.Id) recusas.Add(Recusa(AvaliacaoDaConvocacaoErrors.DestinoIndisponivel()));
        if (inscrita) recusas.Add(Recusa(ComposicaoDaBancaErrors.ImpedidaPorInscricaoNoProcesso()));
        return recusas;
    }

    private static FieldError Recusa(DomainError erro) => new("designacaoId", erro);
}
