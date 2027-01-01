namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Domain.Entities;

using Kernel.Results;

using Services;

/// <summary>O que a conferência da operação resolveu, e as causas que recusaram o que ela não resolveu.</summary>
internal sealed record OperacaoConferida(
    DocumentosConferidos? Documentos, DadosConferidos? Dados, CondicoesConferidas Condicoes,
    IReadOnlyList<FieldError> CausasDoPedido);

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
    private Task<CondicoesConferidas> ConferirAsCondicoesAsync(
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

    internal async Task<OperacaoConferida> ConferirODocumentoAsync(
        ProcessoSeletivo processo, ReferenciasDaOperacao referencias, OrigemDoCongelamento origem,
        LeiturasDoCongelamento? lidos, EditalDeclarado? edital, AtoEDocumentoConferidos? ato, CancellationToken cancellationToken)
    {
        if (lidos is null && edital is not null && ato is { } atoDoEnvio)
        {
            (IReadOnlyList<FieldError> DoPedido, CondicoesConferidas Condicoes) recusadas =
                await ConferirComCadastroRecusadoAsync(processo, edital, atoDoEnvio, origem, cancellationToken).ConfigureAwait(false);
            return new OperacaoConferida(null, null, recusadas.Condicoes, recusadas.DoPedido);
        }
        EditalResolvido? pedido = edital is not null && ato is { } atoResolvido
            ? await documentos.ConferirOPedidoAsync(processo, edital, atoResolvido, origem, cancellationToken).ConfigureAwait(false)
            : null;
        if (pedido is not null && ato is { } atoComPeriodo)
        {
            referencias = ReferenciasDaOperacao.DoEnvio(atoComPeriodo, pedido.Periodo);
        }
        return await ConferirComPedidoAsync(processo, referencias, origem, lidos, pedido, cancellationToken).ConfigureAwait(false);
    }

    private async Task<OperacaoConferida> ConferirComPedidoAsync(
        ProcessoSeletivo processo, ReferenciasDaOperacao referencias, OrigemDoCongelamento origem,
        LeiturasDoCongelamento? lidos, EditalResolvido? pedido, CancellationToken cancellationToken)
    {
        IReadOnlyList<FieldError> causasDoPedido = pedido?.Recusas ?? [];
        CondicoesConferidas condicoesConferidas;
        if (lidos is null)
        {
            condicoesConferidas = await ConferirAsCondicoesAsync(processo, referencias.Instante, origem, cancellationToken).ConfigureAwait(false);
            return new OperacaoConferida(null, null, condicoesConferidas, causasDoPedido);
        }
        DocumentoConferido documento = await documentos.ConferirODocumentoAsync(processo, referencias, origem, lidos, cancellationToken).ConfigureAwait(false);
        DadosConferidos dados = ConferenciaDosDadosDaVersao.Conferir(processo, origem.DeclaracaoConferida(processo), lidos);
        condicoesConferidas = await ConferirAsCondicoesAsync(processo, referencias.Instante, origem, cancellationToken).ConfigureAwait(false);
        DocumentosConferidos reunidos = new(pedido?.Dados, documento.Conformidade, documento.TiposDeAto, documento.Causas);
        return new OperacaoConferida(reunidos, dados, condicoesConferidas, causasDoPedido);
    }
}
