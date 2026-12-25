namespace Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using AtuacaoDeTitular = Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas.AtuacaoEmBancaParalela.AtuacaoDeTitular;
using BancaResolvida = Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas.AtuacaoEmBancaParalela.BancaResolvida;

/// <summary>
/// A versão publicada vigente do processo, as bancas que ela declara e as que a unidade cadastrou ao lado delas, achadas pelo
/// identificador, e a unidade que conduz cada fase, lida da mesma versão: a banca e a unidade dela nunca vêm de leituras diferentes.
/// </summary>
internal sealed record BancasPublicadas(
    Guid VersaoConfiguracaoId,
    BancasResolvidasDaConfiguracao Bancas,
    IReadOnlyDictionary<Guid, UnidadeDaFase> UnidadesDasFases)
{
    /// <summary>A fase da banca e a unidade que a conduz, ou nulo quando a fase não tem unidade na versão.</summary>
    internal UnidadeDaFase? DaBanca(BancaResolvida banca)
    {
        ArgumentNullException.ThrowIfNull(banca);

        return UnidadeQueCuidaDasBancas.Da(banca.FaseId, UnidadesDasFases.GetValueOrDefault(banca.FaseId)?.UnidadeId, DeclaradaNaEtapa(banca.EtapaId));
    }

    /// <summary>A unidade que cada etapa declara para as bancas dela, pelo identificador da etapa; a etapa sem declaração não aparece.</summary>
    internal required IReadOnlyDictionary<Guid, UnidadeResponsavelSnapshot> UnidadesDeclaradasNasEtapas { get; init; }

    /// <summary>As atuações lidas com a banca resolvida; a de banca que não é da configuração fica de fora.</summary>
    internal IEnumerable<AtuacaoDeTitular> Resolver(IEnumerable<AtuacaoDeTitularEmBanca> lidas) =>
        lidas.Select(lida => Bancas.AtuacaoNaBanca(lida.Atuacao) is { } atuacao ? new AtuacaoDeTitular(lida.Pessoa, atuacao) : null)
            .OfType<AtuacaoDeTitular>();

    private Guid? DeclaradaNaEtapa(Guid? etapaId) =>
        etapaId is { } etapa ? UnidadesDeclaradasNasEtapas.GetValueOrDefault(etapa)?.OrigemId : null;
}

/// <summary>Lê, uma vez, a versão publicada vigente do processo e as bancas dela, com as que a unidade cadastrou.</summary>
internal static class BancasPublicadasDoProcesso
{
    /// <summary>As bancas publicadas, ou nulo quando o processo não tem versão publicada vigente.</summary>
    internal static async Task<Result<BancasPublicadas?>> LerAsync(IProcessoSeletivoRepository processos,
        IRegistroCodecsEnvelope codecs, Guid processoId, CancellationToken cancellationToken)
    {
        VersaoConfiguracao? versao = await processos.ObterVersaoAtualAsync(processoId, cancellationToken).ConfigureAwait(false);
        if (versao is null) { return Result<BancasPublicadas?>.Success(null); }
        Result<EnvelopeReidratado> versaoReidratada = codecs.Reidratar(versao);
        if (versaoReidratada.IsFailure) { return Result<BancasPublicadas?>.Failure(versaoReidratada.Error!); }

        ConfiguracaoPublicada configuracao = versaoReidratada.Value!.Configuracao;
        (await BancasDaUnidade.LerAsync(processos, processoId, cancellationToken).ConfigureAwait(false)).AcrescentarA(configuracao);
        return Result<BancasPublicadas?>.Success(Montar(versao, configuracao));
    }

    private static BancasPublicadas Montar(VersaoConfiguracao versao, ConfiguracaoPublicada configuracao) =>
        new(versao.Id, BancasResolvidasDaConfiguracao.Das(configuracao), UnidadesDasFases(configuracao))
        {
            UnidadesDeclaradasNasEtapas = UnidadesDeclaradasNasEtapas(configuracao),
        };

    private static Dictionary<Guid, UnidadeResponsavelSnapshot> UnidadesDeclaradasNasEtapas(ConfiguracaoPublicada configuracao) =>
        configuracao.Avaliacao.Etapas
            .Where(static etapa => etapa.UnidadeDasBancas is not null)
            .ToDictionary(static etapa => etapa.Id, static etapa => etapa.UnidadeDasBancas!);

    private static Dictionary<Guid, UnidadeDaFase> UnidadesDasFases(ConfiguracaoPublicada configuracao) =>
        configuracao.Cronograma.CronogramaFases
            .Where(static fase => fase.UnidadeResponsavel is not null)
            .ToDictionary(static fase => fase.Id, static fase => new UnidadeDaFase(fase.Id, fase.UnidadeResponsavel!.OrigemId));
}
