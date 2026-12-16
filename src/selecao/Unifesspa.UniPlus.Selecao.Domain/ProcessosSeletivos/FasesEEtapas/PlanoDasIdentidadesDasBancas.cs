namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

internal static class PlanoDasIdentidadesDasBancas
{
    internal static void Retirar(IEnumerable<IdentidadeDaBanca> identidades, IReadOnlyList<BancaRetirada> retiradas, int numeroDaVersao)
    {
        foreach (BancaRetirada retirada in retiradas)
        {
            identidades.Single(identidade => identidade.Id == retirada.Id).RetirarNaVersao(numeroDaVersao);
        }
    }

    /// <summary>
    /// Ponto único da conciliação: cada produto cita a banca pela chave e recebe a identidade que a chave tem agora, ou nenhuma quando
    /// a banca foi retirada ou nunca existiu (a chave fica). Devolve a troca das identidades que saem e entram.
    /// </summary>
    internal static Troca<IdentidadeDaBanca> Conciliar(
        IEnumerable<IdentidadeDaBanca> atuais, IEnumerable<FaseCronograma> fases, IEnumerable<EtapaProcesso> etapas,
        ConferenciasDasBancasPorChave conferencias, LugarDaBanca? lugar = null)
    {
        FaseCronograma[] fasesLidas = [.. fases];
        EtapaProcesso[] etapasLidas = [.. etapas];
        ResolverProdutos(fasesLidas, etapasLidas, new BancasDoProcessoPorChave(Declaradas(fasesLidas, etapasLidas)));

        return Planejar(atuais, fasesLidas, etapasLidas, conferencias, lugar);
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
        fases.SelectMany(static fase => fase.BancasRequeridas).Select(static banca => IdentidadeDaBanca.Criar(banca.Id, banca.Chave, LugarDaBanca.Fase))
            .Concat(etapas.SelectMany(static etapa => etapa.Bancas).Select(static banca => IdentidadeDaBanca.Criar(banca.Id, banca.Chave, LugarDaBanca.Etapa)));

    internal static Troca<IdentidadeDaBanca> Planejar(
        IEnumerable<IdentidadeDaBanca> atuais, IEnumerable<FaseCronograma> fases, IEnumerable<EtapaProcesso> etapas,
        ConferenciasDasBancasPorChave conferencias, LugarDaBanca? lugar = null)
    {
        ArgumentNullException.ThrowIfNull(conferencias);
        IdentidadeDaBanca[] declaradas = [.. Declaradas(fases, etapas)];
        IdentidadeDaBanca[] existentes = [.. atuais.Where(static identidade => identidade.RetiradaNaVersao is null)];
        ConciliarConferencias(declaradas, existentes, conferencias, lugar);

        HashSet<Guid> idsDeclarados = [.. declaradas.Select(static identidade => identidade.Id)];
        HashSet<Guid> idsAtuais = [.. existentes.Select(static identidade => identidade.Id)];

        return Troca.Substituindo(existentes.Where(identidade => !idsDeclarados.Contains(identidade.Id)),
            declaradas.Where(identidade => !idsAtuais.Contains(identidade.Id)));
    }

    private static void ConciliarConferencias(IdentidadeDaBanca[] declaradas, IdentidadeDaBanca[] existentes,
        ConferenciasDasBancasPorChave conferencias, LugarDaBanca? lugar)
    {
        foreach (IdentidadeDaBanca declarada in declaradas.Where(identidade => lugar is null || identidade.Lugar == lugar))
        {
            ConferenciaDaBancaDeclarada? conferencia = conferencias.Buscar(declarada.Chave);
            if (conferencia is not null)
            {
                IdentidadeDaBanca? existente = existentes.FirstOrDefault(identidade => identidade.Id == declarada.Id);
                (existente ?? declarada).ConciliarDeclaracao(conferencia);
            }
        }
    }
}
