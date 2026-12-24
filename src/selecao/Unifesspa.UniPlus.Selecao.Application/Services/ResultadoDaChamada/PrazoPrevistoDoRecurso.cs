namespace Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

/// <summary>
/// O prazo de recurso que a publicação do resultado abriria num instante, pela versão que a chamada segue: o mesmo cálculo que a
/// publicação faz.
/// </summary>
public sealed class PrazoPrevistoDoRecurso(IResolvedorFusoInstitucional fusos)
{
    /// <returns>Nulo quando não cabe recurso ou o calendário não cobre o prazo; falha só quando o fuso da instituição não é reconhecido.</returns>
    internal Result<PrazoPrevistoDoRecursoDto?> Calcular(ItemDoResultado item, DateTimeOffset publicadoEm)
    {
        Result<TimeZoneInfo> fuso = fusos.Resolver();
        if (fuso.IsFailure)
        {
            return Result<PrazoPrevistoDoRecursoDto?>.Failure(fuso.Error!);
        }

        Result<PeriodoDoPrazoDeRecurso?> periodo = PrazoDoResultadoPreliminar.Calcular(
            item.Versao.Configuracao, item.Versao.DadosDeCatalogo.CalendarioDiasUteis, item.Item.ItemId, publicadoEm, fuso.Value!);

        // A única recusa do cálculo é o calendário que não cobre o prazo.
        return Result<PrazoPrevistoDoRecursoDto?>.Success(
            periodo is { IsSuccess: true, Value: { } previsto } ? new(previsto.InicioDaAdmissao, previsto.FimExclusivo) : null);
    }
}
