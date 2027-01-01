namespace Unifesspa.UniPlus.Selecao.Application.DTOs.Comprovantes;

using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Serialization;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;

/// <summary>Uma seção do formulário com as respostas dela e os grupos que se repetem nela.</summary>
/// <param name="Codigo">O código da seção; vazio para o item que nenhuma seção abriga.</param>
/// <param name="Titulo">O título da seção na versão da inscrição; ausente quando a versão não a nomeia.</param>
/// <param name="Itens">As respostas da seção fora de grupo.</param>
/// <param name="Grupos">Os grupos repetíveis da seção.</param>
public sealed record SecaoDoComprovanteDto(
    string Codigo,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? Titulo,
    IReadOnlyList<ItemDoComprovanteDto> Itens,
    IReadOnlyList<GrupoDoComprovanteDto> Grupos);

/// <summary>Um grupo repetível com as ocorrências que o envio respondeu.</summary>
/// <param name="Ordem">A posição do grupo no formulário, na mesma numeração das perguntas da seção.</param>
public sealed record GrupoDoComprovanteDto(
    string Codigo,
    string Rotulo,
    IReadOnlyList<OcorrenciaDoComprovanteDto> Ocorrencias,
    [property: Description(DescricaoDaOrdem.DoGrupo)]
    int Ordem);

/// <summary>Uma ocorrência de grupo: o título é <c>Você (candidato)</c>, o nome informado do familiar ou, sem ele, <c>Integrante n</c>.</summary>
public sealed record OcorrenciaDoComprovanteDto(string Id, string Titulo, IReadOnlyList<ItemDoComprovanteDto> Itens)
{
    // A impressão padrão do registro levaria o nome do familiar aos logs.
    public override string ToString() => nameof(OcorrenciaDoComprovanteDto);
}

/// <summary>
/// Uma resposta no comprovante. O <c>tipo</c> diz como ler o <c>valor</c> e o <c>componente</c>, como exibi-lo;
/// o rótulo e a descrição são os da versão da inscrição.
/// </summary>
public sealed record ItemDoComprovanteDto(
    string Rotulo,
    string Descricao,
    CodigoComRotulo<FormaDoValorDoItem> Tipo,
    CodigoComRotulo<ExibicaoDoValorDoItem> Componente,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [property: Description(DescricaoDoValorDoItem.Texto)]
    JsonElement? Valor,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [property: Description(DescricaoDaOrdem.DaPergunta)]
    int? Ordem);
