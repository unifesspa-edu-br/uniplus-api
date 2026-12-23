namespace Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O contexto em que a banca atua no ato: a versão da configuração que o rege, a fase com a unidade que a conduz
/// nessa versão e os vínculos da banca. A decisão de acesso e o ato leem a mesma versão, e quem grava a confronta com a
/// versão vigente depois de bloquear o processo.
/// </summary>
/// <param name="VersaoConfiguracaoId">A versão da configuração publicada vigente que resolveu a banca.</param>
/// <param name="Fase">A fase da banca e a unidade que a conduz na versão.</param>
/// <param name="Vinculos">A fase, a banca, quando a banca é de uma etapa, a etapa, e a versão em que o lugar da banca vale.</param>
public sealed record AtoAutorizadoDaBanca
{
    internal AtoAutorizadoDaBanca(Guid versaoConfiguracaoId, UnidadeDaFase fase, Guid tipoFaseOrigemId, VinculosDaBanca vinculos)
    {
        VersaoConfiguracaoId = versaoConfiguracaoId;
        Fase = fase;
        TipoFaseOrigemId = tipoFaseOrigemId;
        Vinculos = vinculos;
    }

    public Guid VersaoConfiguracaoId { get; }

    public UnidadeDaFase Fase { get; }

    /// <summary>O tipo da fase da banca, o mesmo em todas as versões, que identifica a fase onde o ato é gravado.</summary>
    public Guid TipoFaseOrigemId { get; }

    public VinculosDaBanca Vinculos { get; }

    /// <summary>De onde vem o ato, para quem o grava: a fase, a versão da configuração e a banca em que o acesso foi decidido.</summary>
    public OrigemDoAtoDaBanca Origem => new(TipoFaseOrigemId, VersaoConfiguracaoId, Vinculos.BancaId);

    /// <summary>
    /// A recusa de quem grava ou lê quando a versão vigente já não é a que autorizou o ato: uma retificação passou a vigorar
    /// depois da decisão de acesso, e a banca ou a unidade podem ser outras.
    /// </summary>
    internal static DomainError ConfiguracaoMudou { get; } = new(
        AtoDaBancaErrorCodes.ConfiguracaoMudou,
        "A configuração do processo mudou depois que o acesso foi conferido. Repita a operação.");

    internal DomainError? RecusaPorConfiguracaoAlterada(Guid versaoVigenteId) =>
        versaoVigenteId == VersaoConfiguracaoId ? null : ConfiguracaoMudou;

    internal static DomainError DesignacaoMudou { get; } = new(
        AtoDaBancaErrorCodes.DesignacaoMudou,
        "A designação na banca mudou antes de a operação ser registrada.");

    /// <summary>
    /// O recurso sobre o qual a permissão do ato se decide: a banca da fase, na unidade que conduz a fase, com a classe de
    /// proteção que a própria permissão declara.
    /// </summary>
    public Result<ResourceContext> Recurso(Guid processoId, ClassificacaoDeProtecao classe) =>
        AcessoAoProcesso.BancaDaFase(
            Fase, processoId, Vinculos.BancaId, classe, Vinculos.EtapaId, VersaoConfiguracaoId);

    /// <summary>
    /// A banca do ato para a etapa da nota, ou nulo quando a configuração não a resolve ou a fase não tem unidade.
    /// </summary>
    internal static AtoAutorizadoDaBanca? DaConsultaAoInep(ConfiguracaoVigente vigente, Guid etapaDaNotaId)
    {
        ArgumentNullException.ThrowIfNull(vigente);

        return DaConsultaAoInep(vigente.VersaoConfiguracaoId, vigente.Configuracao, etapaDaNotaId);
    }

    /// <summary>
    /// A banca do ato para a etapa da nota, na configuração já lida da versão dada.
    /// </summary>
    internal static AtoAutorizadoDaBanca? DaConsultaAoInep(
        Guid versaoConfiguracaoId, ConfiguracaoPublicada configuracao, Guid etapaDaNotaId)
    {
        ArgumentNullException.ThrowIfNull(configuracao);

        return ResolvedorDaBancaDaConsultaDoInep.Resolver(configuracao, etapaDaNotaId) is { } banca
            ? Montar(versaoConfiguracaoId, configuracao, banca.FaseId, banca.BancaId, banca.EtapaId)
            : null;
    }

    /// <summary>
    /// Os contextos elegíveis do processo para os atos do INEP, um por banca que alguma etapa da configuração aponta para
    /// consultar o INEP: onde a pessoa pode atuar, sem apontar edição, etapa ou ocorrência.
    /// </summary>
    internal static IReadOnlyList<AtoAutorizadoDaBanca> ContextosDaConsultaAoInep(ConfiguracaoVigente vigente)
    {
        ArgumentNullException.ThrowIfNull(vigente);

        return [.. ResolvedorDaBancaDaConsultaDoInep.DasFasesQueConsultamOInep(vigente.Configuracao)
            .Select(banca => Montar(vigente.VersaoConfiguracaoId, vigente.Configuracao, banca.FaseId, banca.BancaId, banca.EtapaId))
            .OfType<AtoAutorizadoDaBanca>()];
    }

    internal static AtoAutorizadoDaBanca? DaHomologacao(ConfiguracaoVigente vigente, Guid faseId, Guid bancaId)
    {
        ArgumentNullException.ThrowIfNull(vigente);
        return ContextosDaHomologacao(vigente).FirstOrDefault(ato => ato.Fase.FaseId == faseId && ato.Vinculos.BancaId == bancaId);
    }

