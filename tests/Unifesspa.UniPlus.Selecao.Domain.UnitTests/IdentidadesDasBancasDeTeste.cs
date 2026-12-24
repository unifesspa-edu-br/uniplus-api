namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

internal static class IdentidadesDasBancasDeTeste
{
    internal static void PrepararItensForaDeOrdem(IdentidadeDaBanca identidade)
    {
        identidade.ConciliarDeclaracao(new(identidade.Chave, null, [Item("b", 1), Item("c", 2), Item("a", 3)]));
        foreach (ItemDeConferencia item in identidade.ItensDeConferencia)
        {
            int posicao = item.Chave.Valor switch { "a" => 1, "b" => 2, _ => 3 };
            item.Assumir(Item(item.Chave.Valor, posicao));
        }
    }

    private static ItemDeConferencia Item(string chave, int posicao) =>
        ItemDeConferencia.Criar(ChaveLocal.Criar(chave).Value, "Texto", posicao);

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

    /// <summary>Uma banca que o edital declara, já vinculada a um processo.</summary>
    internal static IdentidadeDaBanca Declarada(string chave = "banca", LugarDaBanca lugar = LugarDaBanca.Fase, Guid? processo = null)
    {
        IdentidadeDaBanca identidade = IdentidadeDaBanca.Criar(Guid.CreateVersion7(), ChaveLocal.Criar(chave).Value, lugar);
        ((IParteDoProcesso)identidade).VincularProcesso(processo ?? Guid.CreateVersion7());
        return identidade;
    }
}
