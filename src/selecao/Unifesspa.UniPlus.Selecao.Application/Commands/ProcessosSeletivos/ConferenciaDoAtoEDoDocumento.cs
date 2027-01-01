namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Abstractions;

using Domain.AnexosDoEdital;
using Domain.Entities;
using Domain.Interfaces;
using Domain.ValueObjects;

using Kernel.Results;

using Services;

using Unifesspa.UniPlus.Publicacoes.Contracts;

/// <summary>
/// O ato declarado, o documento do edital, o tipo do ato conferido, os atos criadores da linhagem do processo e o
/// instante em que a operação publica, o único que ela usa.
/// </summary>
internal readonly record struct AtoEDocumentoConferidos(
    DadosDoAtoCompletos Ato,
    DocumentoAPublicar Documento,
    TipoAtoPublicadoView TipoDoAto,
    IReadOnlyList<Guid> AtosDaLinhagem,
    InstanteDoComando Publicacao)
{
    internal IReadOnlyList<FieldError> RecusasDaReferencia { get; init; } = [];
}

/// <summary>
/// O que as três transições que congelam uma versão conferem antes de qualquer escrita: o documento
/// confirmado e o tipo do ato no catálogo de Publicações. A vaga que a linhagem reserva sobre o certame é conferida
/// pelo registro do ato, na mesma transação da publicação. Os atributos conferidos do tipo seguem ao registro por
/// valor, porque reler o catálogo faria a decisão valer outra coisa. O instante da operação é lido aqui, uma só vez,
/// depois da trava do processo que o handler já tomou e antes de qualquer consulta, e o tipo do ato vigora no dia
/// civil dele no fuso institucional: a data que o documento declara não escolhe o tipo. A origem diz qual instante
/// vale: na retificação, o efetivo, que não precede a vigência da versão sucedida. Sem o fuso institucional, a falha
/// é da instituição e responde sozinha. Com o instante, a forma do pedido, o documento do edital e o tipo do ato não
/// dependem uns dos outros: as recusas de cada um se somam na mesma resposta, cada uma no campo do pedido que a
/// corrige, e a falta do campo de um só impede a consulta dele.
/// </summary>
public sealed class ConferenciaDoAtoEDoDocumento(
    IDocumentoAPublicarRepository documentos,
    IProcessoSeletivoRepository processos,
    IAtoDoProcessoRepository atos,
    ConferenciaDoTipoDeAto tiposDeAto,
    ConferenciaDosAnexosDoEdital anexos,
    LeituraDoInstanteDoComando instantes)
{
    internal async Task<EditalDeclarado> ComAnexosGuardadosAsync(Guid processoId, EditalDeclarado edital, CancellationToken cancellationToken)
    {
        IReadOnlyList<DocumentoAPublicar> guardados = await documentos.ListarAnexosNaoPublicadosAsync(processoId, cancellationToken).ConfigureAwait(false);
        return edital with
        {
            Anexos = [.. guardados.Select(static documento =>
            new AnexoSolicitadoDoEdital(documento.Id, documento.NomeNoEdital))]
        };
    }

    internal async Task<Result<AtoEDocumentoConferidos>> ConferirAsync(
        Guid processoId,
        EditalDeclarado edital,
        DadosDoAto? ato,
        OrigemDoCongelamento origem,
        CancellationToken cancellationToken,
        ProcessoSeletivo? processo = null)
    {
        Result<InstanteDoComando> instante = origem.LerOInstante(instantes);

        return instante.IsFailure
            ? Result<AtoEDocumentoConferidos>.Failure(instante.Error!)
            : await ConferirNoInstanteAsync(processoId, edital, ato, origem, instante.Value, processo, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<AtoEDocumentoConferidos>> ConferirNoInstanteAsync(
        Guid processoId,
        EditalDeclarado edital,
        DadosDoAto? ato,
        OrigemDoCongelamento origem,
        InstanteDoComando instante,
        ProcessoSeletivo? processo,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<FieldError> ausentes = AusenciasNaDeclaracaoDoEdital.Listar(edital.DocumentoEditalId, ato, edital.Anexos);
        Result<DocumentoAPublicar>? documento = await ConferirODocumentoAsync(processoId, edital, origem.DescricaoDaOperacao, cancellationToken).ConfigureAwait(false);
        Result<TipoAtoPublicadoView>? tipoDoAto = await ConferirOTipoAsync(ato, instante, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<FieldError> referencia = await ConferirReferenciaAsync(processo, ato, origem, instante, cancellationToken).ConfigureAwait(false);
        FieldError[] causas = [.. ausentes, .. documento?.Errors ?? [], .. tipoDoAto?.Errors ?? []];

        // Ao reunir recusas, os anexos herdados entram somente quando são legíveis.
        return causas.Length > 0
            ? Result<AtoEDocumentoConferidos>.ValidationFailure([.. causas, .. referencia, .. await ConferirOsAnexosAsync(processoId, edital, origem.AnexosVigentes(herdaOsDaVersao: false), cancellationToken).ConfigureAwait(false)])
            : await ReunirALinhagemAsync(
                processoId, AusenciasNaDeclaracaoDoEdital.Completar(ato)!, documento!.Value!, tipoDoAto!.Value!, instante, referencia, cancellationToken)
                .ConfigureAwait(false);
    }

    internal async Task<IReadOnlyList<FieldError>> ConferirReferenciaAsync(
        ProcessoSeletivo? processo, DadosDoAto? ato, OrigemDoCongelamento origem, InstanteDoComando instante, CancellationToken cancellationToken)
    {
        string? referencia = origem is RetificacaoPeloDocumento retificacao
            ? LeituraDoPedidoDaRetificacao.TipoDeReferenciaAlterado(retificacao)
            : processo?.Identidade.TipoDeAtoDeReferenciaDaAnalise;
        if (referencia is null) return [];
        const string campo = "identificacao.tipoDeAtoDeReferenciaDaAnalise";
        Result<TipoAtoPublicadoView> vigente = await tiposDeAto.VigenteAsync(referencia, instante.Dia, cancellationToken).ConfigureAwait(false);
        if (vigente.IsFailure) return [.. vigente.Errors.Select(erro => erro with { Field = campo })];
        if (!vigente.Value!.CongelaConfiguracao) return [];
        string? abertura = origem is RetificacaoPeloDocumento
            ? await TipoDaAberturaAsync(processo!.Id, cancellationToken).ConfigureAwait(false)
            : ato?.TipoAtoCodigo;
        return ConferenciaDoTipoDeAto.RecusasDaReferenciaVigente(referencia, abertura, vigente.Value, campo);
    }

    private async Task<string> TipoDaAberturaAsync(Guid processoId, CancellationToken cancellationToken)
    {
        VersaoConfiguracao versao = await processos.ObterVersaoPorNumeroAsync(processoId, 1, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException("A primeira versão da configuração não foi encontrada.");
        IReadOnlyList<string> tipos = await atos.ListarTiposDosAtosAsync([versao.AtoCriadorId], cancellationToken).ConfigureAwait(false);
        return tipos.SingleOrDefault() ?? throw new InvalidOperationException("O ato de abertura da primeira versão da configuração não foi encontrado.");
    }

    /// <summary>
    /// As recusas dos valores que o pedido traz do edital quando a forma do pedido já foi recusada: o documento de outro processo, o
    /// tipo do ato e os anexos não dependem do que foi recusado, e saem nessa ordem. Sem o instante, o tipo do ato não se confere.
    /// </summary>
    internal async Task<IReadOnlyList<FieldError>> ConferirOPresenteAsync(
        Guid processoId, EditalDeclarado edital, DadosDoAto? ato, InstanteDoComando? instante, IReadOnlyList<AnexoDoEdital> vigentes, CancellationToken cancellationToken)
    {
        Result<DocumentoAPublicar>? documento = await ConferirODocumentoAsync(processoId, edital, "na retificação", cancellationToken).ConfigureAwait(false);
        Result<TipoAtoPublicadoView>? tipo = instante is { } lido ? await ConferirOTipoAsync(ato, lido, cancellationToken).ConfigureAwait(false) : null;

        return [.. documento?.Errors ?? [], .. tipo?.Errors ?? [], .. await ConferirOsAnexosAsync(processoId, edital, vigentes, cancellationToken).ConfigureAwait(false)];
    }

    // Os anexos não dependem do documento do edital nem do tipo do ato: com qualquer outra recusa, a deles sai junto. Sem recusa, a
    // conferência dos anexos acontece depois, na conferência da configuração, que monta o edital com eles.
    internal async Task<IReadOnlyList<FieldError>> ConferirOsAnexosAsync(
        Guid processoId, EditalDeclarado edital, IReadOnlyList<AnexoDoEdital> vigentes, CancellationToken cancellationToken)
    {
        AnexosConferidos conferidos = await anexos
            .ConferirAsync(processoId, edital.Anexos, vigentes, cancellationToken)
            .ConfigureAwait(false);

        return conferidos.Recusas;
    }

    // Sem o documento no pedido, não há o que consultar: a ausência já saiu na forma.
    private async Task<Result<DocumentoAPublicar>?> ConferirODocumentoAsync(
        Guid processoId, EditalDeclarado edital, string descricaoDaOperacao, CancellationToken cancellationToken) =>
        edital.DocumentoEditalId is { } id
            ? await ConferenciaDoDocumentoDoEdital
                .ConferirAsync(documentos, processoId, id, descricaoDaOperacao, cancellationToken)
                .ConfigureAwait(false)
            : null;

    internal async Task<Result<TipoAtoPublicadoView>?> ConferirOTipoAsync(
        DadosDoAto? ato, InstanteDoComando instante, CancellationToken cancellationToken) =>
        string.IsNullOrWhiteSpace(ato?.TipoAtoCodigo)
            ? null
            : TipoNoCampoDoPedido(
                await tiposDeAto.CongelaConfiguracaoAsync(ato.TipoAtoCodigo, instante.Dia, cancellationToken).ConfigureAwait(false));

    // A conferência do tipo é partilhada com o ato avulso e não sabe de que campo do pedido ele veio: quem a chama o aponta.
    private static Result<TipoAtoPublicadoView> TipoNoCampoDoPedido(Result<TipoAtoPublicadoView> tipo) =>
        tipo.IsSuccess
            ? tipo
            : Result<TipoAtoPublicadoView>.ValidationFailure(
                [.. tipo.Errors.Select(static causa => causa with { Field = AusenciasNaDeclaracaoDoEdital.CampoDoTipoDoAto })]);

    private async Task<Result<AtoEDocumentoConferidos>> ReunirALinhagemAsync(
        Guid processoId,
        DadosDoAtoCompletos ato,
        DocumentoAPublicar documento,
        TipoAtoPublicadoView tipoDoAto,
        InstanteDoComando instante,
        IReadOnlyList<FieldError> referencia,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<Guid> atosDaLinhagem = await processos
            .ObterAtosCriadoresAsync(processoId, cancellationToken)
            .ConfigureAwait(false);

        return Result<AtoEDocumentoConferidos>.Success(new(ato, documento, tipoDoAto, atosDaLinhagem, instante) { RecusasDaReferencia = referencia });
    }
}
