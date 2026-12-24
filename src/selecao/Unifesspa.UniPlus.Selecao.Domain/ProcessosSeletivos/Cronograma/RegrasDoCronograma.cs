namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// As recusas de trocar o cronograma, na ordem em que orientam, e o plano. As fases
/// são casadas por <c>TipoFaseOrigemId</c>, a identidade estável de uma fase: <c>Ordem</c> é só
/// um atributo mutável dela, e casar por ela confundiria reordenar com trocar de fase.
/// </summary>
internal static class RegrasDoCronograma
{
    internal static Result<PlanoDoCronograma> Planejar(
        ConfiguracaoDeclarada configuracao,
        IReadOnlyList<FaseCronograma> fases,
        IReadOnlyList<ArestaPrecedencia> precedencias)
    {
        ArgumentNullException.ThrowIfNull(configuracao);

        IReadOnlyList<FieldError> causas = CausasDaSubstituicao(configuracao, fases, precedencias);

        return causas.Count == 0
            ? Result<PlanoDoCronograma>.Success(MontarPlano(configuracao, fases))
            : Result<PlanoDoCronograma>.ValidationFailure(causas);
    }

    // O período da etapa é conferido contra o conjunto candidato, não contra o agregado corrente: a etapa
    // cuja fase está saindo sai junto na poda e não entra na conta. A mudança casa as fases por origem, e o casamento lança com
    // origem repetida, que a estrutura já recusou: só ela deixa de ser avaliada. A precedência casa por código e não lê a origem
    // (a aresta de código ambíguo já fica suspensa na estrutura), e a ordem repetida é recusa do conjunto: as duas seguem avaliadas.
    private static IReadOnlyList<FieldError> CausasDaSubstituicao(
        ConfiguracaoDeclarada configuracao,
        IReadOnlyList<FaseCronograma> fases,
        IReadOnlyList<ArestaPrecedencia> precedencias)
    {
        CronogramaDoProcesso candidato = CronogramaDoProcesso.Do(fases);

        return
        [
            .. candidato.ConferirEstrutura(),
            .. candidato.OrigensUnicas ? CausasDaRecusa.Da(RecusaDaMudanca(configuracao, fases)) : [],
            .. candidato.ConferirPrecedencia(precedencias),
            .. EtapasNoCronograma.ConferirJanelaDasEtapas(candidato, EtapasDoProcesso.Das(configuracao.Avaliacao.Etapas)),
        ];
    }

    private static Dictionary<Guid, FaseCronograma> PorOrigem(IEnumerable<FaseCronograma> fases) =>
        fases.ToDictionary(static f => f.TipoFaseOrigemId);

    // As recusas do que muda em relação ao cronograma que o processo já tem, na ordem em que orientam; a precedência do cadastro vem depois.
    private static DomainError? RecusaDaMudanca(ConfiguracaoDeclarada configuracao, IReadOnlyList<FaseCronograma> fases)
    {
        Dictionary<Guid, FaseCronograma> antigasPorOrigem = PorOrigem(configuracao.Cronograma.CronogramaFases);
        Dictionary<Guid, FaseCronograma> novasPorOrigem = PorOrigem(fases);
        List<DocumentoExigido> documentosQueFicam = DocumentosQueFicam(configuracao, antigasPorOrigem, novasPorOrigem);

        return RecusaDaFaseQueSai(configuracao, antigasPorOrigem, novasPorOrigem, documentosQueFicam)
            ?? PermutacaoCiclicaDeOrdem.Recusa(antigasPorOrigem, novasPorOrigem);
    }

    // O documento exigido numa fase que também sai vai junto com ela, na poda; contá-lo como
    // referência viva recusaria uma remoção que o próprio comando resolve. Só quem fica reclama.
    private static List<DocumentoExigido> DocumentosQueFicam(
        ConfiguracaoDeclarada configuracao,
        Dictionary<Guid, FaseCronograma> antigasPorOrigem,
        Dictionary<Guid, FaseCronograma> novasPorOrigem)
    {
        HashSet<Guid> fasesQueFicam = [.. antigasPorOrigem.Values
            .Where(f => novasPorOrigem.ContainsKey(f.TipoFaseOrigemId))
            .Select(f => f.Id)];

        return [.. configuracao.Exigencias.DocumentosExigidos.Where(d => fasesQueFicam.Contains(d.ExigidoNaFaseId))];
    }

    internal static void AplicarUnidadesVivas(
        IEnumerable<FaseCronograma> fases, IEnumerable<EtapaProcesso> etapas, IReadOnlyDictionary<Guid, UnidadeResponsavelSnapshot> vivas)
    {
        ArgumentNullException.ThrowIfNull(vivas);

        foreach (FaseCronograma fase in fases)
        {
            if (Viva(fase.UnidadeResponsavel, vivas) is { } viva) fase.RecopiarUnidadeResponsavel(viva);
        }

        foreach (EtapaProcesso etapa in etapas)
        {
            if (Viva(etapa.UnidadeDasBancas, vivas) is { } viva) etapa.RecopiarUnidadeDasBancas(viva);
        }
    }

    private static UnidadeResponsavelSnapshot? Viva(UnidadeResponsavelSnapshot? copia, IReadOnlyDictionary<Guid, UnidadeResponsavelSnapshot> vivas) =>
        copia is null ? null : vivas.GetValueOrDefault(copia.OrigemId);

