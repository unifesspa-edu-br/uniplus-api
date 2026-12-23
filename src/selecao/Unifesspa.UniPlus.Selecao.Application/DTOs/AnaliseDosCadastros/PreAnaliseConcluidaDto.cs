namespace Unifesspa.UniPlus.Selecao.Application.DTOs.AnaliseDosCadastros;

using System.Text.Json.Serialization;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

public sealed record PreAnaliseConcluidaDto(Guid AvaliacaoId,
    [property: AceitaCodigosDe<SituacaoDoCadastroNaBanca>] string Situacao, DateTimeOffset RegistradoEm,
    IReadOnlyList<PedidoNaoEntregueDto> PedidosNaoEntregues, [property: JsonIgnore] string ETag);

/// <summary>O pedido que não chegou à pessoa porque o prazo do formulário terminou antes da conclusão.</summary>
public sealed record PedidoNaoEntregueDto(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Guid? ExigenciaId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? DadoCodigo,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? OcorrenciaId,
    string FormularioCodigo,
    string Causa)
{
    public const string PrazoEncerrado = "PRAZO_ENCERRADO";
}
