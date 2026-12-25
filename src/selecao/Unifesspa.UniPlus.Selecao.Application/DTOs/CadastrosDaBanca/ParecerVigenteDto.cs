namespace Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;

using System.Text.Json.Serialization;

using Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>O parecer que vale sobre o cadastro. O de um cadastro devolvido deixa de valer e não aparece aqui.</summary>
/// <param name="Numero">Quantos pareceres o cadastro já teve, contando este.</param>
/// <param name="TextoDoAceite">
/// A justificativa do aceite; ausente no parecer indeferido e para quem não pode abrir algum dos documentos decididos.
/// </param>
/// <param name="Marcacoes">As marcações dos itens de conferência que quem lê pode ver.</param>
public sealed record ParecerVigenteDto(
    Guid ParecerId,
    int Numero,
    [property: AceitaCodigosDe<ResultadoDoParecer>] string Resultado,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Guid? MotivoFavoravelId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? TextoDoAceite,
    IReadOnlyList<ItemDoParecerVigenteDto> Itens,
    IReadOnlyList<MarcacaoDoParecerDto> Marcacoes,
    DateTimeOffset RegistradoEm)
{
    /// <summary>Quem registrou o parecer; só para quem conduz os trabalhos da banca.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public AvaliadorDoCadastroDto? RegistradoPor { get; init; }

    /// <summary>O motivo da decisão; só no parecer final de votação.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? MotivoId { get; init; }

    /// <summary>A fundamentação da decisão; só no parecer final de votação.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Fundamentacao { get; init; }

    /// <summary>Os itens do edital citados, vazia quando nenhum; só no parecer final de votação.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<string>? ItensDoEdital { get; init; }

    public override string ToString() => nameof(ParecerVigenteDto);
}

/// <param name="ItemId">O documento decidido.</param>
/// <param name="Resultado">O código do resultado do documento.</param>
/// <param name="MotivoId">O motivo do documento não aceito; ausente para quem não pode abri-lo.</param>
/// <param name="Texto">A explicação do documento não aceito; ausente para quem não pode abri-lo.</param>
/// <param name="ItensDoEdital">Os itens do edital citados; ausente para quem não pode abrir o documento.</param>
public sealed record ItemDoParecerVigenteDto(
    Guid ItemId,
    [property: AceitaCodigosDe<ResultadoDoItemDoParecer>] string Resultado,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Guid? MotivoId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Texto,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<string>? ItensDoEdital)
{
    /// <summary>A data de emissão que a banca leu no documento; ausente quando a exigência não a pede e para quem não pode abrir o documento.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DateOnly? DataDeEmissao { get; init; }

    /// <summary>A data de vencimento que a banca leu no documento; ausente quando a exigência não a pede e para quem não pode abrir o documento.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DateOnly? DataDeVencimento { get; init; }

    /// <summary>O item sem o que descreve o documento.</summary>
    public ItemDoParecerVigenteDto SoComOResultado() => this with
    {
        MotivoId = null,
        Texto = null,
        ItensDoEdital = null,
        DataDeEmissao = null,
        DataDeVencimento = null,
    };

    public override string ToString() => nameof(ItemDoParecerVigenteDto);
}

/// <summary>Um item de conferência respondido.</summary>
/// <param name="Chave">O identificador do item na lista.</param>
/// <param name="Texto">O que se conferia, como estava na lista que a pessoa leu.</param>
/// <param name="Resposta">O código da resposta.</param>
public sealed record MarcacaoDoParecerDto(string Chave, string Texto, [property: AceitaCodigosDe<RespostaDaConferencia>] string Resposta)
{
    public override string ToString() => nameof(MarcacaoDoParecerDto);
}
