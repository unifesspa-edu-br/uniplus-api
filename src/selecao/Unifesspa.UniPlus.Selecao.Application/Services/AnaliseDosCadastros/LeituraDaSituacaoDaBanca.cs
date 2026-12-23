namespace Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>O que, fora do próprio cadastro, decide se a banca ainda pode alterar a análise dele.</summary>
/// <param name="ConfiguracaoMudou">A recusa quando a configuração em vigor não é a do acesso decidido; nula quando é a mesma.</param>
/// <param name="ResultadoPublicado">Se já saiu resultado da etapa ou da fase da banca para a chamada.</param>
internal sealed record SituacaoDaBancaNaChamada(DomainError? ConfiguracaoMudou, bool ResultadoPublicado)
{
    /// <summary>A recusa de alterar a análise depois da publicação; nula antes dela.</summary>
    internal DomainError? RecusaPeloResultado() => ResultadoPublicado ? AvaliacaoDaConvocacaoErrors.ResultadoPublicado() : null;
}

/// <summary>Lê se a configuração em vigor mudou depois do acesso decidido e se o resultado da chamada já saiu.</summary>
public sealed class LeituraDaSituacaoDaBanca(ConfiguracaoVigenteDoProcesso configuracoes, ResultadoPublicadoDaChamada resultado)
{
    /// <summary>Falha quando a configuração ou a publicação não podem ser lidas; essa falha sai sozinha.</summary>
    internal async Task<Result<SituacaoDaBancaNaChamada>> LerAsync(AtoAutorizadoDaBanca ato,
        EncaminhamentoDaConvocacao encaminhamento, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        Result<ConfiguracaoVigente> vigente = await configuracoes
            .LerAsync(encaminhamento.ProcessoSeletivoId, instante, cancellationToken).ConfigureAwait(false);
        if (vigente.IsFailure)
        {
            return Result<SituacaoDaBancaNaChamada>.Failure(vigente.Error!);
        }

        Result<bool> publicado = await resultado
            .VerificarAsync(Banca(ato, encaminhamento), vigente.Value!, cancellationToken).ConfigureAwait(false);
        return publicado.IsFailure
            ? Result<SituacaoDaBancaNaChamada>.Failure(publicado.Error!)
            : Result<SituacaoDaBancaNaChamada>.Success(
                new(ato.RecusaPorConfiguracaoAlterada(vigente.Value!.VersaoConfiguracaoId), publicado.Value));
    }

    /// <summary>A situação da banca que não produz resultado: nenhuma publicação a impede. Falha quando a configuração não pode ser lida.</summary>
    internal async Task<Result<SituacaoDaBancaNaChamada>> LerSemResultadoAsync(AtoAutorizadoDaBanca ato,
        Guid processoSeletivoId, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        Result<ConfiguracaoVigente> vigente = await configuracoes
            .LerAsync(processoSeletivoId, instante, cancellationToken).ConfigureAwait(false);
        return vigente.IsFailure
            ? Result<SituacaoDaBancaNaChamada>.Failure(vigente.Error!)
            : Result<SituacaoDaBancaNaChamada>.Success(
                new(ato.RecusaPorConfiguracaoAlterada(vigente.Value!.VersaoConfiguracaoId), ResultadoPublicado: false));
    }

    private static BancaNaChamada Banca(AtoAutorizadoDaBanca ato, EncaminhamentoDaConvocacao encaminhamento) => new(
        encaminhamento.ProcessoSeletivoId, encaminhamento.ChamadaId, ato.Vinculos.BancaId, ato.TipoFaseOrigemId, ato.Vinculos.EtapaId);
}
