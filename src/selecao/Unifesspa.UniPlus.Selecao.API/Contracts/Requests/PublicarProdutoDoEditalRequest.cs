namespace Unifesspa.UniPlus.Selecao.API.Contracts.Requests;

using System.ComponentModel;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;

/// <summary>
/// Corpo de <see cref="Controllers.ProdutosPrevistosDoProcessoController.Publicar"/> — omite o processo e o
/// item, que vêm da rota. O tipo do ato não é declarado: sai do item que o edital congelou.
/// </summary>
/// <param name="Numero">Número que o documento declara, quando o tipo o tem.</param>
/// <param name="DataDoAto">Data que o documento declara; não conta para prazo, vigência nem escolha do tipo de ato.</param>
/// <param name="DocumentoPrincipalId">O documento a publicar confirmado que é o principal, sempre PDF.</param>
/// <param name="Assinante">
/// Quem assina o ato. Obrigatório quando <paramref name="DocumentoDoResultadoId"/> não é informado; com ele, os nomes são os gravados no
/// documento, e o pedido não os traz.
/// </param>
/// <param name="ArquivosAssinados">As partes em PDF e os arquivos assinados confirmados que as substituem.</param>
/// <param name="Anexos">Os anexos, na ordem em que o ato os apresenta, até 22. Ausente ou vazio quando não há.</param>
/// <param name="PoliticaDeDivulgacaoConfirmada">
/// Confirma que o PDF segue a política de divulgação do certame que a versão atual do processo congelou
/// (<c>politicaDeDivulgacao</c> da consulta dos itens). Obrigatória quando o tipo do item é resultado, na
/// publicação e na correção; o sistema não confere o conteúdo do PDF.
/// </param>
/// <param name="AtoCorrigidoId">A publicação do item que este ato corrige, quando é errata ou retificação.</param>
/// <param name="MotivoDaCorrecao">Motivo da correção; obrigatório junto com <paramref name="AtoCorrigidoId"/>.</param>
/// <param name="DocumentoDoResultadoId">
/// O documento do resultado do item, pronto, cujos PDFs assinados e planilhas o ato publica depois dos anexos enviados; juntos, até 22. Só vale na
/// primeira publicação de um item que exige o cálculo da classificação.
/// </param>
public sealed record PublicarProdutoDoEditalRequest(
    [property: ObrigatorioNoContrato]
    [property: Description("Obrigatório; ausente ou nulo é recusado (422).")]
    DateOnly? DataDoAto,
    [property: ObrigatorioNoContrato]
    [property: Description("Obrigatório; ausente ou nulo é recusado (422).")]
    Guid? DocumentoPrincipalId,
    [property: Description("Obrigatório quando documentoDoResultadoId não é informado; com ele, não é enviado.")]
    string? Assinante = null,
    string? Numero = null,
    IReadOnlyList<AnexoDoAtoRequest>? Anexos = null,
    bool PoliticaDeDivulgacaoConfirmada = false,
    Guid? AtoCorrigidoId = null,
    string? MotivoDaCorrecao = null,
    [property: Description("Documento do resultado pronto do item: o ato publica os PDFs assinados e as planilhas, e o campo `assinante` recebe os nomes gravados no documento.")]
    Guid? DocumentoDoResultadoId = null,
    IReadOnlyList<ArquivoAssinadoDoAto>? ArquivosAssinados = null)
{
    internal PublicarProdutoDoEditalCommand ParaComando(Guid processoSeletivoId, Guid produtoId) => new(
        processoSeletivoId, produtoId, Numero, DataDoAto, Assinante, DocumentoPrincipalId,
        AnexoDoAtoRequest.ParaComando(Anexos), PoliticaDeDivulgacaoConfirmada, AtoCorrigidoId, MotivoDaCorrecao, DocumentoDoResultadoId, ArquivosAssinados);
}
