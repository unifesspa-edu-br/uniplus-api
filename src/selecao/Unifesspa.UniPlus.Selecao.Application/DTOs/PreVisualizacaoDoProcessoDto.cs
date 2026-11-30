namespace Unifesspa.UniPlus.Selecao.Application.DTOs;

using System.ComponentModel;
using System.Text.Json;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;

/// <summary>
/// O perfil simulado de um candidato para a pré-visualização do processo: as respostas dos
/// formulários, por dado; as ocorrências dos grupos repetíveis; as páginas dadas como concluídas; e os
/// pressupostos, os dados que o formulário não coleta e a execução resolve fora dele — o grupo da
/// convocação, a faixa etária, a UF e o município de residência. Quando um pressuposto repete um
/// dado do formulário, vale a resposta do formulário.
/// </summary>
public sealed record PreVisualizacaoDoProcessoInput(
    IReadOnlyDictionary<string, JsonElement>? Respostas = null,
    IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaSimuladaInput>>? Grupos = null,
    IReadOnlyList<PaginaConcluidaInput>? PaginasConcluidas = null,
    IReadOnlyDictionary<string, JsonElement>? Pressupostos = null);

/// <summary>Uma ocorrência de grupo repetível, pela identidade dela, e as respostas dos campos.</summary>
public sealed record OcorrenciaSimuladaInput([property: ObrigatorioNoContrato, Description("Obrigatório; ausente ou nulo é recusado (422).")] string? Id, IReadOnlyDictionary<string, JsonElement>? Respostas = null);

/// <summary>Uma seção dada como concluída, no formulário de código <paramref name="FormularioCodigo"/>.</summary>
public sealed record PaginaConcluidaInput(string FormularioCodigo, string Pagina);

/// <summary>
/// O processo avaliado contra o perfil simulado: o que cada formulário mostra e exige, e os
/// documentos exigidos pelas regras de comprovação. Os estados são <c>VERDADEIRO</c>, <c>FALSO</c>
/// ou <c>INDETERMINADO</c>, quando dependem de resposta ainda não dada.
/// </summary>
public sealed record PreVisualizacaoDoProcessoDto(
    IReadOnlyList<FormularioSimuladoDto> Formularios,
    IReadOnlyList<DocumentoSimuladoDto> Documentos);

/// <summary>Um formulário avaliado: as seções, os itens, os grupos e os termos dele.</summary>
public sealed record FormularioSimuladoDto(
    string Codigo,
    IReadOnlyList<ItemSimuladoDto> Itens,
    IReadOnlyList<GrupoSimuladoDto> Grupos,
    IReadOnlyList<TermoSimuladoDto> Termos,
    IReadOnlyList<SecaoSimuladaDto> Secoes);

/// <summary>Uma seção do formulário avaliada: se ela aparece.</summary>
public sealed record SecaoSimuladaDto(string Codigo, CodigoComRotulo<Ternario> Visivel);

/// <summary>
/// As opções que um campo de escolha deixa escolher diante das respostas: as que valem em definitivo e
/// se já são todas — falso enquanto uma resposta de que elas dependem ainda não foi dada.
/// </summary>
public sealed record OpcoesSimuladasDto(IReadOnlyList<string> Codigos, bool Definitivas);

/// <summary>
/// Um item avaliado: se aparece, se é obrigatório, os tipos das restrições que a resposta viola e se
/// a resposta impede a inscrição, com a mensagem ao candidato quando o item tem impedimento.
/// </summary>
public sealed record ItemSimuladoDto(
    string DadoCodigo,
    string? PaginaCodigo,
    CodigoComRotulo<Ternario> Visivel,
    CodigoComRotulo<Ternario> Obrigatorio,
    IReadOnlyList<string> RestricoesVioladas,
    CodigoComRotulo<Ternario> Impedido,
    string? MensagemDoImpedimento,
    OpcoesSimuladasDto? Opcoes);

/// <summary>
/// Um grupo repetível avaliado: se aparece e é obrigatório, se a contagem de ocorrências e a
/// ocorrência do próprio candidato valem, e cada ocorrência com os campos dela.
/// </summary>
public sealed record GrupoSimuladoDto(
    string Codigo,
    string? PaginaCodigo,
    CodigoComRotulo<Ternario> Visivel,
    CodigoComRotulo<Ternario> Obrigatorio,
    bool ContagemValida,
    bool OcorrenciaDoCandidatoValida,
    IReadOnlyList<OcorrenciaSimuladaDto> Ocorrencias);

/// <summary>Uma ocorrência avaliada e os campos dela.</summary>
public sealed record OcorrenciaSimuladaDto(string Id, IReadOnlyList<ItemSimuladoDto> Itens);

/// <summary>Um termo avaliado: se aparece e se é obrigatório.</summary>
public sealed record TermoSimuladoDto(string Codigo, CodigoComRotulo<Ternario> Visivel, CodigoComRotulo<Ternario> Obrigatorio);

/// <summary>
/// Um documento exigido pelas regras de comprovação diante do perfil: <c>EXIGIDO</c>, <c>NAO_EXIGIDO</c> ou
/// <c>INDETERMINADO</c>, quando a aplicabilidade depende de resposta ainda não dada. O documento de
/// um grupo repetível aparece uma vez por ocorrência, com a identidade dela; o que está dentro de
/// grupos de alternativas traz cada um deles, do mais externo ao mais interno, com o mínimo que pede.
/// </summary>
/// <param name="FormularioCodigo">
/// O código do formulário em que o documento é apresentado; nulo quando a fase não responde formulário
/// nenhum. Dois formulários podem dividir a fase, e é o código que separa os documentos de cada um.
/// </param>
public sealed record DocumentoSimuladoDto(
    Guid ExigenciaId,
    string TipoDocumentoCodigo,
    string TipoDocumentoNome,
    bool Obrigatorio,
    Guid FaseId,
    string? FormularioCodigo,
    Guid? EtapaId,
    string Situacao,
    string? OcorrenciaId,
    IReadOnlyList<AlternativasSimuladasDto> Alternativas);

/// <summary>Um grupo de alternativas em que o documento está e quantas alternativas ele pede.</summary>
public sealed record AlternativasSimuladasDto(Guid GrupoId, int Minimo);
