namespace Unifesspa.UniPlus.Configuracao.Infrastructure.Readers;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;

/// <summary>Reader cross-módulo das listas de conferência ativas; não expõe lista desativada.</summary>
internal sealed class ListaDeConferenciaReader(UniPlusDbContext dbContext) : IListaDeConferenciaReader
{
    public async Task<ListaDeConferenciaView?> ObterAtivaPorIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        ListaDeConferencia? lista = await dbContext.ListasDeConferencia.AsNoTracking()
            .FirstOrDefaultAsync(cadastrada => cadastrada.Id == id && cadastrada.Ativo, cancellationToken).ConfigureAwait(false);
        return lista is null ? null : ParaView(lista);
    }

    private static ListaDeConferenciaView ParaView(ListaDeConferencia lista) =>
        new(lista.Id, lista.Codigo, lista.Nome,
            [.. lista.Itens.Select(static item => new ItemDaListaDeConferenciaView(item.Chave.Valor, item.Texto, item.CondicoesDeclaradas))]);
}
