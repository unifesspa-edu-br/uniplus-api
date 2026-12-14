namespace Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;

using Domain.Entities;

internal sealed class IdentidadesDasBancasDoProcesso(IEnumerable<IdentidadeDaBanca> identidades)
{
    internal IdentidadeDaBanca Obter(Guid identificador) =>
        identidades.Single(identidade => identidade.Id == identificador);
}
