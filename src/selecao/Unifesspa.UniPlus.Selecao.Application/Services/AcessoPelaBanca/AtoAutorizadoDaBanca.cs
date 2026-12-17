namespace Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O contexto em que a banca atua no ato do INEP: a versão da configuração que o rege, a fase com a unidade que a conduz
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

    /// <summary>
    /// O recurso sobre o qual a permissão do ato se decide: a banca da fase, na unidade que conduz a fase, com a classe de
    /// proteção que a própria permissão declara.
    /// </summary>
    public Result<ResourceContext> Recurso(Guid processoId, ClassificacaoDeProtecao classe) =>
        AcessoAoProcesso.BancaDaFase(
            Fase, processoId, Vinculos.BancaId, classe, Vinculos.EtapaId, VersaoConfiguracaoId);

    /// <summary>
    /// A banca do ato para a etapa da nota e a edição, ou nulo quando a configuração não a resolve: nenhuma fase, mais de
    /// uma fase ou mais de uma banca possível, fase sem unidade.
    /// </summary>
    internal static AtoAutorizadoDaBanca? DaConsultaAoInep(ConfiguracaoVigente vigente, Guid etapaDaNotaId, string edicaoCodigo)
    {
        ArgumentNullException.ThrowIfNull(vigente);

        return DaConsultaAoInep(vigente.VersaoConfiguracaoId, vigente.Configuracao, etapaDaNotaId, edicaoCodigo);
    }

    /// <summary>
    /// A banca do ato para a etapa da nota e a edição, na configuração já lida da versão dada: para quem decide várias edições
    /// sobre uma só leitura da versão vigente.
    /// </summary>
    internal static AtoAutorizadoDaBanca? DaConsultaAoInep(
        Guid versaoConfiguracaoId, ConfiguracaoPublicada configuracao, Guid etapaDaNotaId, string edicaoCodigo)
    {
        ArgumentNullException.ThrowIfNull(configuracao);

        return ResolvedorDaBancaDaConsultaDoInep.Resolver(configuracao, etapaDaNotaId, edicaoCodigo) is { } banca
            ? Montar(versaoConfiguracaoId, configuracao, banca)
            : null;
    }

    /// <summary>
    /// Os contextos elegíveis do processo para os atos do INEP, um por banca que alguma fase da configuração aponta para
    /// consultar o INEP: onde a pessoa pode atuar, sem apontar edição, etapa ou ocorrência.
    /// </summary>
    internal static IReadOnlyList<AtoAutorizadoDaBanca> ContextosDaConsultaAoInep(ConfiguracaoVigente vigente)
    {
        ArgumentNullException.ThrowIfNull(vigente);

        return [.. ResolvedorDaBancaDaConsultaDoInep.DasFasesQueConsultamOInep(vigente.Configuracao)
            .Select(banca => Montar(vigente.VersaoConfiguracaoId, vigente.Configuracao, banca))
            .OfType<AtoAutorizadoDaBanca>()];
    }

    private static AtoAutorizadoDaBanca? Montar(Guid versaoConfiguracaoId, ConfiguracaoPublicada configuracao, BancaDaConsultaDoInepResolvida banca)
    {
        FaseCronograma? fase = configuracao.Cronograma.CronogramaFases.FirstOrDefault(candidata => candidata.Id == banca.FaseId);
        Result<VinculosDaBanca> vinculos = VinculosDaBanca.From(banca.FaseId, banca.BancaId, banca.EtapaId, versaoConfiguracaoId);

        return fase?.UnidadeResponsavel?.OrigemId is { } unidadeId && vinculos.IsSuccess
            ? new(versaoConfiguracaoId, new UnidadeDaFase(banca.FaseId, unidadeId), fase.TipoFaseOrigemId, vinculos.Value!)
            : null;
    }
}
