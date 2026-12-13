namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Domain.Entities;

using Kernel.Results;

using Services;

/// <summary>O que a conferência da operação resolveu, e as causas que recusaram o que ela não resolveu.</summary>
internal sealed record OperacaoConferida(
    DocumentosConferidos Documentos, DadosConferidos Dados, CondicoesConferidas Condicoes)
{
    /// <summary>As causas que apontam o documento da configuração: o edital e os documentos, na ordem da conferência.</summary>
    public IReadOnlyList<FieldError> CausasDosDocumentos => Documentos.Causas;

    /// <summary>As causas que apontam o campo do pedido, e não o documento da configuração.</summary>
    public IReadOnlyList<FieldError> CausasDoPedido => Documentos.CausasDoPedido;

    /// <summary>As causas dos dados que a versão congela.</summary>
    public IReadOnlyList<FieldError> CausasDosDados => Dados.Causas;
}

/// <summary>
/// O que só a operação confere sobre a configuração já conferida: o edital e os documentos, os dados que a versão congela e,
/// na retificação, as condições dela.
/// Cada conferência roda sempre e acumula a sua causa; só deixa de rodar a que lê o dado que
/// outra recusou (<see cref="ConferenciaDosDocumentosDaOperacao"/> e <see cref="ConferenciaDosDadosDaVersao"/>).
/// Se os cadastros forem recusados, ainda confere os anexos, o período de inscrição e as condições da retificação disponíveis.
/// </summary>
public sealed class ConferenciaDaOperacaoAoCongelar(
    ConferenciaDosDocumentosDaOperacao documentos,
    ConferenciaDasCondicoesDaRetificacao condicoes)
{
    internal Task<CondicoesConferidas> ConferirAsCondicoesAsync(
        ProcessoSeletivo processo, InstanteDoComando instante, OrigemDoCongelamento origem, CancellationToken cancellationToken) =>
        origem.ConferirCondicoesAsync(condicoes, processo, instante, cancellationToken);

    internal async Task<(IReadOnlyList<FieldError> DoPedido, CondicoesConferidas Condicoes)> ConferirComCadastroRecusadoAsync(
        ProcessoSeletivo processo, EditalDeclarado edital, AtoEDocumentoConferidos ato, OrigemDoCongelamento origem, CancellationToken cancellationToken)
    {
        AnexosConferidos anexos = await documentos.ConferirOsAnexosComCadastroRecusadoAsync(processo, edital, origem, cancellationToken).ConfigureAwait(false);
        PeriodoDeInscricaoConferido periodo = ResolucaoDoPeriodoDeInscricao.Resolver(processo, edital.PeriodoInscricaoInicio, edital.PeriodoInscricaoFim);
        CondicoesConferidas conferidas = await ConferirAsCondicoesAsync(processo, ato.Publicacao, origem, cancellationToken).ConfigureAwait(false);
        return ([.. anexos.Recusas, .. periodo.Recusas], conferidas);
    }

    internal async Task<OperacaoConferida> ConferirAsync(
        ProcessoSeletivo processo,
        EditalDeclarado edital,
        AtoEDocumentoConferidos ato,
        OrigemDoCongelamento origem,
        LeiturasDoCongelamento lidos,
        CancellationToken cancellationToken)
    {
        EditalResolvido pedido = await documentos.ConferirOPedidoAsync(processo, edital, ato, origem, cancellationToken).ConfigureAwait(false);
        ReferenciasDaOperacao referencias = ReferenciasDaOperacao.DoEnvio(ato, pedido.Periodo);
        ConferenciaDoDocumento conferido = await ConferirODocumentoAsync(processo, referencias, origem, lidos, cancellationToken).ConfigureAwait(false);
        DocumentosConferidos reunidos = new(pedido.Dados, conferido.Documento.Conformidade, conferido.Documento.TiposDeAto, conferido.Documento.Causas, pedido.Recusas);
        return new OperacaoConferida(reunidos, conferido.Dados, conferido.Condicoes);
    }

    internal async Task<ConferenciaDoDocumento> ConferirODocumentoAsync(
        ProcessoSeletivo processo, ReferenciasDaOperacao referencias, OrigemDoCongelamento origem,
        LeiturasDoCongelamento lidos, CancellationToken cancellationToken)
    {
        DocumentoConferido documento = await documentos.ConferirODocumentoAsync(processo, referencias, origem, lidos, cancellationToken).ConfigureAwait(false);
        DadosConferidos dados = ConferenciaDosDadosDaVersao.Conferir(processo, lidos);
        CondicoesConferidas conferidas = await ConferirAsCondicoesAsync(processo, referencias.Instante, origem, cancellationToken).ConfigureAwait(false);
        return new ConferenciaDoDocumento(documento, dados, conferidas);
    }
}

internal sealed record ConferenciaDoDocumento(DocumentoConferido Documento, DadosConferidos Dados, CondicoesConferidas Condicoes);
