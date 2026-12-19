namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal static class BancaDaConsultaDoInep
{
    internal enum SituacaoDaBanca { Resolvida, Ambigua, SemBanca, Indeterminada }
    internal readonly record struct ResultadoDaBanca(SituacaoDaBanca Situacao, ChaveLocal? Chave, FaseDeclarada? Fase, EtapaDeclarada? Etapa, Guid Id = default)
    {
        internal bool NaEtapa => Etapa is not null;
    }

    internal static ResultadoDaBanca Resolver(EtapaDeclarada etapa, FaseDeclarada fase)
    {
        if (etapa.ParteRecusadaEm("faseCodigo") || etapa.ParteRecusadaEm(EtapaDeclarada.ListaDasBancas)
            || fase.ParteRecusadaEm(FaseDeclarada.ListaDasBancasRequeridas))
            return new(SituacaoDaBanca.Indeterminada, null, null, null);
        BancaDeclarada[] daEtapa = [.. Importadoras(etapa.Bancas.Declaradas)];
        BancaDeclarada[] daFase = [.. Importadoras(fase.Bancas.Declaradas)];
        int total = daEtapa.Length + daFase.Length;
        return total switch
        {
            0 => new(SituacaoDaBanca.SemBanca, null, null, null),
            > 1 => new(SituacaoDaBanca.Ambigua, null, null, null),
            _ when daEtapa.Length == 1 => new(SituacaoDaBanca.Resolvida, daEtapa[0].Chave, fase, etapa, daEtapa[0].Id),
            _ => new(SituacaoDaBanca.Resolvida, daFase[0].Chave, fase, null, daFase[0].Id),
        };
    }

    private static IEnumerable<BancaDeclarada> Importadoras(IEnumerable<BancaDeclarada> bancas) =>
        bancas.Where(static banca => banca.Tipo.Papel == PapelDaBanca.ImportaAsNotasDoInep);

    internal static IReadOnlyList<(ChaveLocal Banca, Guid BancaId, Guid Etapa)> EtapasAtendidas(CronogramaDoProcesso cronograma, EtapasDoProcesso etapas)
    {
        List<(ChaveLocal, Guid, Guid)> atendidas = [];
        foreach (EtapaDeclarada etapa in etapas.Etapas.Where(static e => e.NotaVemDoEnem))
        {
            FaseDeclarada? fase = FaseDaEtapa(etapa, cronograma);
            if (fase is not null && Resolver(etapa, fase) is { Situacao: SituacaoDaBanca.Resolvida, Chave: { } chave } resultado)
                atendidas.Add((chave, resultado.Id, etapa.Id));
        }
        return atendidas;
    }

    internal static Veredicto Conferir(CronogramaDoProcesso cronograma, EtapasDoProcesso etapas)
    {
        FaseOuEtapaCitada[] partes = [.. cronograma.FasesRecusadasPelaLeitura, .. etapas.EtapasRecusadasPelaLeitura,
            .. etapas.Etapas.Where(static etapa => etapa.NotaVemDoEnem).SelectMany(etapa => PartesRecusadas(etapa, cronograma))];
        bool faseAusente = etapas.Etapas.Any(etapa => etapa.NotaVemDoEnem && FaseDaEtapa(etapa, cronograma) is null);
        return new Veredicto([.. etapas.Etapas.SelectMany((etapa, posicao) => Causas(etapa, posicao, cronograma))], partes, faseAusente);
    }

    private static IEnumerable<FaseOuEtapaCitada> PartesRecusadas(EtapaDeclarada etapa, CronogramaDoProcesso cronograma)
    {
        FaseDeclarada? fase = FaseDaEtapa(etapa, cronograma);
        return [.. etapa.ParteRecusadaEm("faseCodigo") || etapa.ParteRecusadaEm(EtapaDeclarada.ListaDasBancas) ? new[] { etapa.Citada } : [],
            .. fase?.ParteRecusadaEm(FaseDeclarada.ListaDasBancasRequeridas) == true ? new[] { fase.Citada } : []];
    }

    private static FaseDeclarada? FaseDaEtapa(EtapaDeclarada etapa, CronogramaDoProcesso cronograma) =>
        cronograma.Fases.FirstOrDefault(fase => string.Equals(fase.Codigo, etapa.FaseCodigo, StringComparison.Ordinal));

    internal static FaseDeclarada? FaseDaBancaResolvida(EtapaDeclarada etapa, CronogramaDoProcesso cronograma)
    {
        FaseDeclarada? fase = FaseDaEtapa(etapa, cronograma);
        return fase is not null && Resolver(etapa, fase).Situacao == SituacaoDaBanca.Resolvida ? fase : null;
    }

    private static IEnumerable<FieldError> Causas(EtapaDeclarada etapa, int posicao, CronogramaDoProcesso cronograma)
    {
        FaseDeclarada? fase = FaseDaEtapa(etapa, cronograma);
        if (!etapa.NotaVemDoEnem || fase is null) return [];
        ResultadoDaBanca resultado = Resolver(etapa, fase);
        DomainError? erro = resultado.Situacao switch
        {
            SituacaoDaBanca.SemBanca => new(ProcessoSeletivoErrorCodes.NotaDoEnemSemBancaDeImportacao, "A etapa da nota do ENEM não tem a banca de importação das notas do INEP na etapa nem na fase dela. Acrescente essa banca."),
            SituacaoDaBanca.Ambigua => new(ProcessoSeletivoErrorCodes.BancaDaConsultaDoInepAmbigua, "Duas ou mais bancas de importação das notas do INEP servem à mesma etapa. Deixe uma."),
            _ => null,
        };
        return erro is null ? [] : [EtapasDoProcesso.NaEtapa(posicao, EtapaDeclarada.ListaDasBancas, erro)];
    }
}
