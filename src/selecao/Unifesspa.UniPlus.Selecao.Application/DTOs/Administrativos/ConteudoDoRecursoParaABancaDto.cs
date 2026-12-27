namespace Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;

using System.ComponentModel;
using System.Text.Json.Serialization;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Comprovantes;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Quem recorreu, o que escreveu e enviou nos recursos que o julgamento reúne e o resultado que contesta.</summary>
/// <param name="Pessoa">A pessoa que recorreu.</param>
/// <param name="Recursos">Os recursos, na ordem em que foram apresentados, cada um na última versão enviada no prazo.</param>
public sealed record ConteudoDoRecursoParaABancaDto(PessoaQueRecorreuDto Pessoa, IReadOnlyList<RecursoParaABancaDto> Recursos)
{
    [Description("O resultado contestado, como o ato que abriu o prazo de recurso o publicou; ausente quando a decisão contestada não é "
        + "da classificação nem de uma chamada.")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ResultadoContestadoParaABancaDto? ResultadoContestado { get; init; }

    // A impressão padrão do registro levaria o texto do recurso aos logs.
    public override string ToString() => nameof(ConteudoDoRecursoParaABancaDto);
}

/// <summary>A pessoa que recorreu.</summary>
public sealed record PessoaQueRecorreuDto(
    [property: Description("O nome de exibição, o social quando a pessoa o prefere; ausente quando a inscrição não tem nome.")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Nome,
    [property: Description("O nome civil, só no recurso contra o resultado de uma chamada.")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? NomeCivil,
    [property: Description("O nome social de quem o usa, só no recurso contra o resultado de uma chamada.")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? NomeSocial,
    [property: Description("O CPF completo, só os dígitos; só no recurso contra a análise documental.")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Cpf)
{
    // A impressão padrão do registro levaria o nome e o CPF aos logs.
    public override string ToString() => nameof(PessoaQueRecorreuDto);
}

/// <summary>Um recurso, na última versão enviada no prazo.</summary>
public sealed record RecursoParaABancaDto(
    [property: Description("O número da versão, a partir de 1.")] int Versao,
    DateTimeOffset ApresentadaEm,
    [property: Description("O texto e as demais respostas, na forma do comprovante. O CPF e os demais identificadores vêm "
        + "mascarados.")] IReadOnlyList<SecaoDoComprovanteDto> Secoes,
    IReadOnlyList<DocumentoDoRecursoParaABancaDto> Documentos)
{
    public override string ToString() => nameof(RecursoParaABancaDto);
}

/// <summary>Um arquivo que consta da versão do recurso.</summary>
public sealed record DocumentoDoRecursoParaABancaDto(
    Guid ArquivoId,
    Guid ExigenciaId,
    [property: Description("O nome do documento.")] string Nome,
    [property: Description("Como a tela chama o arquivo, entre os do mesmo documento: Arquivo 1, Arquivo 2.")] string Rotulo,
    [property: Description("A pessoa a que o documento se refere; ausente quando o comprovante não traz o nome.")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] PessoaDoDocumentoNoRecursoDto? Pessoa,
    CodigoComRotulo<SituacaoDoArquivoDoCandidato> Situacao,
    [property: Description("Se o arquivo pode ser aberto pela banca.")] bool PodeAbrir)
{
    public override string ToString() => nameof(DocumentoDoRecursoParaABancaDto);
}

/// <summary>A pessoa a que um documento do recurso se refere.</summary>
public sealed record PessoaDoDocumentoNoRecursoDto(
    [property: Description("Da pessoa candidata, o nome de exibição, o social quando ela o prefere. De outra pessoa da família, "
        + "como o comprovante a chama: Integrante 1, Integrante 2.")] string Nome,
    [property: Description("O nome civil da pessoa candidata, só no recurso contra o resultado de uma chamada.")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? NomeCivil,
    [property: Description("O nome social da pessoa candidata que o usa, só no recurso contra o resultado de uma chamada.")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? NomeSocial)
{
    public override string ToString() => nameof(PessoaDoDocumentoNoRecursoDto);
}
