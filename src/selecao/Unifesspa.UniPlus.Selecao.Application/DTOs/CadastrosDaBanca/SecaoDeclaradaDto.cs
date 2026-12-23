namespace Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;

using System.Text.Json.Serialization;

/// <summary>
/// Uma seção de um formulário enviado, só com o que a pessoa candidata declarou nela e a etapa da banca analisa. A seção, o grupo e a
/// pessoa sem nenhum dado analisado não aparecem.
/// </summary>
/// <param name="FormularioCodigo">O código do formulário; o código da seção só é único dentro dele.</param>
/// <param name="Codigo">O código da seção; vazio para o dado que nenhuma seção abriga.</param>
/// <param name="Titulo">O título da seção no edital que a chamada segue; ausente quando o edital não a nomeia.</param>
/// <param name="Itens">Os dados declarados fora de grupo, na ordem do formulário.</param>
/// <param name="Grupos">Os grupos que se repetem por pessoa, na ordem do formulário.</param>
public sealed record SecaoDeclaradaDto(
    string FormularioCodigo,
    string Codigo,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Titulo,
    IReadOnlyList<DadoAnalisadoDto> Itens,
    IReadOnlyList<GrupoDeclaradoDto> Grupos);

/// <param name="Codigo">O código do grupo.</param>
/// <param name="Rotulo">O nome do grupo no formulário.</param>
/// <param name="Ocorrencias">As pessoas do grupo que têm algum dado analisado, na ordem em que foram informadas.</param>
public sealed record GrupoDeclaradoDto(string Codigo, string Rotulo, IReadOnlyList<OcorrenciaDeclaradaDto> Ocorrencias);

/// <param name="Id">A referência da pessoa no formulário, a mesma dos documentos dela.</param>
/// <param name="Titulo">Como a pessoa é identificada na ordem em que foi informada, como «Integrante 1», o mesmo rótulo dos documentos dela.</param>
/// <param name="Itens">Os dados declarados sobre a pessoa, na ordem do formulário.</param>
public sealed record OcorrenciaDeclaradaDto(string Id, string Titulo, IReadOnlyList<DadoAnalisadoDto> Itens);