    private static PlanoDoCronograma MontarPlano(ConfiguracaoDeclarada configuracao, IReadOnlyList<FaseCronograma> fases)
    {
        Dictionary<Guid, FaseCronograma> antigasPorOrigem = PorOrigem(configuracao.Cronograma.CronogramaFases);
        Dictionary<Guid, FaseCronograma> novasPorOrigem = PorOrigem(fases);
        List<(FaseCronograma Existente, FaseCronograma Nova)> retidas =
            [.. fases.Where(f => antigasPorOrigem.ContainsKey(f.TipoFaseOrigemId)).Select(f => (antigasPorOrigem[f.TipoFaseOrigemId], f))];
        List<FaseCronograma> resultantes = [.. fases.Select(f => antigasPorOrigem.GetValueOrDefault(f.TipoFaseOrigemId) ?? f)];
        List<FaseCronograma> removidas = [.. antigasPorOrigem.Values.Where(f => !novasPorOrigem.ContainsKey(f.TipoFaseOrigemId))];
        AjustarReferencias(fases, antigasPorOrigem);
        MudancaDaConfiguracao poda = PodaDoCronograma.Planejar(configuracao, removidas);
        return new PlanoDoCronograma(retidas, poda with { CronogramaFases = Troca.Substituindo(configuracao.Cronograma.CronogramaFases, resultantes) });
    }

    private static void AjustarReferencias(IReadOnlyList<FaseCronograma> fases, Dictionary<Guid, FaseCronograma> antigas)
    {
        Dictionary<Guid, Guid> ids = fases.ToDictionary(f => f.Id, f => antigas.GetValueOrDefault(f.TipoFaseOrigemId)?.Id ?? f.Id);
        foreach (FaseCronograma fase in fases)
        {
            if (fase.ReferenciaTemporalDosDados is { FaseId: { } id } referencia && ids.TryGetValue(id, out Guid mantido))
            {
                fase.DefinirReferenciaTemporalDosDados(ReferenciaTemporalDados.Criar(referencia.Tipo, referencia.Data, mantido).Value);
            }
        }
    }

    private static DomainError? RecusaDaFaseQueSai(
        ConfiguracaoDeclarada configuracao,
        Dictionary<Guid, FaseCronograma> antigasPorOrigem,
        Dictionary<Guid, FaseCronograma> novasPorOrigem,
        List<DocumentoExigido> documentosQueFicam) =>
        antigasPorOrigem.Values
            .Where(antiga => !novasPorOrigem.ContainsKey(antiga.TipoFaseOrigemId))
            .Select(antiga => RecusaDaFaseRemovida(configuracao, antiga, documentosQueFicam))
            .FirstOrDefault(static recusa => recusa is not null);

    // A exigência declarada na fase removida sai junto, na poda. A referência do prazo de emissão ou da
    // validade é outra coisa: quem a declara é uma exigência de outra fase, que só usa esta como marco
    // temporal, e apagá-la por tabela seria remover configuração alheia. A etapa e o formulário da fase
    // também só saem se ninguém de fora depende deles.
    private static DomainError? RecusaDaFaseRemovida(ConfiguracaoDeclarada configuracao, FaseCronograma antiga, List<DocumentoExigido> documentosQueFicam) =>
        FaseUsadaComoReferenciaPorOutraExigencia(antiga, documentosQueFicam)
        ?? EtapaDaFaseReferenciadaPelaClassificacao(configuracao, antiga)
        ?? FormularioRespondidoNaFase(configuracao, antiga);

    private static DomainError? FaseUsadaComoReferenciaPorOutraExigencia(FaseCronograma antiga, List<DocumentoExigido> documentosQueFicam) =>
        documentosQueFicam
            .Select(documento => (Documento: documento, Campo: DatasDeReferenciaNoCronograma.CampoQueUsaAFase(documento, antiga.Id)))
            .FirstOrDefault(static usada => usada.Campo is not null) is { Campo: { } campo } usadaPorOutra
            ? new DomainError(
                "FaseCronograma.ReferenciadaPorExigenciaViva",
                $"A fase {antiga.Citacao} (ordem {antiga.Ordem}) está sendo removida do cronograma, mas o documento '{usadaPorOutra.Documento.TipoDocumentoNome}', exigido em outra fase, usa a data dela como referência {campo}. Grave primeiro a troca da referência {campo} e depois remova a fase.")
            : null;

    private static DomainError? EtapaDaFaseReferenciadaPelaClassificacao(ConfiguracaoDeclarada configuracao, FaseCronograma antiga) =>
        configuracao.Avaliacao.Etapas.FirstOrDefault(e =>
            string.Equals(e.FaseCodigo, antiga.Codigo, StringComparison.Ordinal)
            && RegrasDasEtapas.EtapaReferenciadaPorClassificacaoOuDesempate(configuracao, e.Id)) is { } etapaReferenciada
            ? new DomainError(
                "FaseCronograma.EtapaDaFaseReferenciada",
                $"A fase {antiga.Citacao} (ordem {antiga.Ordem}) está sendo removida, mas a etapa '{etapaReferenciada.Nome}' que acontece nela é referenciada por um critério de desempate ou por uma regra de eliminação — reconfigure a classificação antes.")
            : null;

    private static DomainError? FormularioRespondidoNaFase(ConfiguracaoDeclarada configuracao, FaseCronograma antiga) =>
        configuracao.Coleta.Formularios.FirstOrDefault(f => f.FaseId == antiga.Id) is { } formularioDaFase
            ? new DomainError(
                FormularioProcessoErrorCodes.FaseReferenciadaPorFormulario,
                $"A fase {antiga.Citacao} (ordem {antiga.Ordem}) está sendo removida, mas o formulário de {formularioDaFase.Codigo.Valor} é respondido nela — troque a fase do formulário antes.")
            : null;
}
