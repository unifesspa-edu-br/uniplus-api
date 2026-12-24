namespace Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>A partir de que dia o cadastro de uma convocação pode ser analisado, diante do dia de hoje.</summary>
/// <param name="PrimeiroDia">O dia seguinte ao último dia em que a pessoa convocada envia documentos e formulários.</param>
/// <param name="Hoje">O dia, no fuso institucional, do instante em que se pergunta.</param>
internal sealed record InicioDaAnalise(DateOnly PrimeiroDia, DateOnly Hoje)
{
    /// <summary>A recusa enquanto o período de envio não terminou; nula depois dele.</summary>
    internal DomainError? Recusa() => Hoje < PrimeiroDia ? AvaliacaoDaConvocacaoErrors.EnvioEmAndamento(PrimeiroDia) : null;
}