    internal static IReadOnlyList<AtoAutorizadoDaBanca> ContextosDaHomologacao(ConfiguracaoVigente vigente)
    {
        ArgumentNullException.ThrowIfNull(vigente);
        ConfiguracaoPublicada configuracao = vigente.Configuracao;
        EtapasDoProcesso etapas = EtapasDoProcesso.Das(configuracao.Avaliacao.Etapas);
        return [.. configuracao.Cronograma.CronogramaFases.Where(static fase => fase.RegraDeHomologacao is not null)
            .SelectMany(fase => BancasDaHomologacao(vigente.VersaoConfiguracaoId, configuracao, fase, etapas))];
    }

    /// <summary>O ato da banca de recurso na fase, ou nulo quando a banca não julga recurso nela ou a fase não tem unidade.</summary>
    internal static AtoAutorizadoDaBanca? DoRecurso(ConfiguracaoVigente vigente, Guid faseId, Guid bancaId)
    {
        ArgumentNullException.ThrowIfNull(vigente);
        return ContextosDoRecurso(vigente).FirstOrDefault(ato => ato.Fase.FaseId == faseId && ato.Vinculos.BancaId == bancaId);
    }

    /// <summary>Os atos de julgamento de recurso, um por banca da configuração que julga o recurso de algum item.</summary>
    internal static IReadOnlyList<AtoAutorizadoDaBanca> ContextosDoRecurso(ConfiguracaoVigente vigente)
    {
        ArgumentNullException.ThrowIfNull(vigente);
        ConfiguracaoPublicada configuracao = vigente.Configuracao;
        IReadOnlyDictionary<Guid, AtuacaoEmBancaParalela.BancaResolvida> resolvidas = BancasResolvidasDaConfiguracao.Das(configuracao);
        return [.. IdsDasBancasQueJulgamRecurso(configuracao).Select(id => resolvidas.GetValueOrDefault(id))
            .OfType<AtuacaoEmBancaParalela.BancaResolvida>()
            .Select(banca => Montar(vigente.VersaoConfiguracaoId, configuracao, banca.FaseId, banca.BancaId, banca.EtapaId))
            .OfType<AtoAutorizadoDaBanca>()];
    }

    private static IEnumerable<Guid> IdsDasBancasQueJulgamRecurso(ConfiguracaoPublicada configuracao)
    {
        IReadOnlyList<FaseCronograma> fases = configuracao.Cronograma.CronogramaFases;
        IReadOnlyList<QuemJulgaORecurso.ItemJulgado> itens = QuemJulgaORecurso.Itens(
            CronogramaDoProcesso.Do(fases), EtapasDoProcesso.Das(configuracao.Avaliacao.Etapas));
        HashSet<ChaveLocal> chaves = QuemJulgaORecurso.BancasQueJulgam(itens).Select(static banca => banca.Chave).ToHashSet();
        return fases.SelectMany(static fase => fase.BancasRequeridas).Where(banca => chaves.Contains(banca.Chave)).Select(static banca => banca.Id)
            .Concat(configuracao.Avaliacao.Etapas.SelectMany(static etapa => etapa.Bancas)
                .Where(banca => chaves.Contains(banca.Chave)).Select(static banca => banca.Id))
            .Distinct();
    }

    private static IEnumerable<AtoAutorizadoDaBanca> BancasDaHomologacao(
        Guid versaoId, ConfiguracaoPublicada configuracao, FaseCronograma fase, EtapasDoProcesso etapas)
    {
        HashSet<ChaveLocal> chaves = ExigenciaDasBancasDaHomologacao.BancasDeHomologacaoDasInscricoes(fase.Declaracao(), etapas)
            .Select(static banca => banca.Chave).ToHashSet();
        IEnumerable<Guid> ids = fase.BancasRequeridas.Where(banca => chaves.Contains(banca.Chave)).Select(static banca => banca.Id)
            .Concat(configuracao.Avaliacao.Etapas.Where(etapa => string.Equals(etapa.FaseCodigo, fase.Codigo, StringComparison.Ordinal))
                .SelectMany(etapa => etapa.Bancas.Where(banca => chaves.Contains(banca.Chave)).Select(static banca => banca.Id)));
        return ids.Distinct().Select(id => BancasResolvidasDaConfiguracao.Das(configuracao).GetValueOrDefault(id))
            .Where(banca => banca is not null && banca.FaseId == fase.Id)
            .Select(banca => Montar(versaoId, configuracao, banca!.FaseId, banca.BancaId, banca.EtapaId))
            .OfType<AtoAutorizadoDaBanca>();
    }

    private static AtoAutorizadoDaBanca? Montar(Guid versaoConfiguracaoId, ConfiguracaoPublicada configuracao, Guid faseId, Guid bancaId, Guid? etapaId)
    {
        FaseCronograma? fase = configuracao.Cronograma.CronogramaFases.FirstOrDefault(candidata => candidata.Id == faseId);
        Result<VinculosDaBanca> vinculos = VinculosDaBanca.From(faseId, bancaId, etapaId, versaoConfiguracaoId);

        return fase?.UnidadeResponsavel?.OrigemId is { } unidadeId && vinculos.IsSuccess
            ? new(versaoConfiguracaoId, new UnidadeDaFase(faseId, unidadeId), fase.TipoFaseOrigemId, vinculos.Value!)
            : null;
    }
}
