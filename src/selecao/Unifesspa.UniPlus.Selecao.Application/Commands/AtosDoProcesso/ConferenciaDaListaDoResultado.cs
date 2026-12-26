namespace Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;

using Domain.Entities;
using Domain.Enums;
using Domain.Errors;
using Domain.Interfaces;
using Domain.ProcessosSeletivos.Assinantes;
using Domain.ValueObjects;

using Services.DocumentosDoResultado;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Confere o documento do resultado que o pedido de publicação informa e separa as planilhas dele, que o ato publica como anexos depois
/// dos enviados, com os nomes de quem assina gravados no documento.
/// </summary>
/// <remarks>
/// Os arquivos gerados pelo sistema não passam pela conferência dos documentos do ato, que só aceita o que uma pessoa enviou para um ato:
/// quem os escolhe é o documento do resultado, nunca o pedido. Quem publica mantém o processo travado em modo exclusivo desde antes da
/// leitura, então o documento conferido não muda antes de o ato ser gravado. Sem documento informado, nada é lido.
/// </remarks>
public sealed class ConferenciaDaListaDoResultado(
    IDocumentosDoResultadoRepository documentosDoResultado,
    ConferenciaDoDocumentoNaPublicacao naPublicacao,
    IDocumentoAPublicarRepository arquivos)
{
    internal const string Campo = "documentoDoResultadoId";

    private static readonly DomainError NaCorrecao = new(PublicacaoDoResultadoErrorCodes.ListaNaoSeAplica,
        "A correção de um ato publicado não recebe o documento do resultado. Retire o documento do pedido.");

    private static readonly DomainError NoItemSemCalculo = new(PublicacaoDoResultadoErrorCodes.ListaNaoSeAplica,
        "O sistema não calcula o resultado deste item, e a publicação dele não recebe o documento do resultado. Retire o documento do pedido.");

    private static readonly DomainError AssinanteDoDocumento = new(PublicacaoDoResultadoErrorCodes.AssinanteDefinidoNaGeracao,
        "Quem assina o ato vem do documento do resultado informado. Retire o assinante do pedido.");

    private static readonly DomainError AnexosDemais = new(AtoDoProcessoErrorCodes.QuantidadeDeAnexosExcedida,
        $"O ato aceita no máximo {PedidoDosDocumentosDoAto.QuantidadeMaximaDeAnexos} anexos, e as planilhas do documento do resultado contam entre eles.");

    /// <summary>A recusa que depende só do pedido: a correção não recebe o documento do resultado.</summary>
    internal static IReadOnlyList<FieldError> RecusasDaForma(PublicarProdutoDoEditalCommand command) =>
        command.DocumentoDoResultadoId is not null
        && CorrecaoPedida.De(command.AtoCorrigidoId, AtoDoProcesso.ValidarCorrecao(command.AtoCorrigidoId, command.MotivoDaCorrecao))
            .Situacao == SituacaoDaCorrecaoPedida.CorrigeUmAto
            ? [new(Campo, NaCorrecao)]
            : [];

    internal async Task<ListaDoResultadoConferida> ConferirAsync(
        PublicarProdutoDoEditalCommand command, PedidoDoAtoConferido pedido, CalculoNaPublicacaoConferido calculo,
        CancellationToken cancellationToken)
    {
        if (command.DocumentoDoResultadoId is not { } documentoId || pedido.Pedido.Correcao.Situacao != SituacaoDaCorrecaoPedida.SemCorrecao)
            return ListaDoResultadoConferida.Nenhuma;
        if (calculo.NaoExigido)
            return NoItemQueNaoExigeCalculo(command);
        ListaDoResultadoConferida lista = calculo.Calculo is { Item: var item }
            ? await ConferirDocumentoAsync(documentoId, item, pedido.Estado!.Value.Instante.Instante, cancellationToken).ConfigureAwait(false)
            : ListaDoResultadoConferida.Nenhuma;
        return lista with { Recusas = [.. lista.Recusas, .. DoLimite(command, lista), .. DoAssinante(command)] };
    }

    // O documento não se aplica, então o assinante continua obrigatório: a resposta já diz as duas coisas.
    private static ListaDoResultadoConferida NoItemQueNaoExigeCalculo(PublicarProdutoDoEditalCommand command) =>
        string.IsNullOrWhiteSpace(command.Assinante)
            ? ListaDoResultadoConferida.Recusada(new FieldError(Campo, NoItemSemCalculo), AusenciasNosDadosDoAto.Assinante())
            : ListaDoResultadoConferida.Recusada(new FieldError(Campo, NoItemSemCalculo));

    private async Task<ListaDoResultadoConferida> ConferirDocumentoAsync(
        Guid documentoId, OcorrenciaDoItemDoEdital item, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        DocumentoDoResultado? lido = await documentosDoResultado
            .ObterDeCalculoDoItemAsync(item.ProcessoSeletivoId, item.ItemDoEdital, documentoId, cancellationToken).ConfigureAwait(false);

        // A conferência de que o documento continua atual olha só o ciclo dele: o de outro ciclo recebe a resposta do que não existe.
        DocumentoDoResultado? documento = lido?.CicloDoItem == item.CicloDoItem ? lido : null;
        DomainError? recusa = await naPublicacao.RecusaAsync(documento, instante, cancellationToken).ConfigureAwait(false);
        return recusa is null
            ? await ComAsPlanilhasAsync(documento!, cancellationToken).ConfigureAwait(false)
            : ListaDoResultadoConferida.Recusada(new FieldError(Campo, recusa));
    }

    private async Task<ListaDoResultadoConferida> ComAsPlanilhasAsync(DocumentoDoResultado documento, CancellationToken cancellationToken)
    {
        Guid[] daPlanilha =
        [
            .. documento.Arquivos.Where(static a => a.Formato == FormatoDeDocumento.Ods).Select(static a => a.DocumentoAPublicarId),
        ];
        IReadOnlyList<DocumentoAPublicar> registros = await arquivos
            .ListarDoProcessoAsync(documento.ProcessoSeletivoId, daPlanilha, cancellationToken).ConfigureAwait(false);
        AnexoConferido[] planilhas =
        [
            .. daPlanilha.Select(id => registros.Single(registro => registro.Id == id))
                .Select(static registro => new AnexoConferido(registro, registro.NomeArquivo)),
        ];
        return new([], planilhas, AssinantesDaEmissao.NomesNoAto(documento.AssinantesAptos()));
    }

    // Os anexos enviados que sozinhos passam do limite já foram recusados pela forma do pedido.
    private static FieldError[] DoLimite(PublicarProdutoDoEditalCommand command, ListaDoResultadoConferida lista)
    {
        int enviados = command.Anexos?.Count ?? 0;
        return enviados <= PedidoDosDocumentosDoAto.QuantidadeMaximaDeAnexos
            && enviados + lista.Planilhas.Count > PedidoDosDocumentosDoAto.QuantidadeMaximaDeAnexos
            ? [new(PedidoDosDocumentosDoAto.CampoDosAnexos, AnexosDemais)]
            : [];
    }

    private static FieldError[] DoAssinante(PublicarProdutoDoEditalCommand command) =>
        string.IsNullOrWhiteSpace(command.Assinante) ? [] : [new(AusenciasNosDadosDoAto.CampoDoAssinante, AssinanteDoDocumento)];
}
