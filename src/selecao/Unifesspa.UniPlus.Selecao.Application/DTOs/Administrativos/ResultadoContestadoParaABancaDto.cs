namespace Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;

using System.ComponentModel;
using System.Text.Json.Serialization;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Resultados;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>
/// A decisão contestada, como o ato que abriu o prazo de recurso a publicou, sem quem avaliou nem como votou. O parecer registrado
/// depois da publicação não muda o que aparece.
/// </summary>
public sealed record ResultadoContestadoParaABancaDto(
    CodigoComRotulo<SituacaoDoResultadoContestado> Situacao,
    [property: Description("Ausente quando a pessoa não concluiu o envio e no recurso contra a classificação.")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] CodigoComRotulo<ResultadoDoParecer>? Resultado,
    [property: Description("O motivo do parecer; ausente quando o motivo é de cada documento e em SEM_PARECER, SEM_CALCULO e SEM_ENVIO.")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] MotivoDoParecerNoResultadoDto? Motivo,
    [property: Description("O texto do parecer; ausente quando não há e quando quem consulta não pode abrir todos os documentos decididos.")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Justificativa,
    [property: Description("Os itens do edital que o parecer cita; sem eles, os dos documentos não aceitos que quem consulta pode abrir.")]
    IReadOnlyList<string> ItensDoEdital,
    [property: Description("Os documentos que a decisão avaliou, na ordem do edital.")]
    IReadOnlyList<DocumentoAvaliadoParaABancaDto> Documentos)
{
    [Description("Só no recurso contra a classificação: os cursos da pessoa que recorreu, na ordem das opções, como o cálculo publicado "
        + "a deixou em cada um. Ausente quando não há cálculo.")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<CursoDaInscricaoAvaliadaDto>? Cursos { get; init; }

    // A impressão padrão do registro levaria o texto do parecer aos logs.
    public override string ToString() => nameof(ResultadoContestadoParaABancaDto);
}

/// <summary>Um documento que a decisão contestada avaliou.</summary>
public sealed record DocumentoAvaliadoParaABancaDto(
    ExigenciaDoItemDto Exigencia,
    [property: Description("A pessoa a que o documento se refere. O integrante da família só é identificado no recurso contra a análise documental.")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] PessoaDoItemDto? Pessoa,
    [property: Description("A decisão sobre o documento; ausente quando a banca decide o cadastro por votação.")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] CodigoComRotulo<ResultadoDoItemDoParecer>? Resultado,
    [property: Description("Ausente quando quem consulta não pode abrir o documento ou ele já não consta do cadastro.")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] MotivoDoParecerNoResultadoDto? Motivo,
    [property: Description("Ausente quando quem consulta não pode abrir o documento ou ele já não consta do cadastro.")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Justificativa,
    [property: Description("Se a pessoa trocou o documento depois da decisão.")]
    bool MudouDepoisDaDecisao,
    [property: Description("Os arquivos que a decisão avaliou, que abrem pela rota de arquivo do recurso. Vazio quando o sistema já não os "
        + "guarda todos, quando quem consulta não pode abrir o documento, quando o documento já não consta do cadastro e quando nada "
        + "havia sido entregue.")]
    IReadOnlyList<ArquivoDoItemDto> Arquivos)
{
    public override string ToString() => nameof(DocumentoAvaliadoParaABancaDto);
}
