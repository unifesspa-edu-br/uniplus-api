namespace Unifesspa.UniPlus.Selecao.Application.DTOs;

using System.ComponentModel;
using System.Text.Json;

/// <summary>Um formulário de uma convocação, como a pessoa o vê para preencher.</summary>
/// <param name="Formulario">O formulário na versão do edital fixada na chamada.</param>
/// <param name="Resumo">O prazo de envio e em que ponto está.</param>
/// <param name="Respostas">As respostas guardadas, deste formulário.</param>
/// <param name="Grupos">As pessoas guardadas em cada grupo, deste formulário.</param>
/// <param name="Aceites">Os termos aceitos nesta convocação.</param>
/// <param name="DadosConhecidos">Os dados que o formulário usa e não pergunta, como a modalidade da convocação.</param>
/// <param name="Documentos">Os documentos que o edital exige, diante das respostas guardadas.</param>
/// <param name="ConfirmacaoDoEmail">A situação da confirmação do endereço da entrevista, quando solicitada.</param>
/// <param name="ETag">O estado em que o formulário foi aberto, a enviar em <c>If-Match</c> para guardar o rascunho.</param>
/// <param name="ConsultaDeVinculo">O vínculo ativo de graduação na Unifesspa, quando algum documento deste formulário depende dele.</param>
public sealed record FormularioDaConvocacaoDto(
    FormularioApresentadoDoProcessoDto Formulario,
    FormularioDaConvocacaoResumoDto Resumo,
    IReadOnlyDictionary<string, JsonElement> Respostas,
    IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricaoInput>> Grupos,
    IReadOnlyList<AceiteDeTermoInput> Aceites,
    IReadOnlyDictionary<string, JsonElement> DadosConhecidos,
    DocumentosDaInscricaoDto Documentos,
    ConfirmacaoDoEmailDto? ConfirmacaoDoEmail,
    string ETag,
    ConsultaDeVinculoDto ConsultaDeVinculo);

/// <summary>O que está na tela de um formulário de convocação, para a prévia dos documentos.</summary>
/// <param name="Respostas">As respostas alteradas; a omitida vale como está guardada, e a nula é retirada.</param>
/// <param name="Grupos">As pessoas de cada grupo alterado; o grupo enviado substitui a lista guardada.</param>
public sealed record AvaliacaoDaConvocacaoRequest(
    IReadOnlyDictionary<string, JsonElement>? Respostas = null,
    IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricaoInput>>? Grupos = null);

/// <summary>O que a pessoa guarda de um formulário de convocação sem enviar.</summary>
/// <param name="Respostas">As respostas alteradas; a omitida fica como está guardada, e a nula é retirada.</param>
/// <param name="Grupos">As pessoas de cada grupo alterado; o grupo enviado substitui a lista guardada.</param>
/// <param name="Aceites">Os termos aceitos. A lista substitui a guardada: o termo que não vem nela deixa de estar aceito. No envio do formulário, ela precisa trazer todos os termos aceitos, mesmo os já guardados.</param>
public sealed record RascunhoDaConvocacaoRequest(
    IReadOnlyDictionary<string, JsonElement>? Respostas = null,
    IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricaoInput>>? Grupos = null,
    [property: Description("Os termos aceitos. A lista substitui a guardada: o termo que não vem nela deixa de estar aceito. No envio do formulário, ela precisa trazer todos os termos aceitos, mesmo os já guardados.")]
    IReadOnlyList<AceiteDeTermoInput>? Aceites = null);
