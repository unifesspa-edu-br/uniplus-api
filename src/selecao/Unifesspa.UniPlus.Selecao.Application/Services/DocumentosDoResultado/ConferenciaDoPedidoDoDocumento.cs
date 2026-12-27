namespace Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Assinantes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Confere se o documento do resultado de um item do edital pode ser gerado do último cálculo da classificação.</summary>
/// <remarks>
/// Não autoriza e não trava: quem chama decide a permissão antes. A conferência completa, que lê as inscrições, é feita sem trava. O que
/// outra pessoa pode ter mudado depois dela é conferido de novo por <see cref="ReconferirAsync"/>, com as travas.
/// </remarks>
public sealed class ConferenciaDoPedidoDoDocumento(
    ConfiguracaoVigenteDoProcesso configuracoes, LeituraDoResultadoPublicado resultadoPublicado, ConferenciaDoCalculoDoDocumento doCalculo,
    ILeitorDoUltimoCalculoDaClassificacao ultimos, LeituraDosDadosDoDocumento leitura, ConferenciaDosAssinantesDoResultado assinantes)
    : IConferenciaDoPedido<PedirDocumentoDoResultadoCommand>
{
    private static readonly DomainError CalculoMudou = new("uniplus.concorrencia.conflito",
        "Outro cálculo da classificação foi registrado enquanto o pedido era conferido, e nada foi gravado. Repita a operação.");

    private static readonly DomainError JaPublicado = new(
        PublicacaoDoResultadoErrorCodes.ResultadoJaPublicado, "O resultado deste item já foi publicado neste ciclo e não aceita novo documento.");

    /// <summary>A conferência completa. Nada é lido antes de confirmar que a versão vigente é a que autorizou o pedido.</summary>
    /// <returns>O pedido conferido, ou tudo o que impede gerar o documento, sem dizer de quem são as recusas.</returns>
    async Task<Result<PedidoConferido>> IConferenciaDoPedido<PedirDocumentoDoResultadoCommand>.ConferirAsync(
        PedirDocumentoDoResultadoCommand pedido, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        Result<ConfiguracaoVigente> vigente = await LerAutorizadaAsync(
            pedido.ProcessoSeletivoId, pedido.Item.VersaoConfiguracaoId, instante, cancellationToken).ConfigureAwait(false);
        if (vigente.IsFailure) return Result<PedidoConferido>.Failure(vigente.Error!);
        DomainError? publicado = await RecusaDoItemJaPublicadoAsync(pedido, vigente.Value!, cancellationToken).ConfigureAwait(false);
        return publicado is null
            ? await ConferirOCalculoEOsAssinantesAsync(pedido, vigente.Value!, instante, cancellationToken).ConfigureAwait(false)
            : Result<PedidoConferido>.Failure(publicado);
    }

    /// <summary>
    /// Confere de novo só o que se lê depressa. Quem chama mantém, desde antes, a trava do processo e a do cálculo da classificação
    /// (<c>TravarParaCalcularAClassificacaoAsync</c>), e com elas o que é do processo não muda até o fim da transação.
    /// O cadastro de assinantes não é travado: vale o que for lido aqui, que é o que o documento guarda.
    /// </summary>
    /// <remarks>
    /// Pareceres, notas, respostas e situação das inscrições não são relidos: se mudaram, o resumo do documento já não corresponde aos dados,
    /// e a geração o descarta.
    /// </remarks>
    /// <param name="instante">Lido depois das duas travas.</param>
    /// <returns>Quem assina o documento agora, ou a primeira recusa, quando o pedido já não pode ser gravado.</returns>
    internal async Task<Result<AssinantesDaEmissao>> ReconferirAsync(
        PedidoConferido pedido, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        Result<ConfiguracaoVigente> vigente = await LerAutorizadaAsync(
            pedido.ProcessoId, pedido.VersaoConfiguracaoId, instante, cancellationToken).ConfigureAwait(false);
        if (vigente.IsFailure) return Result<AssinantesDaEmissao>.Failure(vigente.Error!);
        DomainError? recusa = await RecusaPelasMudancasAsync(pedido, vigente.Value!.NumeroDaVersao, cancellationToken).ConfigureAwait(false);
        return recusa is null
            ? await assinantes.ConferirAsync(vigente.Value.Configuracao, pedido.Fase, cancellationToken).ConfigureAwait(false)
            : Result<AssinantesDaEmissao>.Failure(recusa);
    }

    private async Task<DomainError?> RecusaPelasMudancasAsync(PedidoConferido pedido, int numeroDaVersao, CancellationToken cancellationToken)
    {
        Guid calculoId = ((CalculoDeOrigem)pedido.Origem).CalculoId;
        IdentidadeDoItemDoEdital item = IdentidadeDoItemDoEdital.DaChaveGravada(pedido.Item.ItemDoEdital);
        return await RecusaPorJaPublicadoAsync(pedido.ProcessoId, item, numeroDaVersao, cancellationToken).ConfigureAwait(false)
            ?? await RecusaPorOutroCalculoAsync(pedido.Item, calculoId, cancellationToken).ConfigureAwait(false);
    }

    // Uma retificação pode ter mudado a unidade responsável pela fase depois da decisão de acesso.
    private async Task<Result<ConfiguracaoVigente>> LerAutorizadaAsync(
        Guid processoId, Guid versaoAutorizada, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        Result<ConfiguracaoVigente> vigente = await configuracoes.LerAsync(processoId, instante, cancellationToken).ConfigureAwait(false);
        return vigente.IsSuccess && vigente.Value!.VersaoConfiguracaoId != versaoAutorizada
            ? Result<ConfiguracaoVigente>.Failure(AtoAutorizadoDaBanca.ConfiguracaoMudou)
            : vigente;
    }

    // A recusa vem antes da leitura das inscrições, que é cara. O item que não decide a classificação segue para as demais conferências.
    private async Task<DomainError?> RecusaDoItemJaPublicadoAsync(
        PedirDocumentoDoResultadoCommand pedido, ConfiguracaoVigente vigente, CancellationToken cancellationToken) =>
        ProjecaoDosProdutosPrevistos.ProdutoDeclarado(vigente.Configuracao, pedido.Item.ProdutoId) is { DecideClassificacao: true } declarado
            ? await RecusaPorJaPublicadoAsync(pedido.ProcessoSeletivoId, declarado.Item, vigente.NumeroDaVersao, cancellationToken)
                .ConfigureAwait(false)
            : null;

    // A falha da leitura é recusa. O resultado publicado sem cálculo não impede o pedido por si.
    private async Task<DomainError?> RecusaPorJaPublicadoAsync(
        Guid processoId, IdentidadeDoItemDoEdital item, int numeroDaVersao, CancellationToken cancellationToken)
    {
        Result<ResultadoPublicadoDoItem> lido = await resultadoPublicado.LerAsync(processoId, item, numeroDaVersao, cancellationToken).ConfigureAwait(false);
        if (lido.IsFailure) return lido.Error;
        return lido.Value is ResultadoPublicadoDoItem.ComCalculo ? JaPublicado : null;
    }

    private async Task<DomainError?> RecusaPorOutroCalculoAsync(
        OcorrenciaDoItemDoEdital item, Guid calculoId, CancellationToken cancellationToken)
    {
        UltimoCalculoDaClassificacao? ultimo = await ultimos.LerAsync(item, cancellationToken).ConfigureAwait(false);
        return ultimo?.Id == calculoId ? null : CalculoMudou;
    }

    // As recusas saem juntas: quem corrige o cálculo já fica sabendo que falta quem assine.
    private async Task<Result<PedidoConferido>> ConferirOCalculoEOsAssinantesAsync(
        PedirDocumentoDoResultadoCommand pedido, ConfiguracaoVigente vigente, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        Result<CalculoDoDocumentoConferido> conferido = await doCalculo.ConferirAsync(
            pedido.ProcessoSeletivoId, pedido.Item.ProdutoId, vigente, instante, cancellationToken).ConfigureAwait(false);
        if (conferido.IsFailure) return Result<PedidoConferido>.Failure(conferido.Error!);
        Result<AssinantesDaEmissao> assinam = await assinantes
            .ConferirAsync(vigente.Configuracao, pedido.Item.Fase, cancellationToken).ConfigureAwait(false);
        FieldError[] recusas =
        [
            .. conferido.Value!.Recusas.Select(static recusa => new FieldError(null, recusa)),
            .. assinam.IsFailure ? assinam.Errors : [],
        ];
        return recusas.Length > 0
            ? Result<PedidoConferido>.ValidationFailure(recusas)
            : await ComOResumoAsync(pedido, conferido.Value.Item!, conferido.Value.Calculo!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<PedidoConferido>> ComOResumoAsync(PedirDocumentoDoResultadoCommand pedido, OcorrenciaDoItemDoEdital item,
        CalculoDaClassificacao calculo, CancellationToken cancellationToken)
    {
        Result<DadosLidosDoDocumento> lidos = await leitura.LerAsync(item, calculo, cancellationToken).ConfigureAwait(false);
        return lidos.IsFailure
            ? Result<PedidoConferido>.Failure(lidos.Error!)
            : Result<PedidoConferido>.Success(new(pedido.ProcessoSeletivoId, pedido.Item.VersaoConfiguracaoId, pedido.Item.Fase, item,
                new CalculoDeOrigem(calculo.Id), lidos.Value!.ResumoSemAssinantes));
    }
}
