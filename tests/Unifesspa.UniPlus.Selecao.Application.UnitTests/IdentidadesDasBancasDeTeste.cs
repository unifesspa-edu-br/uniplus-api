namespace Unifesspa.UniPlus.Selecao.Application.UnitTests;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

internal static class IdentidadesDasBancasDeTeste
{
    internal static IdentidadeDaBanca Da(BancaRequerida banca)
    {
        IdentidadeDaBanca identidade = IdentidadeDaBanca.Criar(banca.Id, banca.Chave, LugarDaBanca.Fase);
        return identidade;
    }

    internal static IdentidadeDaBanca Da(BancaDaEtapa banca)
    {
        IdentidadeDaBanca identidade = IdentidadeDaBanca.Criar(banca.Id, banca.Chave, LugarDaBanca.Etapa);
        return identidade;
    }
}
