namespace Unifesspa.UniPlus.Selecao.Application.DTOs.AnaliseDosCadastros;

using System.Text.Json.Serialization;

/// <summary>Como ficou o rascunho das marcações depois do pedido.</summary>
/// <param name="VersaoDasMarcacoes">A versão a informar na próxima gravação e no registro; ausente quando não há nada salvo.</param>
/// <param name="GravadoEm">Quando o rascunho foi gravado pela última vez; ausente quando não há nada salvo.</param>
/// <param name="ItensSemMarcacao">As chaves dos itens que ainda não têm resposta.</param>
public sealed record RascunhoGravadoDto(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? VersaoDasMarcacoes,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DateTimeOffset? GravadoEm,
    IReadOnlyList<string> ItensSemMarcacao);
