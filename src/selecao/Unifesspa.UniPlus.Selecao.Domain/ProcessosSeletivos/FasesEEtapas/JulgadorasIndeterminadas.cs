namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Quando não se sabe quem julga o recurso: a leitura do documento recusou parte do que decide isso, e a regra que o decidisse com
/// o que sobrou aprovaria ou recusaria por omissão. O item fica pendente, sem causa. Só entra o que o item lê: a fase não depende
/// das etapas quando o item aponta área do ENEM ou não tem tipo de decisão, e o alvo em item de avaliação lê só a etapa que o
/// contém.
/// </summary>
internal static class JulgadorasIndeterminadas
{
    /// <summary>As partes recusadas que impedem saber quem julga o recurso da fase.</summary>
    internal static IReadOnlyList<FaseOuEtapaCitada> DoRecursoDaFase(FaseDeclarada fase, EtapasDoProcesso etapas, ProcedimentoDeRecursoDeclarado? procedimento) =>
    [
        .. FaseComParteRecusada(fase) ? new[] { fase.Citada } : [],
        .. procedimento is not null ? EtapasQueAvaliamComParteRecusada(fase, etapas, procedimento.Alvo) : [],
    ];

    /// <summary>As partes recusadas que impedem saber quem julga o recurso da etapa.</summary>
    internal static IReadOnlyList<FaseOuEtapaCitada> DoRecursoDaEtapa(CronogramaDoProcesso cronograma, EtapaDeclarada etapa) =>
    [
        .. etapa.ParteRecusadaEm(EtapaDeclarada.ListaDasBancas) || etapa.ParteRecusadaEm(EtapaDeclarada.ListaDosRecursos) || etapa.TiposDeDecisaoRecusados
            ? new[] { etapa.Citada } : [],
        .. BancasDaFaseDaEtapaIncertas(cronograma, etapa),
    ];

    /// <summary>As fases cujas bancas podem julgar o recurso da etapa e não são conhecidas por inteiro.</summary>
    internal static IReadOnlyList<FaseOuEtapaCitada> BancasDaFaseDaEtapaIncertas(CronogramaDoProcesso cronograma, EtapaDeclarada etapa) =>
    [
        .. FaseDaEtapaPodeTerSidoRecusada(cronograma, etapa) ? cronograma.FasesRecusadasPelaLeitura : [],
        .. etapa.FaseCodigo is { } codigo ? new CronogramaDoProcesso([.. cronograma.FasesDeCodigo(codigo)])
            .FasesComParteRecusadaEm(FaseDeclarada.ListaDasBancasRequeridas) : [],
    ];

    private static bool FaseComParteRecusada(FaseDeclarada fase) =>
        fase.ParteRecusadaEm(FaseDeclarada.ListaDasBancasRequeridas)
        || fase.ParteRecusadaEm(FaseDeclarada.CampoDaRegraDeRecurso)
        || fase.ParteRecusadaEm(FaseDeclarada.ListaDosProcedimentosDeRecurso)
        || fase.TiposDeDecisaoRecusados;

    private static IReadOnlyList<FaseOuEtapaCitada> EtapasQueAvaliamComParteRecusada(FaseDeclarada fase, EtapasDoProcesso etapas, AlvoDoProcedimentoDeRecurso? alvo) => alvo switch
    {
        null => [.. etapas.EtapasRecusadasPelaLeitura, .. etapas.DaFase(fase).Where(static etapa => BancasRecusadas(etapa) || etapa.TiposDeDecisaoRecusados).Select(static etapa => etapa.Citada)],
        { Tipo: TipoDeAlvoDoProcedimentoDeRecurso.ItemDeAvaliacao } => EtapaDoAlvoComBancasRecusadas(etapas, alvo),
        _ => [],
    };

    private static IReadOnlyList<FaseOuEtapaCitada> EtapaDoAlvoComBancasRecusadas(EtapasDoProcesso etapas, AlvoDoProcedimentoDeRecurso alvo) =>
        etapas.Etapas.FirstOrDefault(etapa => etapa.ContemOAlvo(alvo)) is { } doAlvo
            ? BancasRecusadas(doAlvo) ? [doAlvo.Citada] : []
            : etapas.EtapasRecusadasPelaLeitura;

    private static bool BancasRecusadas(EtapaDeclarada etapa) => etapa.ParteRecusadaEm(EtapaDeclarada.ListaDasBancas);

    private static bool FaseDaEtapaPodeTerSidoRecusada(CronogramaDoProcesso cronograma, EtapaDeclarada etapa) =>
        cronograma.TemParteRecusadaNaListaDeFases
        && etapa.FaseCodigo is { } codigo
        && !cronograma.TemFaseDeCodigo(codigo);
}
