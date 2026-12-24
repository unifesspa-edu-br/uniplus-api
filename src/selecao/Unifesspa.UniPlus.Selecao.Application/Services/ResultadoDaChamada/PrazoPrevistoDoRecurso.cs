namespace Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

/// <summary>O prazo que a publicação abriria; sem ele, as recusas que a impediriam, se houver.</summary>
internal sealed record PrazoDaPublicacao(PrazoPrevistoDoRecursoDto? Previsto, IReadOnlyList<FieldError> Recusas);

/// <summary>
/// O prazo de recurso que a publicação do resultado abriria num instante, pela versão que a chamada segue: o mesmo cálculo que a
/// publicação faz.
/// </summary>
public sealed class PrazoPrevistoDoRecurso(IResolvedorFusoInstitucional fusos)
{
    /// <returns>Sem prazo quando não cabe recurso ou o calendário não o cobre, este com a recusa; falha só quando o fuso não é reconhecido.</returns>
    internal Result<PrazoDaPublicacao> Calcular(ItemDoResultado item, DateTimeOffset publicadoEm)
    {
        Result<TimeZoneInfo> fuso = fusos.Resolver();
        if (fuso.IsFailure)
        {
            return Result<PrazoDaPublicacao>.Failure(fuso.Error!);
        }

        Result<PeriodoDoPrazoDeRecurso?> periodo = PrazoDoResultadoPreliminar.Calcular(
            item.Versao.Configuracao, item.Versao.DadosDeCatalogo.CalendarioDiasUteis, item.Item.ItemId, publicadoEm, fuso.Value!);

        // A única recusa do cálculo é o calendário que não cobre o prazo.
        return Result<PrazoDaPublicacao>.Success(new(
            periodo is { IsSuccess: true, Value: { } previsto } ? new(previsto.InicioDaAdmissao, previsto.FimExclusivo) : null,
            periodo.IsFailure ? [new FieldError(null, ResultadoDaChamadaErrors.CalendarioSemCobertura())] : []));
    }
}
