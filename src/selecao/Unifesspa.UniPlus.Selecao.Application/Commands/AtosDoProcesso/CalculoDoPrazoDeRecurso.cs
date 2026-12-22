namespace Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

/// <summary>O prazo de recurso que a publicação do ato abre e a versão da configuração que o rege.</summary>
internal sealed record PrazoAAbrir(Guid VersaoConfiguracaoId, PeriodoDoPrazoDeRecurso Periodo);

/// <summary>
/// Calcula, antes de publicar, o prazo de recurso que o item abre, com a versão vigente e o instante que o ato registra. Assim
/// o calendário que não cobre o prazo inteiro impede a publicação, em vez de deixar o resultado publicado sem prazo.
/// </summary>
public sealed class CalculoDoPrazoDeRecurso(IResolvedorFusoInstitucional fusos)
{
    /// <summary>O prazo a abrir; nulo quando não cabe recurso contra o item.</summary>
    internal Result<PrazoAAbrir?> Calcular(ConfiguracaoVigente vigente, Guid itemPublicadoId, DateTimeOffset publicadoEm)
    {
        ArgumentNullException.ThrowIfNull(vigente);

        Result<TimeZoneInfo> fuso = fusos.Resolver();
        if (fuso.IsFailure)
        {
            return Result<PrazoAAbrir?>.Failure(fuso.Error!);
        }

        Result<PeriodoDoPrazoDeRecurso?> periodo = PrazoDoResultadoPreliminar.Calcular(
            vigente.Configuracao, vigente.Calendario, itemPublicadoId, publicadoEm, fuso.Value!);

        return periodo.IsFailure
            ? Result<PrazoAAbrir?>.ValidationFailure(periodo.Errors)
            : Result<PrazoAAbrir?>.Success(periodo.Value is { } aberto ? new(vigente.VersaoConfiguracaoId, aberto) : null);
    }
}
