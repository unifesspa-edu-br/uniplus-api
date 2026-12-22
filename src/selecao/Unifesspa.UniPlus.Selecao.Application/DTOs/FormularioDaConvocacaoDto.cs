namespace Unifesspa.UniPlus.Selecao.Application.DTOs;

using System.Text.Json;

/// <summary>Um formulário de uma convocação, como a pessoa o vê para preencher.</summary>
/// <param name="Formulario">O formulário na versão do edital fixada na chamada.</param>
/// <param name="Resumo">O prazo de envio e em que ponto está.</param>
/// <param name="Respostas">As respostas guardadas, deste formulário.</param>
/// <param name="Grupos">As pessoas guardadas em cada grupo, deste formulário.</param>
/// <param name="Aceites">Os termos aceitos nesta convocação.</param>
/// <param name="DadosConhecidos">Os dados que o formulário usa e não pergunta, como a modalidade da convocação.</param>
/// <param name="Documentos">Os documentos que o edital exige, diante das respostas guardadas.</param>
public sealed record FormularioDaConvocacaoDto(
    FormularioApresentadoDoProcessoDto Formulario,
    FormularioDaConvocacaoResumoDto Resumo,
    IReadOnlyDictionary<string, JsonElement> Respostas,
    IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricaoInput>> Grupos,
    IReadOnlyList<AceiteDeTermoInput> Aceites,
    IReadOnlyDictionary<string, JsonElement> DadosConhecidos,
    DocumentosDaInscricaoDto Documentos);

/// <summary>O que está na tela de um formulário de convocação, para a prévia dos documentos.</summary>
/// <param name="Respostas">As respostas alteradas; a omitida vale como está guardada, e a nula é retirada.</param>
/// <param name="Grupos">As pessoas de cada grupo alterado; o grupo enviado substitui a lista guardada.</param>
public sealed record AvaliacaoDaConvocacaoRequest(
    IReadOnlyDictionary<string, JsonElement>? Respostas = null,
    IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricaoInput>>? Grupos = null);
