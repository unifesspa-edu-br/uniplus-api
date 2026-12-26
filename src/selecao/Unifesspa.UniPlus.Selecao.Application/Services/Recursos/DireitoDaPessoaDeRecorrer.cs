namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Reúne as decisões que a pessoa teve no resultado e confere, pela regra do edital, quais ela pode contestar.</summary>
public sealed class DireitoDaPessoaDeRecorrer(IEnumerable<IDecisoesDaPessoaNoResultado> decisoesPorTipo)
{
    private readonly Dictionary<TipoMotivoDeDecisao, IDecisoesDaPessoaNoResultado> _porTipo =
        decisoesPorTipo.ToDictionary(static decisoes => decisoes.TipoDeDecisao);

    /// <summary>Se o sistema consegue receber recurso contra o resultado, com esta configuração; se não, ninguém consegue recorrer.</summary>
    public bool RecebeRecurso(ConfiguracaoPublicada configuracao, RecursoContraOResultado recurso)
    {
        ArgumentNullException.ThrowIfNull(recurso);

        return recurso.TiposDeDecisao.All(tipo => _porTipo.TryGetValue(tipo, out IDecisoesDaPessoaNoResultado? doTipo) && doTipo.Conhece(configuracao, recurso));
    }

    public async Task<Result<IReadOnlyList<DecisaoContestada>>> ConferirAsync(
        ResultadoRecorrivel resultado, Inscricao inscricao, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(resultado);
        ArgumentNullException.ThrowIfNull(inscricao);
        ParticipacaoNoResultado participacao = await ParticipacaoAsync(resultado, inscricao, cancellationToken).ConfigureAwait(false);

        return DireitoDeRecorrer.Conferir(resultado.Recurso.Parametros.QuemPodeRecorrer, participacao);
    }

    // Basta um tipo de decisão sem resposta para a lista sair incompleta sem a pessoa saber; por isso a participação inteira fica desconhecida.
    private async Task<ParticipacaoNoResultado> ParticipacaoAsync(
        ResultadoRecorrivel resultado, Inscricao inscricao, CancellationToken cancellationToken)
    {
        List<DecisaoDaPessoa> decisoes = [];
        foreach (TipoMotivoDeDecisao tipo in resultado.Recurso.TiposDeDecisao)
        {
            ParticipacaoNoResultado participacao = await DoTipoAsync(tipo, resultado, inscricao, cancellationToken).ConfigureAwait(false);
            if (!participacao.Conhecida)
            {
                return participacao;
            }

            decisoes.AddRange(participacao.Decisoes);
        }

        return decisoes.Count == 0 ? ParticipacaoNoResultado.NaoParticipou : ParticipacaoNoResultado.Com(decisoes);
    }

    private Task<ParticipacaoNoResultado> DoTipoAsync(
        TipoMotivoDeDecisao tipo, ResultadoRecorrivel resultado, Inscricao inscricao, CancellationToken cancellationToken) =>
        _porTipo.TryGetValue(tipo, out IDecisoesDaPessoaNoResultado? doTipo)
            ? doTipo.ObterAsync(resultado, inscricao, cancellationToken)
            : Task.FromResult(ParticipacaoNoResultado.Desconhecida);
}
