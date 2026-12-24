namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>As análises com bancas que a versão vigente do edital declara. Quem chama já decidiu o acesso.</summary>
public sealed class AnalisesNaVersaoVigente(ConfiguracaoVigenteDoProcesso configuracaoVigente, TimeProvider relogio)
{
    /// <summary>As análises da fase e das etapas dela.</summary>
    /// <returns>Falha com o não encontrado do processo quando a versão vigente não tem a fase.</returns>
    internal async Task<Result<IReadOnlyList<AnaliseComBancas>>> DaFaseAsync(Guid processoId, Guid faseId, CancellationToken cancellationToken)
    {
        Result<ConfiguracaoVigente> vigente = await LerAsync(processoId, cancellationToken).ConfigureAwait(false);
        if (vigente.IsFailure)
        {
            return Result<IReadOnlyList<AnaliseComBancas>>.Failure(vigente.Error!);
        }

        return Analises(vigente.Value!.Configuracao, faseId) is { } analises
            ? Result<IReadOnlyList<AnaliseComBancas>>.Success(analises)
            : Result<IReadOnlyList<AnaliseComBancas>>.Failure(AcessoAoProcesso.NaoEncontrado());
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
