namespace Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;

using Domain.Entities;
using Domain.Enums;
using Domain.Errors;
using Domain.Interfaces;
using Domain.ProcessosSeletivos.Assinantes;
using Domain.ValueObjects;

using Services.DocumentosDoResultado;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Confere o documento do resultado e separa os PDFs assinados e as planilhas para publicação depois dos anexos enviados,
/// com os nomes de quem assina gravados no documento.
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
    private const string CampoDosAssinados = "arquivosAssinados";

    private static readonly DomainError NaCorrecao = new(PublicacaoDoResultadoErrorCodes.ListaNaoSeAplica,
        "A correção de um ato publicado não recebe o documento do resultado nem seus arquivos assinados. Retire-os do pedido.");

    private static readonly DomainError NoItemSemCalculo = new(PublicacaoDoResultadoErrorCodes.ListaNaoSeAplica,
        "O sistema não calcula o resultado deste item, e a publicação dele não recebe o documento do resultado nem seus arquivos assinados. Retire-os do pedido.");

    private static readonly DomainError SemDocumento = new(PublicacaoDoResultadoErrorCodes.DocumentoNaoGerado,
        "O documento do resultado não foi gerado.");

    private static readonly DomainError AssinanteDoDocumento = new(PublicacaoDoResultadoErrorCodes.AssinanteDefinidoNaGeracao,
        "Quem assina o ato vem do documento do resultado informado. Retire o assinante do pedido.");

    private static readonly DomainError AnexosDemais = new(AtoDoProcessoErrorCodes.QuantidadeDeAnexosExcedida,
        $"O ato aceita no máximo {PedidoDosDocumentosDoAto.QuantidadeMaximaDeAnexos} anexos, e os arquivos do documento do resultado contam entre eles.");

    /// <summary>A recusa que depende só do pedido: a correção não recebe o documento do resultado.</summary>
    internal static IReadOnlyList<FieldError> RecusasDaForma(PublicarProdutoDoEditalCommand command) =>
        command.InformaODocumentoDoResultado
        && CorrecaoPedida.De(command.AtoCorrigidoId, AtoDoProcesso.ValidarCorrecao(command.AtoCorrigidoId, command.MotivoDaCorrecao))
            .Situacao == SituacaoDaCorrecaoPedida.CorrigeUmAto
            ? [new(CampoInformado(command), NaCorrecao)]
            : [];

    internal async Task<ListaDoResultadoConferida> ConferirAsync(
        PublicarProdutoDoEditalCommand command, PedidoDoAtoConferido pedido, CalculoNaPublicacaoConferido calculo,
        CancellationToken cancellationToken)
    {
        if (pedido.Pedido.Correcao.Situacao != SituacaoDaCorrecaoPedida.SemCorrecao)
            return ListaDoResultadoConferida.Nenhuma;
        if (calculo.NaoExigido && command.InformaODocumentoDoResultado)
            return NoItemQueNaoExigeCalculo(command);
        if (command.DocumentoDoResultadoId is not { } documentoId)
            return command.ArquivosAssinados is null ? ListaDoResultadoConferida.Nenhuma : ListaDoResultadoConferida.Recusada(new FieldError(Campo, SemDocumento));
        ListaDoResultadoConferida lista = calculo.Calculo is { Item: var item }
            ? await ConferirDocumentoAsync(documentoId, item, pedido.Estado!.Value.Instante.Instante, command.ArquivosAssinados, cancellationToken).ConfigureAwait(false)
            : ListaDoResultadoConferida.Nenhuma;
        return lista with { Recusas = [.. lista.Recusas, .. DoLimite(command, lista), .. DosNomes(pedido, lista), .. DoAssinante(command)] };
    }

    // O documento não se aplica, então o assinante continua obrigatório: a resposta já diz as duas coisas.
    private static ListaDoResultadoConferida NoItemQueNaoExigeCalculo(PublicarProdutoDoEditalCommand command) =>
        command.DocumentoDoResultadoId is not null && string.IsNullOrWhiteSpace(command.Assinante)
            ? ListaDoResultadoConferida.Recusada(new FieldError(CampoInformado(command), NoItemSemCalculo), AusenciasNosDadosDoAto.Assinante())
            : ListaDoResultadoConferida.Recusada(new FieldError(CampoInformado(command), NoItemSemCalculo));

    private static string CampoInformado(PublicarProdutoDoEditalCommand command) =>
        command.DocumentoDoResultadoId is null ? CampoDosAssinados : Campo;

    private async Task<ListaDoResultadoConferida> ConferirDocumentoAsync(
        Guid documentoId, OcorrenciaDoItemDoEdital item, DateTimeOffset instante, IReadOnlyList<ArquivoAssinadoDoAto>? pares, CancellationToken cancellationToken)
    {
        DocumentoDoResultado? lido = await documentosDoResultado
            .ObterDeCalculoDoItemAsync(item.ProcessoSeletivoId, item.ItemDoEdital, documentoId, cancellationToken).ConfigureAwait(false);

        // A conferência de que o documento continua atual olha só o ciclo dele: o de outro ciclo recebe a resposta do que não existe.
        DocumentoDoResultado? documento = lido?.CicloDoItem == item.CicloDoItem ? lido : null;
        DomainError? recusa = await naPublicacao.RecusaAsync(documento, instante, cancellationToken).ConfigureAwait(false);
        return recusa is null
            ? await ComOsArquivosAsync(documento!, pares, cancellationToken).ConfigureAwait(false)
            : ListaDoResultadoConferida.Recusada(new FieldError(Campo, recusa));
    }

    private async Task<ListaDoResultadoConferida> ComOsArquivosAsync(
        DocumentoDoResultado documento, IReadOnlyList<ArquivoAssinadoDoAto>? pares, CancellationToken cancellationToken)
    {
        Guid[] ids = [.. documento.Arquivos.Select(static a => a.DocumentoAPublicarId)];
        IReadOnlyList<DocumentoAPublicar> registros = await arquivos
            .ListarDoProcessoAsync(documento.ProcessoSeletivoId, ids, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<DocumentoAPublicar> assinados = await arquivos
            .ListarAssinadosDosArquivosAsync(documento.ProcessoSeletivoId, ids, cancellationToken).ConfigureAwait(false);
        (IReadOnlyList<FieldError> recusas, IReadOnlyDictionary<Guid, DocumentoAPublicar> aceitos) =
            ConferenciaDosArquivosAssinados.Conferir(documento, pares, assinados);
        return MontarLista(documento, registros, recusas, aceitos);
    }

    private static ListaDoResultadoConferida MontarLista(DocumentoDoResultado documento, IReadOnlyList<DocumentoAPublicar> registros,
        IReadOnlyList<FieldError> recusas, IReadOnlyDictionary<Guid, DocumentoAPublicar> aceitos)
    {
        ArquivoDoResultado[] partes = [.. documento.Arquivos.Where(static a => a.Formato == FormatoDeDocumento.Pdf)];
        AnexoConferido[] anexos = [.. partes.Where(a => aceitos.ContainsKey(a.Id))
            .Select(a => new AnexoConferido(aceitos[a.Id], registros.Single(r => r.Id == a.DocumentoAPublicarId).NomeArquivo)),
            .. documento.Arquivos.Where(static a => a.Formato == FormatoDeDocumento.Ods)
                .Select(a => registros.Single(r => r.Id == a.DocumentoAPublicarId)).Select(static r => new AnexoConferido(r, r.NomeArquivo))];
        string[] nomes = [.. documento.Arquivos.Select(a => registros.Single(r => r.Id == a.DocumentoAPublicarId).NomeArquivo)];
        return new(recusas, anexos, AssinantesDaEmissao.NomesNoAto(documento.AssinantesAptos())) { NomesGerados = nomes };
    }

    // Os anexos enviados que sozinhos passam do limite já foram recusados pela forma do pedido.
    private static FieldError[] DoLimite(PublicarProdutoDoEditalCommand command, ListaDoResultadoConferida lista)
    {
        int enviados = command.Anexos?.Count ?? 0;
        return enviados <= PedidoDosDocumentosDoAto.QuantidadeMaximaDeAnexos
            && enviados + lista.NomesGerados.Count > PedidoDosDocumentosDoAto.QuantidadeMaximaDeAnexos
            ? [new(PedidoDosDocumentosDoAto.CampoDosAnexos, AnexosDemais)]
            : [];
    }

    private static FieldError[] DosNomes(PedidoDoAtoConferido pedido, ListaDoResultadoConferida lista)
    {
        HashSet<string> nomes = new(lista.NomesGerados.Select(NomeDoAnexoPublicado.Normalizar), NomeDoAnexoPublicado.Comparador);
        return [.. pedido.Documentos.NomesDosAnexos.Where(anexo => nomes.Contains(NomeDoAnexoPublicado.Normalizar(anexo.Nome)))
            .Select(static anexo => new FieldError(anexo.Campo, new(AtoDoProcessoErrorCodes.AnexoNomeRepetido, MensagensDoDocumentoAPublicar.AnexoNomeRepetido)))];
    }

    private static FieldError[] DoAssinante(PublicarProdutoDoEditalCommand command) =>
        string.IsNullOrWhiteSpace(command.Assinante) ? [] : [new(AusenciasNosDadosDoAto.CampoDoAssinante, AssinanteDoDocumento)];
}
