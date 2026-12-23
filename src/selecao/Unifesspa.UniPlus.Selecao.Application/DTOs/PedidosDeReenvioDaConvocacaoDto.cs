namespace Unifesspa.UniPlus.Selecao.Application.DTOs;

using System.Text.Json.Serialization;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>O que as análises da convocação entregaram à pessoa: os pedidos de reenvio e os pareceres preliminares.</summary>
public sealed record PedidosDeReenvioDaConvocacaoDto(
    IReadOnlyList<PedidoDeReenvioDaPessoaDto> Pedidos, IReadOnlyList<ParecerPreliminarEntregueDto> PareceresPreliminares);

/// <summary>O que se pediu reenviar de um formulário.</summary>
public sealed record PedidoDeReenvioDaPessoaDto(
    Guid PedidoId,
    CodigoComRotulo<OrigemDoPedidoDeReenvio> Origem,
    string FormularioCodigo,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? FormularioTitulo,
    DateTimeOffset PedidoEm,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DateTimeOffset? FimDoPrazo,
    IReadOnlyList<ItemPedidoDaPessoaDto> Itens);

/// <summary>Um documento ou um dado declarado a corrigir.</summary>
public sealed record ItemPedidoDaPessoaDto(
    Guid ItemDoPedidoId,
    string Nome,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] MotivoEntregueDto? Motivo,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Explicacao,
    CodigoComRotulo<SituacaoDoPedidoDeReenvio> Situacao)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DocumentoPedidoDto? Documento { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DadoPedidoDto? Dado { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PessoaDoItemPedidoDto? Pessoa { get; init; }

    // O motivo e a explicação são dado protegido: a impressão padrão do registro os levaria aos logs.
    public override string ToString() => nameof(ItemPedidoDaPessoaDto);
}

public sealed record DocumentoPedidoDto(Guid ExigenciaId);

public sealed record DadoPedidoDto(
    string Codigo, [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? GrupoCodigo);

/// <summary>A pessoa do formulário a quem o documento ou o dado se refere.</summary>
public sealed record PessoaDoItemPedidoDto(string OcorrenciaId, string Rotulo);

public sealed record MotivoEntregueDto(string Codigo, string Descricao);

public sealed record ParecerPreliminarEntregueDto(
    string EtapaNome, DateTimeOffset ConcluidaEm, MotivoEntregueDto Motivo,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Texto)
{
    public override string ToString() => nameof(ParecerPreliminarEntregueDto);
}
