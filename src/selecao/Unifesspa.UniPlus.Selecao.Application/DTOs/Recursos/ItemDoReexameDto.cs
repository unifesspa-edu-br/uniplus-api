namespace Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;

using System.Text.Json.Serialization;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Um documento reenviado, com os campos do item do cadastro, os arquivos do recurso e o que o parecer e o reexame disseram.</summary>
public sealed record ItemDoReexameDto(Guid ItemId, ExigenciaDoItemDto Exigencia, string FormularioCodigo)
{
    /// <summary>Ausente quando o documento é da própria pessoa candidata.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PessoaDoItemDto? Pessoa { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<DadoAnalisadoDto>? DadosComprovados { get; init; }

    public bool PedeDataDeEmissao { get; init; }

    public bool PedeDataDeVencimento { get; init; }

    public required CodigoComRotulo<SituacaoDaEntrega> Situacao { get; init; }

    public required CodigoComRotulo<SituacaoDoDocumentoNoReexame> SituacaoDoReexame { get; init; }

    /// <summary>Os arquivos que o recurso reenviou; ausentes quando quem consulta não pode abrir o documento.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<ArquivoReenviadoDto>? Arquivos { get; init; }

    /// <summary>Por que o parecer não aceitou o documento; ausente quando quem consulta não pode abri-lo.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public RecusaDoDocumentoDto? Recusa { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ConclusaoDoDocumentoDto? Conclusao { get; init; }

    // A impressão padrão do registro levaria o que o parecer escreveu aos logs.
    public override string ToString() => nameof(ItemDoReexameDto);
}

public sealed record ArquivoReenviadoDto(Guid ArquivoId, string Rotulo, CodigoComRotulo<FormatoPermitido> Formato,
    CodigoComRotulo<SituacaoDoArquivoNoReexame> Situacao)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public long? TamanhoBytes { get; init; }
}

public sealed record MotivoCitadoDto(Guid MotivoDeDecisaoId, string Codigo, string Descricao);

public sealed record RecusaDoDocumentoDto(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] MotivoCitadoDto? Motivo,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Texto,
    IReadOnlyList<string> ItensDoEdital)
{
    public override string ToString() => nameof(RecusaDoDocumentoDto);
}

/// <summary>A conclusão do reexame de um documento, sem autoria.</summary>
public sealed record ConclusaoDoDocumentoDto(
    [property: AceitaCodigosDe<ResultadoDoItemDoParecer>] string Resultado,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] MotivoCitadoDto? Motivo,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Texto,
    IReadOnlyList<string> ItensDoEdital)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DateOnly? DataDeEmissao { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DateOnly? DataDeVencimento { get; init; }

    public override string ToString() => nameof(ConclusaoDoDocumentoDto);
}
