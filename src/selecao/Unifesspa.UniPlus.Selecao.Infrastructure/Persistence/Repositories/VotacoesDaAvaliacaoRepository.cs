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
        // Os encerramentos se leem antes dos votos: o último voto e o encerramento entram juntos, então os votos lidos depois
        // incluem todos os que um encerramento já visto contou.
        List<VotacaoDaAvaliacao> encerradas = await contexto.VotacoesDaAvaliacao.AsNoTracking()
            .Include(votacao => votacao.Integrantes)
            .Where(votacao => votacao.AvaliacaoId == avaliacaoId)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        List<VotoDaAvaliacao> votos = await contexto.VotosDaAvaliacao.AsNoTracking()
            .Where(voto => voto.AvaliacaoId == avaliacaoId)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        await DecifrarAsync(votos, cancellationToken).ConfigureAwait(false);
        await DecifrarAsync(encerradas, cancellationToken).ConfigureAwait(false);
        return new(avaliacaoId, votos, encerradas);
    }

    public async Task<IReadOnlyDictionary<Guid, VotacoesDaAvaliacao>> ListarParaContarAsync(
        IReadOnlyCollection<Guid> avaliacaoIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(avaliacaoIds);
        // Na mesma ordem de ObterAsync, e pelo mesmo motivo.
        List<VotacaoDaAvaliacao> encerradas = await contexto.VotacoesDaAvaliacao.AsNoTracking()
            .Where(votacao => avaliacaoIds.Contains(votacao.AvaliacaoId)).ToListAsync(cancellationToken).ConfigureAwait(false);
        List<VotoDaAvaliacao> votos = await contexto.VotosDaAvaliacao.AsNoTracking()
            .Where(voto => avaliacaoIds.Contains(voto.AvaliacaoId)).ToListAsync(cancellationToken).ConfigureAwait(false);
        // O resultado diz se a votação abriu outra; os votos não se decifram para contar.
        await DecifrarAsync(encerradas, cancellationToken).ConfigureAwait(false);
        ILookup<Guid, VotoDaAvaliacao> osVotos = votos.ToLookup(static voto => voto.AvaliacaoId);
        ILookup<Guid, VotacaoDaAvaliacao> asEncerradas = encerradas.ToLookup(static votacao => votacao.AvaliacaoId);
        return avaliacaoIds.Distinct().ToDictionary(static id => id, id => new VotacoesDaAvaliacao(id, osVotos[id], asEncerradas[id]));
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
