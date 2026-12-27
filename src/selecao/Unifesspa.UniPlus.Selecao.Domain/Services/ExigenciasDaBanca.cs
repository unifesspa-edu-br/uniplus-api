namespace Unifesspa.UniPlus.Selecao.Domain.Services;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// As exigências cujos documentos uma banca abre, na versão da configuração informada: as da etapa dela, que ela decide, e, na análise
/// documental, os demais documentos da habilitação, que ela abre só para conferir.
/// </summary>
internal sealed class ExigenciasDaBanca
{
    private ExigenciasDaBanca(IReadOnlySet<Guid> daEtapa, IReadOnlySet<Guid> soParaConferir) =>
        (DaEtapa, SoParaConferir) = (daEtapa, soParaConferir);

    /// <summary>Nenhuma exigência, para quem não lê documento.</summary>
    internal static ExigenciasDaBanca Nenhuma { get; } = new(new HashSet<Guid>(), new HashSet<Guid>());

    /// <summary>As exigências da etapa da banca (<c>DocumentoExigido.Id</c>).</summary>
    internal IReadOnlySet<Guid> DaEtapa { get; }

    /// <summary>
    /// Na análise documental, as exigências da fase da etapa e as que a pré-análise confere que não são da etapa da banca, tenham outra etapa
    /// ou nenhuma. A banca as abre para conferir se o documento é o pedido, sem decidir sobre ele, e vê o dado que o fez ser exigido.
    /// </summary>
    internal IReadOnlySet<Guid> SoParaConferir { get; }

    /// <summary>
    /// Se a banca vê o CPF, da pessoa candidata ou de outra, os dados de cada pessoa da família e as respostas que dispensaram documentos: a
    /// que analisa os documentos da habilitação e a que os confere antes dela, na pré-análise.
    /// </summary>
    internal bool MostraCpfEFamilia { get; private init; }

    /// <summary>
    /// No recurso, o CPF e o nome de quem é da família vão só à banca que julga a análise documental, a que confere esses dados
    /// com o documento enviado, como no cadastro aberto (ADR-0153, emenda de 2026-12-24).
    /// </summary>
    internal static bool MostraCpfEFamiliaNoRecurso(TipoMotivoDeDecisao tipo) => tipo == TipoMotivoDeDecisao.AnaliseDocumental;

    internal static ExigenciasDaBanca De(ConfiguracaoPublicada configuracao, BancaDaEtapa banca)
    {
        bool analisaDocumentos = banca.Tipo.AvaliaODecisao(TipoMotivoDeDecisao.AnaliseDocumental);
        bool mostraCpfEFamilia = analisaDocumentos || banca.Tipo.Papel == PapelDaBanca.ConfereEPedeReenvio;

        // Pré-análise, heteroidentificação e biopsicossocial abrem só os da própria etapa: os demais da habilitação não lhes cabem.
        if (!analisaDocumentos) return SoDaEtapa(configuracao, banca.EtapaProcessoId, mostraCpfEFamilia);

        HashSet<Guid> daEtapa = DadosQueAEtapaAnalisa.ExigenciasDaEtapa(configuracao, banca.EtapaProcessoId);
        EtapaProcesso etapa = configuracao.Avaliacao.Etapas.Single(candidata => candidata.Id == banca.EtapaProcessoId);
        return new(daEtapa, DaFaseDaEtapa(configuracao, etapa).Union(DaPreAnalise(configuracao, etapa)).Except(daEtapa).ToHashSet())
        {
            MostraCpfEFamilia = mostraCpfEFamilia,
        };
    }

    /// <summary>Só as exigências da etapa, para a banca que não confere os demais documentos da habilitação.</summary>
    internal static ExigenciasDaBanca SoDaEtapa(ConfiguracaoPublicada configuracao, Guid etapaId, bool mostraCpfEFamilia = false) =>
        new(DadosQueAEtapaAnalisa.ExigenciasDaEtapa(configuracao, etapaId), new HashSet<Guid>()) { MostraCpfEFamilia = mostraCpfEFamilia };

    /// <summary>Se a banca abre o documento da exigência, para decidir ou só para conferir.</summary>
    internal bool Abre(Guid exigenciaId) => DaEtapa.Contains(exigenciaId) || SoParaConferir.Contains(exigenciaId);

    // O que a pessoa enviou na habilitação, com ou sem pré-análise.
    private static IEnumerable<Guid> DaFaseDaEtapa(ConfiguracaoPublicada configuracao, EtapaProcesso etapa)
    {
        if (configuracao.Cronograma.CronogramaFases.FaseDaEtapa(etapa) is not { } fase)
        {
            return [];
        }

        Func<DocumentoExigido, bool> emRecurso = DadosQueAEtapaAnalisa.PedidaEmRecurso(configuracao);
        return configuracao.Exigencias.DocumentosExigidos
            .Where(exigencia => exigencia.ExigidoNaFaseId == fase.Id && !emRecurso(exigencia))
            .Select(static exigencia => exigencia.Id);
    }

    // A produtora da pré-análise pode ser de outra fase, e o que ela recebeu também se confere.
    private static HashSet<Guid> DaPreAnalise(ConfiguracaoPublicada configuracao, EtapaProcesso etapa) =>
        configuracao.Avaliacao.Etapas.FirstOrDefault(outra =>
            string.Equals(outra.Chave.Valor, etapa.EtapaDePreAnaliseChave, StringComparison.Ordinal)) is { } preAnalise
            ? DadosQueAEtapaAnalisa.ExigenciasDaEtapa(configuracao, preAnalise.Id)
            : [];
}
