namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>As análises com bancas que a versão vigente do edital declara. Não decide o acesso.</summary>
public sealed class AnalisesNaVersaoVigente(ConfiguracaoVigenteDoProcesso configuracaoVigente, TimeProvider relogio)
{
    /// <summary>
    /// Todas as análises com bancas da fase, cada uma com a unidade que cuida das bancas dela. As duas saem da mesma leitura.
    /// </summary>
    /// <returns>Nulo quando o processo não tem versão vigente ou ela não tem a fase.</returns>
    /// <exception cref="InvalidOperationException">A configuração vigente existe e não pôde ser lida.</exception>
    internal async Task<AnalisesDaFasePorUnidade?> PorUnidadeAsync(Guid processoId, Guid faseId, CancellationToken cancellationToken)
    {
        ConfiguracaoPublicada? configuracao = await PublicadaAsync(processoId, cancellationToken).ConfigureAwait(false);
        return configuracao?.Cronograma.CronogramaFases.FirstOrDefault(fase => fase.Id == faseId) is { } fase
            ? AnalisesDaFasePorUnidade.Da(fase, configuracao)
            : null;
    }

    /// <summary>Todas as análises com bancas de todas as fases, da mesma leitura.</summary>
    /// <returns>Nulo quando o processo não tem versão vigente.</returns>
    /// <exception cref="InvalidOperationException">A configuração vigente existe e não pôde ser lida.</exception>
    internal async Task<AnalisesDoProcessoPorUnidade?> DoProcessoAsync(Guid processoId, CancellationToken cancellationToken) =>
        await PublicadaAsync(processoId, cancellationToken).ConfigureAwait(false) is { } configuracao
            ? AnalisesDoProcessoPorUnidade.Da(configuracao)
            : null;

    private async Task<ConfiguracaoPublicada?> PublicadaAsync(Guid processoId, CancellationToken cancellationToken)
    {
        Result<ConfiguracaoVigente> vigente = await LerAsync(processoId, cancellationToken).ConfigureAwait(false);
        if (vigente.IsSuccess)
        {
            return vigente.Value!.Configuracao;
        }

        return ResolvedorDoAtoDaBancaDoInep.EhProcessoSemConfiguracaoVigente(vigente.Error!)
            ? null : throw ResolvedorDoAtoDaBancaDoInep.FalhaDeLeitura(vigente.Error!);
    }

    /// <summary>A análise que a banca identifica no lugar pedido.</summary>
    /// <returns>Falha com o não encontrado da banca quando ela não está no lugar ou não é a primeira da análise.</returns>
    internal async Task<Result<AnaliseComBancas>> DaBancaAsync(LugarDaAnalise lugar, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(lugar);
        Result<ConfiguracaoVigente> vigente = await LerAsync(lugar.ProcessoId, cancellationToken).ConfigureAwait(false);
        if (vigente.IsFailure)
        {
            return Result<AnaliseComBancas>.Failure(vigente.Error!);
        }

        AnaliseComBancas? analise = Analises(vigente.Value!.Configuracao, lugar.FaseId)?
            .FirstOrDefault(item => item.EtapaId == lugar.EtapaId && item.PrimeiraBancaId == lugar.BancaDeclaradaId);
        return analise is null
            ? Result<AnaliseComBancas>.Failure(ComposicaoDaBancaErrors.ComposicaoNaoEncontrada(lugar.BancaDeclaradaId))
            : Result<AnaliseComBancas>.Success(analise);
    }

    private Task<Result<ConfiguracaoVigente>> LerAsync(Guid processoId, CancellationToken cancellationToken) =>
        configuracaoVigente.LerAsync(processoId, relogio.GetUtcNow(), cancellationToken);

    private static IReadOnlyList<AnaliseComBancas>? Analises(ConfiguracaoPublicada configuracao, Guid faseId) =>
        configuracao.Cronograma.CronogramaFases.FirstOrDefault(fase => fase.Id == faseId) is { } fase
            ? AnaliseComBancas.Da(fase, configuracao)
            : null;
}
