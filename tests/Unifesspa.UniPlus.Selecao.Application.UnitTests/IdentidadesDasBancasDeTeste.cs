namespace Unifesspa.UniPlus.Selecao.Application.UnitTests;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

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

    /// <summary>As bancas que a configuração declara, já vinculadas ao processo.</summary>
    internal static IReadOnlyList<IdentidadeDaBanca> Declaradas(ConfiguracaoPublicada configuracao, Guid processoId)
    {
        IdentidadeDaBanca[] identidades =
        [
            .. configuracao.Cronograma.CronogramaFases.SelectMany(static fase => fase.BancasRequeridas).Select(Da),
            .. configuracao.Avaliacao.Etapas.SelectMany(static etapa => etapa.Bancas).Select(Da),
        ];
        Array.ForEach(identidades, identidade => ((IParteDoProcesso)identidade).VincularProcesso(processoId));
        return identidades;
    }
}
