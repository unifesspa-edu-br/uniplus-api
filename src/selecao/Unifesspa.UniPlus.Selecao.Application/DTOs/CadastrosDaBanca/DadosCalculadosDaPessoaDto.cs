namespace Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;

using System.Text.Json.Serialization;

/// <summary>Os dados calculados pelo sistema, de uma pessoa, que a etapa da banca analisa.</summary>
/// <param name="Pessoa">A pessoa da família, com a referência e o rótulo dos documentos dela; ausente quando o dado é da pessoa candidata.</param>
/// <param name="Itens">Os dados calculados, só os que a condição da etapa ou da exigência cita.</param>
public sealed record DadosCalculadosDaPessoaDto(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] PessoaDoItemDto? Pessoa,
    IReadOnlyList<DadoAnalisadoDto> Itens);
