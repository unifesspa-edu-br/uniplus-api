namespace Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Kernel.Tempo;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// Lê o período de envio de uma convocação, o da chamada e o dos formulários obrigatórios dela, e diz a partir de que dia o cadastro
/// pode ser analisado: enquanto a pessoa convocada pode mudar o que enviou, não há parecer.
/// </summary>
public sealed class InicioDaAnaliseDaConvocacao(IConvocacaoReader convocacoes, IProcessoSeletivoRepository processos,
    IRegistroCodecsEnvelope registroCodecs, IResolvedorFusoInstitucional fuso)
{
    /// <summary>Falha quando a versão da chamada ou o fuso não podem ser lidos: nunca se libera a análise sem saber o prazo.</summary>
    internal async Task<Result<InicioDaAnalise>> LerAsync(
        EncaminhamentoDaConvocacao encaminhamento, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        Result<ConvocacaoDaPessoa> convocacao = await ConvocacaoAsync(encaminhamento, cancellationToken).ConfigureAwait(false);
        return convocacao.IsFailure
            ? Result<InicioDaAnalise>.Failure(convocacao.Error!)
            : NoFusoInstitucional(convocacao.Value!.FimDoEnvio(), instante);
    }

    private async Task<Result<ConvocacaoDaPessoa>> ConvocacaoAsync(
        EncaminhamentoDaConvocacao encaminhamento, CancellationToken cancellationToken)
    {
        IReadOnlyList<ConvocacaoView> daInscricao = await convocacoes
            .DaInscricaoAsync(encaminhamento.InscricaoId, cancellationToken).ConfigureAwait(false);
        ConvocacaoView convocacao = daInscricao.FirstOrDefault(lida => lida.Id == encaminhamento.ConvocacaoId)
            ?? throw new InvalidOperationException($"A convocação {encaminhamento.ConvocacaoId} do cadastro não foi encontrada.");
        IReadOnlyList<VersaoConfiguracao> versoes = await processos
            .ObterVersoesAsync(encaminhamento.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        return FormulariosDaConvocacao.De(convocacao, new VersoesDoProcessoLidas(versoes, registroCodecs));
    }

    private Result<InicioDaAnalise> NoFusoInstitucional(DateTimeOffset fimDoEnvio, DateTimeOffset instante)
    {
        Result<TimeZoneInfo> zona = fuso.Resolver();
        return zona.IsFailure
            ? Result<InicioDaAnalise>.Failure(zona.Error!)
            : Result<InicioDaAnalise>.Success(new(zona.Value!.DiaCivilDe(fimDoEnvio).AddDays(1), zona.Value!.DiaCivilDe(instante)));
    }
}
