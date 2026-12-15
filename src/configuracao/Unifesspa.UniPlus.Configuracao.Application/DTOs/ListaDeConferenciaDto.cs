namespace Unifesspa.UniPlus.Configuracao.Application.DTOs;

using System.Text.Json.Serialization;

using Unifesspa.UniPlus.Regras.Entradas;

public sealed record ListaDeConferenciaDto(Guid Id, string Codigo, string Nome, string? Descricao, bool Ativo, IReadOnlyList<ItemDaListaDto> Itens);
public sealed record ItemDaListaDto(string Chave, string Texto, [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<IReadOnlyList<CondicaoSobreDadoNoDocumento>>? Condicoes);
