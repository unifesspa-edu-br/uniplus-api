namespace Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>As quantidades de uma chamada; as que dependem do fim do envio vêm nulas enquanto ele está aberto.</summary>
internal sealed record Contagens(
    IReadOnlyList<AvaliacoesDaBanca> PorBanca, int? SemEnvio, AguardamEncaminhamentoDto? AguardamEncaminhamento);

/// <summary>Avaliações por banca, quem não concluiu o envio e quem ainda espera ir às bancas.</summary>
public sealed class ContagensDaChamada(
    IAvaliacoesDaConvocacaoRepository avaliacoes, EnvioDosConvocados envios, EncaminhamentoDosConvocados encaminhamentos)
{
    internal async Task<Result<Contagens>> ContarAsync(
        ChamadaLocalizada chamada, FormulariosDaChamada envio, CancellationToken cancellationToken)
    {
        IReadOnlySet<Guid>? semEnvio = await envios
            .SemEnvioAsync(chamada, envio, chamada.InscricoesConvocadas, cancellationToken).ConfigureAwait(false);
        Result<AguardamEncaminhamentoDto?> aguardam = await encaminhamentos.ContarAsync(chamada, semEnvio, cancellationToken).ConfigureAwait(false);
        if (aguardam.IsFailure) return Result<Contagens>.Failure(aguardam.Error!);

        IReadOnlyList<AvaliacoesDaBanca> porBanca = await avaliacoes.ContarPorBancaAsync(chamada.Avaliada, cancellationToken).ConfigureAwait(false);

        return Result<Contagens>.Success(new(porBanca, semEnvio?.Count, aguardam.Value));
    }
}
