namespace Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using BancaResolvida = Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas.AtuacaoEmBancaParalela.BancaResolvida;

/// <summary>
/// A versão publicada vigente do processo, as bancas que ela declara, achadas pelo identificador, e a unidade que conduz cada
/// fase, lida da mesma versão: a banca e a unidade dela nunca vêm de leituras diferentes.
/// </summary>
internal sealed record BancasPublicadas(
    Guid VersaoConfiguracaoId,
    IReadOnlyDictionary<Guid, BancaResolvida> Bancas,
    IReadOnlyDictionary<Guid, UnidadeDaFase> UnidadesDasFases)
{
    internal BancaResolvida? Da(Guid bancaId) => Bancas.GetValueOrDefault(bancaId);

    /// <summary>A fase da banca e a unidade que a conduz, ou nulo quando a fase não tem unidade na versão.</summary>
    internal UnidadeDaFase? DaBanca(BancaResolvida banca)
    {
        ArgumentNullException.ThrowIfNull(banca);

        return UnidadesDasFases.GetValueOrDefault(banca.FaseId);
    }
}

/// <summary>Lê, uma vez, a versão publicada vigente do processo e as bancas declaradas nela.</summary>
internal static class BancasPublicadasDoProcesso
{
    /// <summary>As bancas publicadas, ou nulo quando o processo não tem versão publicada vigente.</summary>
    internal static async Task<Result<BancasPublicadas?>> LerAsync(IProcessoSeletivoRepository processos,
        IRegistroCodecsEnvelope codecs, Guid processoId, CancellationToken cancellationToken)
    {
        VersaoConfiguracao? versao = await processos.ObterVersaoAtualAsync(processoId, cancellationToken).ConfigureAwait(false);
        if (versao is null) { return Result<BancasPublicadas?>.Success(null); }
        Result<EnvelopeReidratado> versaoReidratada = codecs.Reidratar(versao);
        return versaoReidratada.IsFailure
            ? Result<BancasPublicadas?>.Failure(versaoReidratada.Error!)
            : Result<BancasPublicadas?>.Success(Montar(versao, versaoReidratada.Value!.Configuracao));
    }

    private static BancasPublicadas Montar(VersaoConfiguracao versao, ConfiguracaoPublicada configuracao) =>
        new(versao.Id, BancasResolvidasDaConfiguracao.Das(configuracao), UnidadesDasFases(configuracao));

    private static Dictionary<Guid, UnidadeDaFase> UnidadesDasFases(ConfiguracaoPublicada configuracao) =>
        configuracao.Cronograma.CronogramaFases
            .Where(static fase => fase.UnidadeResponsavel is not null)
            .ToDictionary(static fase => fase.Id, static fase => new UnidadeDaFase(fase.Id, fase.UnidadeResponsavel!.OrigemId));
}
