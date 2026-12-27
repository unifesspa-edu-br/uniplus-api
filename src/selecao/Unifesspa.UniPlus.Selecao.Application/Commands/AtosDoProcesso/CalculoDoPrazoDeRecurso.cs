namespace Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

/// <summary>O prazo de recurso que a publicação do ato abre e a versão da configuração que o rege.</summary>
internal sealed record PrazoAAbrir(Guid VersaoConfiguracaoId, PeriodoDoPrazoDeRecurso Periodo);

/// <summary>
/// Calcula, antes de publicar, o prazo de recurso que o item abre, com a versão do edital que o rege e o instante que o ato registra:
/// a vigente ou, no resultado de uma chamada, a que a chamada fixou. Assim o calendário que não cobre o prazo inteiro impede a publicação,
/// em vez de deixar o resultado publicado sem prazo.
/// </summary>
public sealed class CalculoDoPrazoDeRecurso(IResolvedorFusoInstitucional fusos)
{
    /// <summary>O prazo a abrir; nulo quando não cabe recurso contra o item.</summary>
    /// <param name="versaoConfiguracaoId">A versão do edital que rege o prazo.</param>
    /// <param name="versao">A mesma versão, lida: as regras do recurso e o calendário de dias úteis.</param>
    /// <param name="itemPublicadoId">O item, como essa versão o identifica.</param>
    /// <param name="publicadoEm">O instante que o ato registra.</param>
    internal Result<PrazoAAbrir?> Calcular(Guid versaoConfiguracaoId, EnvelopeReidratado versao, Guid itemPublicadoId, DateTimeOffset publicadoEm)
    {
        ArgumentNullException.ThrowIfNull(versao);

        Result<TimeZoneInfo> fuso = fusos.Resolver();
        if (fuso.IsFailure)
        {
            return Result<PrazoAAbrir?>.Failure(fuso.Error!);
        }

        Result<PeriodoDoPrazoDeRecurso?> periodo = PrazoDoResultadoPreliminar.Calcular(
            versao.Configuracao, versao.DadosDeCatalogo.CalendarioDiasUteis, itemPublicadoId, publicadoEm, fuso.Value!);

        return periodo.IsFailure
            ? Result<PrazoAAbrir?>.ValidationFailure(periodo.Errors)
            : Result<PrazoAAbrir?>.Success(periodo.Value is { } aberto ? new(versaoConfiguracaoId, aberto) : null);
    }
}
