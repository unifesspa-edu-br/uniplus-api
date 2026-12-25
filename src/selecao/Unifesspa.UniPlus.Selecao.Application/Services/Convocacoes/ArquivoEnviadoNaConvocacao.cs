namespace Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;

using Domain.Entities;
using Domain.ValueObjects;

using DTOs;

using Inscricoes;

using Kernel.Results;

/// <summary>
/// Confirma e remove o arquivo de um formulário de convocação. O arquivo precisa ser desta inscrição e deste formulário; o de
/// outro recebe a mesma recusa do que não existe. Nenhum dos dois atos muda o preenchimento do documento.
/// </summary>
public sealed class ArquivoEnviadoNaConvocacao(
    AcessoAoDocumentoDaInscricao acesso, DocumentosEnviadosDaInscricao enviados, ArquivosDoFormularioDaConvocacao arquivosDoFormulario,
    ConfirmacaoDoEnvioDeDocumento confirmacao, RemocaoDoArquivoDaInscricao remocao)
{
    internal async Task<Result<ArquivoDoFormulario>> ConfirmarAsync(
        FormularioDeUmaConvocacao pedido, Guid arquivoId, string etag, CancellationToken cancellationToken)
    {
        Result<ArquivoDoFormulario> localizado = await LocalizarAsync(pedido, arquivoId, cancellationToken).ConfigureAwait(false);
        return localizado.IsFailure
            ? localizado
            : await ReivindicarAsync(localizado.Value!, etag, cancellationToken).ConfigureAwait(false);
    }

    internal async Task<(Result<ArquivoDaApresentacaoDto> Resposta, IEnumerable<object> Mensagens)> ResponderAsync(
        ArquivoDoFormulario confirmado, CancellationToken cancellationToken)
    {
        ArquivosDaInscricao relidos = await enviados.CarregarDaConvocacaoAsync(confirmado.Inscricao.Id,
            confirmado.Lidos.Preenchimento.Correcoes, confirmado.Lidos.Arquivos.Permissao, cancellationToken).ConfigureAwait(false);
        return ConfirmacaoDoEnvioDeDocumento.Responder(relidos, confirmado.Arquivo);
    }

    // Arquivo que já saiu responde sucesso antes do prazo, como na inscrição: a ordem é a da remoção comum.
    internal async Task<Result> RemoverAsync(FormularioDeUmaConvocacao pedido, Guid arquivoId, CancellationToken cancellationToken)
    {
        Result<ArquivoDoFormulario> localizado = await LocalizarAsync(pedido, arquivoId, cancellationToken).ConfigureAwait(false);
        if (localizado.IsFailure)
        {
            return Result.ValidationFailure(localizado.Errors);
        }
        return await RemoverDoFormularioAsync(localizado.Value!, cancellationToken).ConfigureAwait(false);
    }

    // O arquivo que já saiu responde sucesso, como na remoção comum; nos demais, o envio em outra convocação sai junto do prazo.
    private async Task<Result> RemoverDoFormularioAsync(ArquivoDoFormulario doFormulario, CancellationToken cancellationToken)
    {
        (ArquivosDaInscricao arquivos, PreenchimentoDaConvocacaoQueRecebeArquivo preenchimento, _) = doFormulario.Lidos;
        if (preenchimento.EnviadoEmOutraConvocacao && !arquivos.JaSaiuDaInscricao(doFormulario.Arquivo))
        {
            return Result.ValidationFailure(preenchimento.RecusasDoMomento());
        }

        FormularioDaInscricao enviado = await preenchimento.BaseDaCorrecaoAsync(cancellationToken).ConfigureAwait(false);
        return await remocao.RemoverAsync(doFormulario.Inscricao, doFormulario.Arquivo, preenchimento.Correcoes,
            arquivos, enviado, cancellationToken).ConfigureAwait(false);
    }

    // O prazo se confere sempre, mesmo com o formulário em rascunho, e sai junto da situação do arquivo.
    private async Task<Result<ArquivoDoFormulario>> ReivindicarAsync(
        ArquivoDoFormulario doFormulario, string etag, CancellationToken cancellationToken)
    {
        DomainError? doArquivo = ConfirmacaoDoEnvioDeDocumento.ConferirArquivo(doFormulario.Arquivo, etag, doFormulario.Lidos.Envio.Instante);
        FieldError[] recusas =
            [.. doFormulario.Lidos.Preenchimento.RecusasDoMomento(), .. doArquivo is null ? [] : new[] { new FieldError(null, doArquivo) }];
        if (recusas.Length > 0)
        {
            return Result<ArquivoDoFormulario>.ValidationFailure(recusas);
        }
        Result<ArquivoDaApresentacao> reivindicado = await confirmacao.ReivindicarAsync(
            doFormulario.Inscricao, doFormulario.Arquivo, etag, doFormulario.Lidos.Envio.Instante, cancellationToken).ConfigureAwait(false);
        return reivindicado.IsSuccess
            ? Result<ArquivoDoFormulario>.Success(doFormulario)
            : Result<ArquivoDoFormulario>.Failure(reivindicado.Error!);
    }

    private async Task<Result<ArquivoDoFormulario>> LocalizarAsync(
        FormularioDeUmaConvocacao pedido, Guid arquivoId, CancellationToken cancellationToken)
    {
        Result<ArquivoDaApresentacao> arquivo = await acesso.ResolverArquivoAsync(arquivoId, pedido.Inscricao, cancellationToken).ConfigureAwait(false);
        return arquivo.IsFailure
            ? Result<ArquivoDoFormulario>.Failure(arquivo.Error!)
            : await DoFormularioAsync(pedido, arquivo.Value!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<ArquivoDoFormulario>> DoFormularioAsync(
        FormularioDeUmaConvocacao pedido, ArquivoDaApresentacao arquivo, CancellationToken cancellationToken)
    {
        Result<ArquivosLidosDaConvocacao> lidos = await arquivosDoFormulario.CarregarAsync(pedido, cancellationToken).ConfigureAwait(false);
        if (lidos.IsFailure)
        {
            return Result<ArquivoDoFormulario>.ValidationFailure(lidos.Errors);
        }
        return string.Equals(lidos.Value!.Arquivos.FormularioDe(arquivo), pedido.Pedido.Formulario.Codigo.Valor, StringComparison.Ordinal)
            ? Result<ArquivoDoFormulario>.Success(new(pedido.Inscricao, arquivo, lidos.Value))
            : Result<ArquivoDoFormulario>.Failure(AcessoAoDocumentoDaInscricao.ArquivoNaoEncontrado);
    }
}
