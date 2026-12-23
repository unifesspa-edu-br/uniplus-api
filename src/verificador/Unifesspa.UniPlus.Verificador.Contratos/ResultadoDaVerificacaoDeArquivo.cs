namespace Unifesspa.UniPlus.Verificador.Contratos;

/// <summary>
/// O veredicto que o verificador devolve pela fila de resultados. Nunca traz o conteúdo nem o
/// nome da ameaça, que fica só no log do verificador.
/// </summary>
/// <param name="ArquivoId">O arquivo do pedido.</param>
/// <param name="Veredicto">O desfecho da verificação.</param>
/// <param name="Motivo">Por que foi recusado; <see cref="MotivoDaRecusa.NaoSeAplica"/> fora da recusa.</param>
/// <param name="HashSha256">O SHA-256 do conteúdo verificado; só no verificado.</param>
/// <param name="TamanhoBytes">O tamanho do conteúdo verificado; só no verificado.</param>
/// <param name="Formato">O formato conferido no conteúdo; só no verificado.</param>
/// <param name="InicioConferido">
/// Verdadeiro só quando o pedido trouxe o <see cref="PedidoDeVerificacaoDeArquivo.InicioEsperado"/> e a comparação
/// passou. Quem pediu a comparação não aceita o verificado com <see langword="false"/>: um verificador que não conhece a
/// comparação ignora o pedido dela. A entrega repetida responde pelo que foi gravado na promoção, sem reler o arquivo: quando
/// veio <see langword="false"/>, a comparação só se faz com um novo envio.
/// </param>
public sealed record ResultadoDaVerificacaoDeArquivo(
    Guid ArquivoId,
    VeredictoDaVerificacao Veredicto,
    MotivoDaRecusa Motivo,
    string? HashSha256,
    long? TamanhoBytes,
    FormatoDoArquivo? Formato,
    bool InicioConferido = false);
