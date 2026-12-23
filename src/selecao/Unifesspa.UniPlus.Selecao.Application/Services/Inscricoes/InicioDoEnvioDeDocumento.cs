namespace Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;

using Commands.DocumentosDaInscricao;

using Domain.Entities;
using Domain.Errors;
using Domain.Interfaces;
using Domain.ValueObjects;

using DTOs;

using Kernel.Results;

/// <summary>Prepara a apresentação e o arquivo pendente na versão divulgada e obtém a URL de envio.</summary>
public sealed class InicioDoEnvioDeDocumento(
    VersaoDaInscricaoResolver versao, ContextoDaVersaoFixadaResolver contextos,
    IInscricaoRepository inscricaoRepository, IDocumentoDaInscricaoRepository documentos,
    TimeProvider timeProvider, PermissaoParaAlterarArquivosResolver permissoes, ArquivoDoPedidoDeEnvio arquivoDoPedido)
{
    public async Task<Result<IniciarEnvioDeDocumentoDaInscricaoDto>> IniciarAsync(
        Inscricao inscricao, CorrecoesDaInscricao correcoes, IniciarEnvioDeDocumentoDaInscricaoCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(inscricao);
        ArgumentNullException.ThrowIfNull(command);

        PreenchimentoDaInscricaoQueRecebeArquivo preenchimento = new(inscricao, correcoes, documentos, permissoes, timeProvider);
        // Os campos que faltam são recusados antes de adotar a versão e de avançar a revisão: a recusa não altera a inscrição.
        Result<PedidoDeEnvioCompleto> completo = PedidoDeEnvioCompleto.Conferir(command);
        return completo.IsFailure
            ? Result<IniciarEnvioDeDocumentoDaInscricaoDto>.ValidationFailure(
                await AcrescentarRecusasIndependentesAsync(preenchimento, command, completo.Errors, cancellationToken).ConfigureAwait(false))
            : await IniciarDoPedidoAsync(preenchimento, completo.Value!, cancellationToken).ConfigureAwait(false);
    }

    // As recusas que não dependem do campo que falta saem junto das ausências: com a exigência informada, a inexistência dela, a
    // ocorrência inválida, a apresentação que não é desta exigência, o formato que ela não admite; sem exigência, o tipo de mídia que a
    // API nunca aceita e o tamanho vazio ou acima do teto absoluto. A leitura da exigência não adota a versão nem avança a revisão;
    // com a versão ilegível, elas são conferidas quando o pedido vier completo.
    private async Task<IReadOnlyList<FieldError>> AcrescentarRecusasIndependentesAsync(
        PreenchimentoDaInscricaoQueRecebeArquivo preenchimento, IniciarEnvioDeDocumentoDaInscricaoCommand command, IReadOnlyList<FieldError> ausencias, CancellationToken cancellationToken)
    {
        ArquivoDoPedidoDeEnvio.PedidoParcial pedido = new(command.ExigenciaId, command.OcorrenciaId, command.ApresentacaoId, command.TipoDeMidia, command.TamanhoBytes);
        Result<ExigenciaDaInscricao.Localizada>? busca = await BuscarExigenciaInformadaAsync(preenchimento.Inscricao, command, cancellationToken).ConfigureAwait(false);
        return [.. ausencias, .. await RecusasDoPedidoAsync(preenchimento, pedido, busca, cancellationToken).ConfigureAwait(false)];
    }

    // Todas as recusas que independem umas das outras, na ordem do pedido: exigência ou prazo, e as do arquivo pedido.
    private async Task<IReadOnlyList<FieldError>> RecusasDoPedidoAsync(
        PreenchimentoDaInscricaoQueRecebeArquivo preenchimento, ArquivoDoPedidoDeEnvio.PedidoParcial pedido,
        Result<ExigenciaDaInscricao.Localizada>? busca, CancellationToken cancellationToken)
    {
        if (busca is not { IsSuccess: true })
        {
            return ArquivoDoPedidoDeEnvio.RecusasSemExigencia(pedido, busca);
        }

        ExigenciaDaInscricao.Localizada localizada = busca.Value!;
        IPermissaoParaAlterarArquivos permissao = await preenchimento.PermissaoAsync(cancellationToken).ConfigureAwait(false);
        DomainError? prazo = permissao.RecusaDaAlteracao(localizada.Exigencia.FormularioCodigo.Valor);
        return [.. prazo is null ? [] : new[] { new FieldError("exigenciaId", prazo) },
            .. await arquivoDoPedido.RecusasDaExigenciaAsync(preenchimento, permissao, localizada, pedido, cancellationToken).ConfigureAwait(false)];
    }

    // Nulo quando não há como conferir: exigência não informada ou versão da inscrição ilegível.
    private async Task<Result<ExigenciaDaInscricao.Localizada>?> BuscarExigenciaInformadaAsync(
        Inscricao inscricao, IniciarEnvioDeDocumentoDaInscricaoCommand command, CancellationToken cancellationToken)
    {
        if (command.ExigenciaId is not { } exigenciaId)
        {
            return null;
        }

        Result<VersaoConfiguracao> vigente = await versao.ResolverAsync(inscricao, cancellationToken).ConfigureAwait(false);
        if (vigente.IsFailure)
        {
            return null;
        }

        Result<ContextoDaVersaoFixada> contexto = await ContextoAsync(inscricao, vigente.Value!.Id, command.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        return contexto.IsFailure ? null : LocalizarNaVersao(exigenciaId, contexto.Value!);
    }

    private Task<Result<ContextoDaVersaoFixada>> ContextoAsync(
        Inscricao inscricao, Guid versaoFormularioId, Guid processoSeletivoId, CancellationToken cancellationToken) =>
        contextos.ResolverAsync(versaoFormularioId, processoSeletivoId,
            inscricao.Formulario.Preenchimento.Opcoes.Primeira, inscricao.Formulario.Preenchimento.Opcoes.Segunda, cancellationToken);

    private async Task<Result<IniciarEnvioDeDocumentoDaInscricaoDto>> IniciarDoPedidoAsync(
        PreenchimentoDaInscricaoQueRecebeArquivo preenchimento, PedidoDeEnvioCompleto pedido, CancellationToken cancellationToken)
    {
        Result adotada = await versao.AdotarAsync(preenchimento.Inscricao, cancellationToken).ConfigureAwait(false);
        if (adotada.IsFailure)
        {
            return Result<IniciarEnvioDeDocumentoDaInscricaoDto>.Failure(adotada.Error!);
        }
        return await ResolverExigenciaAsync(preenchimento, pedido, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<IniciarEnvioDeDocumentoDaInscricaoDto>> ResolverExigenciaAsync(
        PreenchimentoDaInscricaoQueRecebeArquivo preenchimento, PedidoDeEnvioCompleto pedido, CancellationToken cancellationToken)
    {
        Inscricao inscricao = preenchimento.Inscricao;
        Result<ContextoDaVersaoFixada> contexto = await ContextoAsync(
            inscricao, inscricao.Formulario.VersaoFormularioId, pedido.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        if (contexto.IsFailure)
        {
            return Result<IniciarEnvioDeDocumentoDaInscricaoDto>.Failure(contexto.Error!);
        }
        return await ConferirPedidoAsync(preenchimento, pedido, contexto.Value!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<IniciarEnvioDeDocumentoDaInscricaoDto>> ConferirPedidoAsync(
        PreenchimentoDaInscricaoQueRecebeArquivo preenchimento, PedidoDeEnvioCompleto pedido, ContextoDaVersaoFixada contexto, CancellationToken cancellationToken)
    {
        Result<ExigenciaDaInscricao.Localizada> encontrada = LocalizarNaVersao(pedido.ExigenciaId, contexto);
        IReadOnlyList<FieldError> recusas = await RecusasDoPedidoAsync(
            preenchimento, ArquivoDoPedidoDeEnvio.PedidoParcial.De(pedido), encontrada, cancellationToken).ConfigureAwait(false);

        if (recusas.Count > 0)
        {
            return Result<IniciarEnvioDeDocumentoDaInscricaoDto>.ValidationFailure(recusas);
        }

        return await RegistrarEIniciarArquivoAsync(preenchimento, pedido, encontrada.Value!, contexto.Configuracao, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<IniciarEnvioDeDocumentoDaInscricaoDto>> RegistrarEIniciarArquivoAsync(
        PreenchimentoDaInscricaoQueRecebeArquivo preenchimento, PedidoDeEnvioCompleto pedido, ExigenciaDaInscricao.Localizada localizada,
        ConfiguracaoAvaliavel configuracao, CancellationToken cancellationToken)
    {
        Inscricao inscricao = preenchimento.Inscricao;
        if (preenchimento.Correcoes.RecebeCorrecao(localizada.Exigencia.FormularioCodigo.Valor))
        {
            if (!await inscricaoRepository.TentarAvancarRevisaoAsync(inscricao.Id, inscricao.Revisao, apenasRascunho: false, cancellationToken).ConfigureAwait(false))
                return Result<IniciarEnvioDeDocumentoDaInscricaoDto>.Failure(AcessoAoDocumentoDaInscricao.InscricaoAlterada);
        }
        else
        {
            inscricao.RegistrarInicioDoEnvioDeDocumento();
            await inscricaoRepository.AtualizarAsync(inscricao, cancellationToken).ConfigureAwait(false);
        }
        return await arquivoDoPedido.IniciarAsync(preenchimento, pedido, localizada, configuracao, cancellationToken).ConfigureAwait(false);
    }

    private static Result<ExigenciaDaInscricao.Localizada> LocalizarNaVersao(Guid exigenciaId, ContextoDaVersaoFixada contexto)
    {
        ExigenciaDaInscricao.Localizada? localizada = ExigenciaDaInscricao.Localizar(contexto.Configuracao.RegrasAvaliadas, exigenciaId);
        if (localizada is null)
        {
            return Result<ExigenciaDaInscricao.Localizada>.Failure(new DomainError(DocumentoDaInscricaoErrorCodes.ExigenciaNaoEncontrada, "A exigência não existe na versão desta inscrição."));
        }
        return contexto.Configuracao.Fases.Any(localizada.Exigencia.ExigidoNaFaseDeInscricao)
            && (localizada.GrupoRepetido is null || contexto.Admitidas.SubitensPorGrupo.ContainsKey(localizada.GrupoRepetido))
            ? Result<ExigenciaDaInscricao.Localizada>.Success(localizada)
            : Result<ExigenciaDaInscricao.Localizada>.Failure(new DomainError(DocumentoDaInscricaoErrorCodes.ExigenciaNaoEncontrada, "A exigência não é da fase de inscrição desta versão."));
    }
}
