namespace Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.Portarias;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using AtuacaoDeTitular = Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas.AtuacaoEmBancaParalela.AtuacaoDeTitular;
using BancaResolvida = Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas.AtuacaoEmBancaParalela.BancaResolvida;

/// <summary>
/// A versão publicada vigente do processo, as bancas que ela declara e as que a unidade cadastrou ao lado delas, achadas pelo
/// identificador, e a análise de cada uma, tudo da mesma leitura.
/// </summary>
internal sealed record BancasPublicadas(
    Guid VersaoConfiguracaoId,
    BancasResolvidasDaConfiguracao Bancas)
{
    internal required IReadOnlyDictionary<Guid, Guid> AnalisesDasBancas { get; init; }
    internal IReadOnlyList<AnaliseDoProcesso> Analises { get; init; } = [];
    /// <summary>As análises da versão vigente com os dados das suas bancas.</summary>
    internal IReadOnlyList<AnaliseComBancas> AnalisesComBancas { get; init; } = [];

    /// <summary>A análise da banca, identificada pela primeira banca declarada dela; vazia quando a banca não é de análise.</summary>
    internal Guid AnaliseDaBanca(Guid bancaId) => AnalisesDasBancas.GetValueOrDefault(bancaId);

    /// <summary>As atuações lidas com a banca resolvida; a de banca que não é da configuração fica de fora.</summary>
    internal IEnumerable<AtuacaoDeTitular> Resolver(IEnumerable<AtuacaoDeTitularEmBanca> lidas) =>
        lidas.Select(lida => Bancas.AtuacaoNaBanca(lida.Atuacao) is { } atuacao ? new AtuacaoDeTitular(lida.Pessoa, atuacao) : null)
            .OfType<AtuacaoDeTitular>();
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

    private static BancasPublicadas Montar(VersaoConfiguracao versao, ConfiguracaoPublicada configuracao)
    {
        List<AnaliseDoProcesso> analises = AcessoAsPortarias.DaConfiguracao(configuracao);
        Dictionary<Guid, Guid> mapa = analises.SelectMany(static analise => analise.Bancas.Select(banca => (banca, analise.AnaliseId)))
            .DistinctBy(static par => par.banca).ToDictionary(static par => par.banca, static par => par.AnaliseId);
        return new(versao.Id, BancasResolvidasDaConfiguracao.Das(configuracao))
        {
            AnalisesDasBancas = mapa,
            Analises = analises,
            AnalisesComBancas = [.. configuracao.Cronograma.CronogramaFases.SelectMany(fase => AnaliseComBancas.Da(fase, configuracao))],
        };
    }
}
