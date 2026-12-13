namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;

internal static class PlanoDasIdentidadesDasBancas
{
    /// <summary>
    /// Ponto único da conciliação: cada produto cita a banca pela chave e recebe a identidade que a chave tem agora, ou nenhuma quando
    /// a banca foi retirada ou nunca existiu (a chave fica). Devolve a troca das identidades que saem e entram.
    /// </summary>
    internal static Troca<IdentidadeDaBanca> Conciliar(
        IEnumerable<IdentidadeDaBanca> atuais, IEnumerable<FaseCronograma> fases, IEnumerable<EtapaProcesso> etapas)
    {
        FaseCronograma[] fasesLidas = [.. fases];
        EtapaProcesso[] etapasLidas = [.. etapas];
        ResolverProdutos(fasesLidas, etapasLidas, new BancasDoProcessoPorChave(Declaradas(fasesLidas, etapasLidas)));

        return Planejar(atuais, fasesLidas, etapasLidas);
    }

    private static void ResolverProdutos(FaseCronograma[] fases, EtapaProcesso[] etapas, BancasDoProcessoPorChave bancas)
    {
        foreach (ProdutoDaFase produto in fases.SelectMany(static fase => fase.Produtos))
        {
            produto.ResolverBancas(bancas);
        }

        foreach (ProdutoDaEtapa produto in etapas.SelectMany(static etapa => etapa.Produtos))
        {
            produto.ResolverBancas(bancas);
        }
    }

    private static IEnumerable<IdentidadeDaBanca> Declaradas(IEnumerable<FaseCronograma> fases, IEnumerable<EtapaProcesso> etapas) =>
        fases.SelectMany(static fase => fase.BancasRequeridas).Select(IdentidadeDaBanca.DeclaradaEm)
            .Concat(etapas.SelectMany(static etapa => etapa.Bancas).Select(IdentidadeDaBanca.DeclaradaEm));

    internal static Troca<IdentidadeDaBanca> Planejar(
        IEnumerable<IdentidadeDaBanca> atuais, IEnumerable<FaseCronograma> fases, IEnumerable<EtapaProcesso> etapas)
    {
        IdentidadeDaBanca[] declaradas = [.. Declaradas(fases, etapas)];
        IdentidadeDaBanca[] existentes = [.. atuais];
        HashSet<Guid> idsDeclarados = [.. declaradas.Select(static identidade => identidade.Id)];
        HashSet<Guid> idsAtuais = [.. existentes.Select(static identidade => identidade.Id)];

        return Troca.Substituindo(existentes.Where(identidade => !idsDeclarados.Contains(identidade.Id)),
            declaradas.Where(identidade => !idsAtuais.Contains(identidade.Id)));
    }
}
