namespace Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Publicacoes.Contracts;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>As causas de recusa do resultado de uma chamada e os valores que o ato registra quando não há nenhuma.</summary>
/// <param name="Impedimentos">O envio aberto, os convocados sem todas as bancas e as avaliações sem parecer.</param>
/// <param name="DoItem">As causas do tipo do ato e do prazo de recurso.</param>
/// <param name="DaPolitica">As causas da confirmação da política de divulgação.</param>
/// <param name="Tipo">O tipo do ato; nulo quando foi recusado.</param>
/// <param name="ContaId">Quem confirmou a política de divulgação, quando ela foi exigida.</param>
/// <param name="Prazo">O prazo de recurso que a publicação abre; nulo quando não cabe recurso.</param>
/// <param name="Resultados">O parecer que vale em cada avaliação; só está completo sem nenhum impedimento.</param>
internal sealed record ResultadoDaChamadaConferido(
    IReadOnlyList<FieldError> Impedimentos,
    IReadOnlyList<FieldError> DoItem,
    IReadOnlyList<FieldError> DaPolitica,
    TipoAtoPublicadoView? Tipo,
    string? ContaId,
    PrazoAAbrir? Prazo,
    IReadOnlyList<ResultadoAPublicar> Resultados)
{
    /// <summary>As convocações de quem não concluiu o envio, cujo resultado o ato publica sem parecer.</summary>
    public IReadOnlyList<ConvocacaoDaChamada> SemEnvio { get; init; } = [];
}

/// <summary>
/// Confere se o resultado de uma chamada pode sair agora, pela versão do edital que ela fixou, e junta todas as causas. O que impede e o
/// prazo de recurso são os mesmos que a consulta do resultado mostra antes de publicar.
/// </summary>
public sealed class ConferenciaDoResultadoAPublicar(ConferenciaDoQueImpedeOResultado impedimentos, IUserContext usuario)
{
    internal async Task<Result<ResultadoDaChamadaConferido>> ConferirAsync(
        ChamadaLocalizada chamada, bool politicaConfirmada, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(chamada);
        Result<SituacaoDoResultado> situacao = await SituacaoAsync(chamada, cancellationToken).ConfigureAwait(false);

        return situacao.IsFailure
            ? Result<ResultadoDaChamadaConferido>.Failure(situacao.Error!)
            : Result<ResultadoDaChamadaConferido>.Success(Conferido(chamada, situacao.Value!, politicaConfirmada));
    }

    private ResultadoDaChamadaConferido Conferido(ChamadaLocalizada chamada, SituacaoDoResultado situacao, bool politicaConfirmada)
    {
        PoliticaConferida politica = situacao.Tipo is { } tipo
            ? ConfirmacaoDaPoliticaDeDivulgacao.Conferir(tipo, politicaConfirmada, usuario.UserId, chamada.Versao.Lida.Configuracao)
            : PoliticaConferida.NaoConferida;

        return new(situacao.Impedimentos, situacao.DoItem, politica.Recusas,
            situacao.Tipo, politica.ContaId, situacao.Prazo.Aberto, Resultados(situacao.Concluidas))
        {
            SemEnvio = situacao.SemEnvio,
        };
    }

    private async Task<Result<SituacaoDoResultado>> SituacaoAsync(ChamadaLocalizada chamada, CancellationToken cancellationToken)
    {
        Result<FormulariosDaChamada> envio = FormulariosDaConvocacao.DaChamada(PedidoDaChamada.De(chamada.Chamada), chamada.Origem.Versoes);

        return envio.IsFailure
            ? Result<SituacaoDoResultado>.Failure(envio.Error!)
            : await impedimentos.ConferirAsync(chamada, envio.Value!, cancellationToken).ConfigureAwait(false);
    }

    private static ResultadoAPublicar[] Resultados(IReadOnlyList<AnaliseDoConvocado> concluidas) =>
        [.. concluidas.Select(static analise => new ResultadoAPublicar(analise.AvaliacaoId!.Value, analise.ParecerVigenteId, analise.Falta?.PresencaId))];
}
