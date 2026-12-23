namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

internal sealed class CalculosDaClassificacaoRepository(UniPlusDbContext context) : ICalculosDaClassificacaoRepository
{
    public void Adicionar(CalculoDaClassificacao calculo)
    {
        ArgumentNullException.ThrowIfNull(calculo);
        context.CalculosDaClassificacao.Add(calculo);
    }
}
