namespace Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;

using Commands.Convocacoes;

using Domain.Entities;
using Domain.Errors;
using Domain.Interfaces;
using Domain.ProcessosSeletivos.Formularios;
using Domain.ValueObjects;

using DTOs;

using Inscricoes;

using Kernel.Results;

using Unifesspa.UniPlus.Regras.Formularios;

/// <summary>
/// Prepara o documento e o arquivo pendente de um formulário de convocação, na versão que a chamada fixou, e obtém a URL de
/// envio. As recusas independentes saem juntas. O instante se lê aqui, depois de o processo estar travado.
/// </summary>
public sealed class InicioDoEnvioNaConvocacao(
    IInscricaoRepository inscricoes, IPreenchimentoDaConvocacaoRepository preenchimentos,
    ICorrecaoPendenteRepository correcoes, ArquivoDoPedidoDeEnvio arquivoDoPedido, RelogioDoEnvio relogio)
{
    public async Task<Result<IniciarEnvioDeDocumentoDaInscricaoDto>> IniciarAsync(
        FormularioDeUmaConvocacao pedido, IniciarEnvioDeDocumentoNaConvocacaoCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        ArgumentNullException.ThrowIfNull(command);

        Result<EnvioDasRespostas> envio = relogio.Agora();
        Result<ContextoDaVersaoFixada> contexto = AvaliacaoDoFormularioDaConvocacao.Contexto(pedido);
        if (envio.IsFailure || contexto.IsFailure)
        {
            return Result<IniciarEnvioDeDocumentoDaInscricaoDto>.ValidationFailure([.. envio.Errors, .. contexto.Errors]);
        }

        PedidoDeEnvioRecebido recebido = new(command.ExigenciaId, command.OcorrenciaId, command.ApresentacaoId, command.TipoDeMidia, command.TamanhoBytes);
        PreenchimentoDaConvocacaoQueRecebeArquivo preenchimento = await PreenchimentoAsync(pedido, envio.Value!, cancellationToken).ConfigureAwait(false);
        return await ConferirEIniciarAsync(preenchimento, recebido, contexto.Value!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<PreenchimentoDaConvocacaoQueRecebeArquivo> PreenchimentoAsync(
        FormularioDeUmaConvocacao pedido, EnvioDasRespostas envio, CancellationToken cancellationToken)
    {
        DomainError? foraDoPrazo = PrazosDeEnvioDosFormularios.RecusaDoEnvio(pedido.Pedido.Prazo, envio.Instante, envio.Fuso);
        EnviosJaFeitos enviados = await EnviosJaFeitos.LerAsync(pedido, preenchimentos, correcoes, cancellationToken).ConfigureAwait(false);
        return new(pedido, foraDoPrazo, enviados, preenchimentos);
    }

    private async Task<Result<IniciarEnvioDeDocumentoDaInscricaoDto>> ConferirEIniciarAsync(
        PreenchimentoDaConvocacaoQueRecebeArquivo preenchimento, PedidoDeEnvioRecebido recebido,
        ContextoDaVersaoFixada contexto, CancellationToken cancellationToken)
    {
        Result<PedidoDeEnvioCompleto> completo = PedidoDeEnvioCompleto.Conferir(recebido);
        Result<ExigenciaDaInscricao.Localizada>? busca = recebido.ExigenciaId is { } exigenciaId
            ? Localizar(exigenciaId, contexto, preenchimento.Formulario) : null;
        // O prazo e o envio anterior vêm do formulário da rota, e por isso saem mesmo sem exigência localizada.
        IReadOnlyList<FieldError> recusas = [.. preenchimento.RecusasDoMomento(), .. completo.Errors,
            .. await RecusasDoArquivoAsync(preenchimento, recebido, busca, cancellationToken).ConfigureAwait(false)];

        return recusas.Count > 0
            ? Result<IniciarEnvioDeDocumentoDaInscricaoDto>.ValidationFailure(recusas)
            : await IniciarArquivoAsync(preenchimento, completo.Value!, busca!.Value!, contexto.Configuracao, cancellationToken).ConfigureAwait(false);
    }

    private async Task<IReadOnlyList<FieldError>> RecusasDoArquivoAsync(
        PreenchimentoDaConvocacaoQueRecebeArquivo preenchimento, PedidoDeEnvioRecebido recebido,
        Result<ExigenciaDaInscricao.Localizada>? busca, CancellationToken cancellationToken) =>
        busca is { IsSuccess: true }
            ? await arquivoDoPedido.RecusasDaExigenciaAsync(preenchimento,
                await preenchimento.PermissaoAsync(cancellationToken).ConfigureAwait(false), busca.Value!, recebido, cancellationToken).ConfigureAwait(false)
            : ArquivoDoPedidoDeEnvio.RecusasSemExigencia(recebido, busca);

    private async Task<Result<IniciarEnvioDeDocumentoDaInscricaoDto>> IniciarArquivoAsync(
        PreenchimentoDaConvocacaoQueRecebeArquivo preenchimento, PedidoDeEnvioCompleto pedido,
        ExigenciaDaInscricao.Localizada localizada, ConfiguracaoAvaliavel configuracao, CancellationToken cancellationToken)
    {
        Inscricao inscricao = preenchimento.Inscricao;
        // A revisão avança antes de criar o preenchimento e o documento: de dois pedidos simultâneos, o segundo é recusado aqui.
        return await inscricoes.TentarAvancarRevisaoAsync(inscricao.Id, inscricao.Revisao, apenasRascunho: false, cancellationToken).ConfigureAwait(false)
            ? await arquivoDoPedido.IniciarAsync(preenchimento, pedido, localizada, configuracao, cancellationToken).ConfigureAwait(false)
            : Result<IniciarEnvioDeDocumentoDaInscricaoDto>.Failure(AcessoAoDocumentoDaInscricao.InscricaoAlterada);
    }

    private static Result<ExigenciaDaInscricao.Localizada> Localizar(Guid exigenciaId, ContextoDaVersaoFixada contexto, FormularioProcesso formulario)
    {
        ExigenciaDaInscricao.Localizada? localizada = ExigenciaDaInscricao.Localizar(contexto.Configuracao.RegrasAvaliadas, exigenciaId);
        return localizada is not null && localizada.Exigencia.FormularioCodigo == formulario.Codigo
            && localizada.Exigencia.ExigidoNaFaseId == formulario.FaseId
                ? QueRecebeEnvio(localizada)
                : Result<ExigenciaDaInscricao.Localizada>.Failure(new DomainError(
                    DocumentoDaInscricaoErrorCodes.ExigenciaNaoEncontrada, "A exigência não é deste formulário."));
    }

    private static Result<ExigenciaDaInscricao.Localizada> QueRecebeEnvio(ExigenciaDaInscricao.Localizada localizada) =>
        localizada.Exigencia.ExigenciaDeEnvioChave is null
            ? Result<ExigenciaDaInscricao.Localizada>.Success(localizada)
            : Result<ExigenciaDaInscricao.Localizada>.Failure(new DomainError(
                DocumentoDaInscricaoErrorCodes.ExigenciaUsaArquivoDeOutra,
                "Este documento usa o arquivo enviado em outro item do formulário. Envie o arquivo nesse outro item."));
}
