namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

internal sealed class ItensDoParecerPublicado(UniPlusDbContext contexto, ICifradorDoParecer cifrador) : IItensDoParecerPublicado
{
    public async Task<IReadOnlyList<ItemDoParecerPublicado>> ListarAsync(Guid parecerId, CancellationToken cancellationToken)
    {
        List<ItemDoParecer> gravados = await ListarGravadosAsync(parecerId, cancellationToken).ConfigureAwait(false);
        List<ItemDoParecerPublicado> decifrados = new(gravados.Count);
        foreach (ItemDoParecer item in gravados)
        {
            ConteudoDoItemDoParecer conteudo = await cifrador.DecifrarItemAsync(item.Id, item.Conteudo, cancellationToken).ConfigureAwait(false);
            decifrados.Add(new(item.ExigenciaId, item.OcorrenciaId, conteudo));
        }

        return decifrados;
    }

    private Task<List<ItemDoParecer>> ListarGravadosAsync(Guid parecerId, CancellationToken cancellationToken)
    {
        // A árvore de expressão da consulta não admite a propriedade de extensão do contexto dentro do predicado.
        IQueryable<ResultadoDaAvaliacao> resultados = contexto.ResultadosDasAvaliacoes;

        return contexto.ItensDoParecer.AsNoTracking()
            .Where(i => i.ParecerId == parecerId && resultados.Any(r => r.ParecerId == parecerId))
            .OrderBy(static i => i.Id)
            .ToListAsync(cancellationToken);
    }
}
