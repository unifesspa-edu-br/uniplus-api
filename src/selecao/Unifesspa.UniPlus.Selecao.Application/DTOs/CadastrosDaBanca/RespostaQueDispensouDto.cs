namespace Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;

using System.Text.Json.Serialization;

/// <summary>Uma resposta do formulário e os documentos que deixaram de ser pedidos por causa dela.</summary>
/// <param name="Resposta">A pergunta e o que foi respondido.</param>
/// <param name="Documentos">Os documentos que a resposta dispensou, na ordem do edital; nunca vazia.</param>
public sealed record RespostaQueDispensouDto(DadoAnalisadoDto Resposta, IReadOnlyList<DocumentoDispensadoDto> Documentos)
{
    // A impressão padrão do registro levaria o nome aos logs.
    public override string ToString() => nameof(RespostaQueDispensouDto);

    /// <summary>A pessoa do grupo que respondeu, sem o CPF; ausente quando a resposta é da pessoa candidata, dada fora do grupo.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PessoaDoItemDto? Pessoa { get; init; }
}

/// <summary>Um documento que uma resposta dispensou.</summary>
/// <param name="Exigencia">A exigência do documento.</param>
/// <param name="OutraRespostaTambemDispensou">Se o documento aparece também na linha de outra resposta.</param>
public sealed record DocumentoDispensadoDto(ExigenciaDoItemDto Exigencia, bool OutraRespostaTambemDispensou)
{
    // A impressão padrão do registro levaria o nome aos logs.
    public override string ToString() => nameof(DocumentoDispensadoDto);

    /// <summary>O grupo cujas pessoas todas a resposta da pessoa candidata dispensa do documento; ausente nos demais casos.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? GrupoRotulo { get; init; }

    /// <summary>A pessoa do grupo de quem é o documento, quando a resposta é da pessoa candidata; sem o CPF.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PessoaDoItemDto? Pessoa { get; init; }
}
