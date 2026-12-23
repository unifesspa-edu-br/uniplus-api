namespace Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;

using Domain.Entities;
using Domain.Interfaces;
using Domain.ProcessosSeletivos.Formularios;

using DTOs;

using Inscricoes;

using Kernel.Results;

using Unifesspa.UniPlus.Regras.Formularios;

/// <summary>
/// Confirma e remove o arquivo de um formulário de convocação. O arquivo precisa ser desta inscrição e deste formulário; o de
/// outro recebe a mesma recusa do que não existe. Nenhum dos dois atos muda o preenchimento do documento.
/// </summary>
public sealed class ArquivoEnviadoNaConvocacao(
    AcessoAoDocumentoDaInscricao acesso, DocumentosEnviadosDaInscricao enviados, IPreenchimentoDaConvocacaoRepository preenchimentos,
    RelogioDoEnvio relogio, ConfirmacaoDoEnvioDeDocumento confirmacao, RemocaoDoArquivoDaInscricao remocao)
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
        ArquivosDaInscricao relidos = await enviados.CarregarDaConvocacaoAsync(
            confirmado.Inscricao.Id, confirmado.Arquivos.Permissao, cancellationToken).ConfigureAwait(false);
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
        ArquivoDoFormulario doFormulario = localizado.Value!;
        return await remocao.RemoverAsync(
            doFormulario.Inscricao, doFormulario.Arquivo, doFormulario.Correcoes, doFormulario.Arquivos, cancellationToken).ConfigureAwait(false);
    }

    // O prazo se confere sempre, mesmo com o formulário em rascunho, e sai junto da situação do arquivo.
    private async Task<Result<ArquivoDoFormulario>> ReivindicarAsync(
        ArquivoDoFormulario doFormulario, string etag, CancellationToken cancellationToken)
    {
        DomainError?[] conferidas =
            [doFormulario.ForaDoPrazo, ConfirmacaoDoEnvioDeDocumento.ConferirArquivo(doFormulario.Arquivo, etag, doFormulario.Instante)];
        FieldError[] recusas = [.. conferidas.OfType<DomainError>().Select(static erro => new FieldError(null, erro))];
        if (recusas.Length > 0)
        {
            return Result<ArquivoDoFormulario>.ValidationFailure(recusas);
        }
        Result<ArquivoDaApresentacao> reivindicado = await confirmacao.ReivindicarAsync(
            doFormulario.Inscricao, doFormulario.Arquivo, etag, doFormulario.Instante, cancellationToken).ConfigureAwait(false);
        return reivindicado.IsSuccess
            ? Result<ArquivoDoFormulario>.Success(doFormulario)
            : Result<ArquivoDoFormulario>.Failure(reivindicado.Error!);
    }

    private async Task<Result<ArquivoDoFormulario>> LocalizarAsync(
        FormularioDeUmaConvocacao pedido, Guid arquivoId, CancellationToken cancellationToken)
    {
        Result<EnvioDasRespostas> envio = relogio.Agora();
        if (envio.IsFailure)
        {
            return Result<ArquivoDoFormulario>.ValidationFailure(envio.Errors);
        }
        Result<ArquivoDaApresentacao> arquivo = await acesso.ResolverArquivoAsync(arquivoId, pedido.Inscricao, cancellationToken).ConfigureAwait(false);
        return arquivo.IsFailure
            ? Result<ArquivoDoFormulario>.Failure(arquivo.Error!)
            : await DoFormularioAsync(pedido, arquivo.Value!, envio.Value!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<ArquivoDoFormulario>> DoFormularioAsync(
        FormularioDeUmaConvocacao pedido, ArquivoDaApresentacao arquivo, EnvioDasRespostas envio, CancellationToken cancellationToken)
    {
        DomainError? foraDoPrazo = PrazosDeEnvioDosFormularios.RecusaDoEnvio(pedido.Pedido.Prazo, envio.Instante, envio.Fuso);
        PreenchimentoDaConvocacaoQueRecebeArquivo preenchimento = new(pedido, foraDoPrazo, preenchimentos);
        IPermissaoParaAlterarArquivos permissao = await preenchimento.PermissaoAsync(cancellationToken).ConfigureAwait(false);
        ArquivosDaInscricao arquivos = await enviados.CarregarDaConvocacaoAsync(pedido.Inscricao.Id, permissao, cancellationToken).ConfigureAwait(false);
        return string.Equals(arquivos.FormularioDe(arquivo), pedido.Pedido.Formulario.Codigo.Valor, StringComparison.Ordinal)
            ? Result<ArquivoDoFormulario>.Success(
                new(pedido.Inscricao, arquivo, arquivos, preenchimento.Correcoes, envio.Instante, foraDoPrazo))
            : Result<ArquivoDoFormulario>.Failure(AcessoAoDocumentoDaInscricao.ArquivoNaoEncontrado);
    }
}
