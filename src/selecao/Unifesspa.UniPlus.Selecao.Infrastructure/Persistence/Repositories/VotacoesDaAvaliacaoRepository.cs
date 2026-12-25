namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.VotacaoNasBancas;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Cryptography;

internal sealed class VotacoesDaAvaliacaoRepository(UniPlusDbContext contexto, ICifradorDoParecer cifrador)
    : IVotacoesDaAvaliacaoRepository
{
    public async Task<VotacoesDaAvaliacao> ObterAsync(Guid avaliacaoId, CancellationToken cancellationToken)
    {
        // Devoluções, encerramentos e votos, nesta ordem: cada registro é confirmado junto ou depois daquele a que se refere,
        // então a consulta seguinte traz tudo o que a anterior cita.
        ILookup<Guid, Guid> devolvidas = await VotacoesDevolvidasAsync([avaliacaoId], cancellationToken).ConfigureAwait(false);
        List<VotacaoDaAvaliacao> encerradas = await EncerradasComIntegrantesAsync(avaliacaoId, cancellationToken).ConfigureAwait(false);
        List<VotoDaAvaliacao> votos = await contexto.VotosDaAvaliacao.AsNoTracking()
            .Where(voto => voto.AvaliacaoId == avaliacaoId)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        await DecifrarAsync(votos, cancellationToken).ConfigureAwait(false);
        await DecifrarAsync(encerradas, cancellationToken).ConfigureAwait(false);
        return new(avaliacaoId, votos, encerradas, devolvidas[avaliacaoId]);
    }

    public async Task<IReadOnlyDictionary<Guid, VotacoesDaAvaliacao>> ListarParaContarAsync(
        IReadOnlyCollection<Guid> avaliacaoIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(avaliacaoIds);
        // Na mesma ordem de ObterAsync, e pelo mesmo motivo.
        ILookup<Guid, Guid> devolvidas = await VotacoesDevolvidasAsync(avaliacaoIds, cancellationToken).ConfigureAwait(false);
        List<VotacaoDaAvaliacao> encerradas = await contexto.VotacoesDaAvaliacao.AsNoTracking()
            .Where(votacao => avaliacaoIds.Contains(votacao.AvaliacaoId)).ToListAsync(cancellationToken).ConfigureAwait(false);
        List<VotoDaAvaliacao> votos = await contexto.VotosDaAvaliacao.AsNoTracking()
            .Where(voto => avaliacaoIds.Contains(voto.AvaliacaoId)).ToListAsync(cancellationToken).ConfigureAwait(false);
        // O resultado diz se a votação abriu outra; os votos não se decifram para contar.
        await DecifrarAsync(encerradas, cancellationToken).ConfigureAwait(false);
        ILookup<Guid, VotoDaAvaliacao> osVotos = votos.ToLookup(static voto => voto.AvaliacaoId);
        ILookup<Guid, VotacaoDaAvaliacao> asEncerradas = encerradas.ToLookup(static votacao => votacao.AvaliacaoId);
        return avaliacaoIds.Distinct().ToDictionary(
            static id => id, id => new VotacoesDaAvaliacao(id, osVotos[id], asEncerradas[id], devolvidas[id]));
    }

    public async Task AdicionarAsync(VotoRegistrado registrado, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(registrado);
        if (registrado.Encerrada is { } encerrada)
        {
            await AdicionarAsync(encerrada, cancellationToken).ConfigureAwait(false);
        }

        contexto.VotosDaAvaliacao.AddRange(registrado.Registros);
    }

    public async Task AdicionarAsync(VotacaoDaAvaliacao votacao, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(votacao);
        votacao.GuardarCifrado(await cifrador.CifrarAsync(votacao.LerEmClaro(), cancellationToken).ConfigureAwait(false));
        contexto.VotacoesDaAvaliacao.Add(votacao);
    }

    /// <summary>Decifra o que os registros lidos guardam; o de quem deixou o lugar não tem o que decifrar.</summary>
    internal Task DecifrarAsync(IReadOnlyList<VotoDaAvaliacao> votos, CancellationToken cancellationToken) =>
        CifraEmParalelo.ExecutarAsync<VotoDaAvaliacao, VotoDaAvaliacao>(
            [.. votos.Where(static voto => !voto.DeixouOLugar)], DecifrarAsync, cancellationToken);

    /// <summary>Decifra o resultado de cada votação lida.</summary>
    internal Task DecifrarAsync(IReadOnlyList<VotacaoDaAvaliacao> votacoes, CancellationToken cancellationToken) =>
        CifraEmParalelo.ExecutarAsync<VotacaoDaAvaliacao, VotacaoDaAvaliacao>(votacoes, DecifrarAsync, cancellationToken);

    private Task<List<VotacaoDaAvaliacao>> EncerradasComIntegrantesAsync(Guid avaliacaoId, CancellationToken cancellationToken) =>
        contexto.VotacoesDaAvaliacao.AsNoTracking()
            .Include(votacao => votacao.Integrantes)
            .Where(votacao => votacao.AvaliacaoId == avaliacaoId)
            .ToListAsync(cancellationToken);

    /// <summary>De cada avaliação, as votações devolvidas, com o parecer delas ou ainda sem ele.</summary>
    private async Task<ILookup<Guid, Guid>> VotacoesDevolvidasAsync(
        IReadOnlyCollection<Guid> avaliacaoIds, CancellationToken cancellationToken)
    {
        // A consulta não aceita o conjunto lido direto do contexto dentro da subconsulta.
        IQueryable<ParecerDaBanca> pareceres = contexto.PareceresDaBanca;
        var devolvidas = await contexto.DevolucoesDaAvaliacao.AsNoTracking()
            .Where(devolucao => avaliacaoIds.Contains(devolucao.AvaliacaoId))
            .Select(devolucao => new
            {
                devolucao.AvaliacaoId,
                VotacaoId = devolucao.VotacaoId ?? pareceres
                    .Where(parecer => parecer.Id == devolucao.ParecerId).Select(parecer => parecer.VotacaoId).FirstOrDefault(),
            })
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        // O parecer do ato individual não tem votação.
        return devolvidas.Where(static devolvida => devolvida.VotacaoId is not null)
            .ToLookup(static devolvida => devolvida.AvaliacaoId, static devolvida => devolvida.VotacaoId!.Value);
    }

    private async Task<VotoDaAvaliacao> DecifrarAsync(VotoDaAvaliacao voto, CancellationToken cancellationToken)
    {
        voto.Restaurar(
            await cifrador.DecifrarVotoAsync(voto.Id, voto.Conteudo!, cancellationToken).ConfigureAwait(false),
            await cifrador.DecifrarMarcacoesAsync(voto.Id, voto.Marcacoes!, cancellationToken).ConfigureAwait(false));
        return voto;
    }

    private async Task<VotacaoDaAvaliacao> DecifrarAsync(VotacaoDaAvaliacao votacao, CancellationToken cancellationToken)
    {
        votacao.Restaurar(
            await cifrador.DecifrarVotacaoAsync(votacao.Id, votacao.ResultadoCifrado!, cancellationToken).ConfigureAwait(false));
        return votacao;
    }
}
