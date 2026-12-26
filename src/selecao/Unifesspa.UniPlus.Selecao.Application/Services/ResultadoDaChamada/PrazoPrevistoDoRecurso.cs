namespace Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;
using Unifesspa.UniPlus.Selecao.Application.DTOs.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

/// <summary>O prazo que a publicação abre; sem ele, as recusas que a impedem, se houver.</summary>
internal sealed record PrazoDaPublicacao(PrazoAAbrir? Aberto, IReadOnlyList<FieldError> Recusas)
{
    public PrazoPrevistoDoRecursoDto? Previsto => Aberto is { Periodo: { } periodo } ? new(periodo.InicioDaAdmissao, periodo.FimExclusivo) : null;
}

/// <summary>
/// O prazo de recurso que a publicação do resultado de uma chamada abre no instante da consulta ou do comando, pela versão do edital que a
/// chamada fixou.
/// </summary>
public sealed class PrazoPrevistoDoRecurso(CalculoDoPrazoDeRecurso calculo)
{
    /// <returns>Sem prazo quando não cabe recurso ou o calendário não o cobre, este com a recusa; falha só quando o fuso não é reconhecido.</returns>
    internal Result<PrazoDaPublicacao> Calcular(ChamadaLocalizada chamada)
    {
        ArgumentNullException.ThrowIfNull(chamada);
        Result<PrazoAAbrir?> prazo = calculo.Calcular(
            chamada.Versao.Congelada.Id, chamada.Versao.Lida, chamada.Produto.ItemId, chamada.Origem.Instante);
        if (prazo.IsSuccess)
        {
            return Result<PrazoDaPublicacao>.Success(new(prazo.Value, []));
        }

        return prazo.Error!.Code == ContagemDoPrazoDeRecursoErrorCodes.CalendarioSemCobertura
            ? Result<PrazoDaPublicacao>.Success(new(null, [new FieldError(null, ResultadoDaChamadaErrors.CalendarioSemCobertura())]))
            : Result<PrazoDaPublicacao>.Failure(prazo.Error);
    }
}
