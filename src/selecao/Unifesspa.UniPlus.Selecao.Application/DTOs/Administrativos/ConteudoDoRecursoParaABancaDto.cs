namespace Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;

using System.ComponentModel;
using System.Text.Json.Serialization;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Comprovantes;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>O que a pessoa escreveu e enviou nos recursos que o julgamento reúne.</summary>
/// <param name="Recursos">Os recursos, na ordem em que foram apresentados, cada um na última versão enviada no prazo.</param>
public sealed record ConteudoDoRecursoParaABancaDto(IReadOnlyList<RecursoParaABancaDto> Recursos)
{
    // A impressão padrão do registro levaria o texto do recurso aos logs.
    public override string ToString() => nameof(ConteudoDoRecursoParaABancaDto);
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
