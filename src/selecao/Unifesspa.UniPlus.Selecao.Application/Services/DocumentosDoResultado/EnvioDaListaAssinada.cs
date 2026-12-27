namespace Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;

using Unifesspa.UniPlus.Application.Abstractions.ArquivosEnviados;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Application.Abstractions.Storage;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosAPublicar;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Mappings;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// Envia e confirma o PDF gerado que volta assinado. Recebe o registro do gerado já carregado e não conhece de onde o documento saiu
/// nem quem pode agir: quem chama decide as duas coisas antes.
/// </summary>
public sealed class EnvioDaListaAssinada(
    IDocumentoAPublicarRepository gravados, IArmazenamentoDosArquivosVerificados armazenamento, IUnitOfWork unitOfWork, TimeProvider relogio)
{
    public async Task<Result<IniciarEnvioDoAssinadoDto>> IniciarAsync(DocumentoAPublicar gerado, CancellationToken cancellationToken)
    {
        DocumentoAPublicar assinado = DocumentoAPublicar.IniciarAssinado(gerado, relogio, PrazosDoArquivoEnviado.Envio);
        // O endereço sai antes de gravar: se o armazenamento falhar, não sobra registro pendente.
        string urlUpload = await armazenamento
            .GerarUrlDeEnvioAsync(assinado.ObjectKey, assinado.TipoDeMidia, PrazosDoArquivoEnviado.Envio, cancellationToken)
            .ConfigureAwait(false);
        await gravados.AdicionarAsync(assinado, cancellationToken).ConfigureAwait(false);
        await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        return Result<IniciarEnvioDoAssinadoDto>.Success(new IniciarEnvioDoAssinadoDto(
            assinado.Id, new Uri(urlUpload, UriKind.Absolute), assinado.TipoDeMidia, assinado.ExpiraEm));
    }

    /// <returns>O envio daquele PDF, travado para mudar, ou a mesma recusa do que não existe.</returns>
    public async Task<Result<DocumentoAPublicar>> ObterAsync(DocumentoAPublicar gerado, Guid assinadoId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(gerado);
        DocumentoAPublicar? assinado = await gravados.ObterParaMutacaoAsync(assinadoId, cancellationToken).ConfigureAwait(false);
        return assinado is not null && assinado.EhAssinadoDe(gerado)
            ? Result<DocumentoAPublicar>.Success(assinado)
            : Result<DocumentoAPublicar>.Failure(AcessoAoProcesso.NaoEncontrado());
    }

    public async Task<(Result<AssinadoDoResultadoDto> Resposta, IEnumerable<object> Mensagens)> ConfirmarAsync(
        DocumentoAPublicar assinado, string? etag, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(assinado);
        Result enviado = assinado.EnviarParaVerificacao(etag);
        if (enviado.IsFailure) return (Result<AssinadoDoResultadoDto>.ValidationFailure(enviado.Errors), []);
        await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        return (Result<AssinadoDoResultadoDto>.Success(DocumentoAPublicarMapping.ToAssinadoDoResultadoDto(assinado)), [
            await PedidoDeVerificacaoDoDocumentoAPublicar.MontarAsync(assinado, gravados, cancellationToken).ConfigureAwait(false),
            new ConferirVerificacaoDoDocumentoAPublicar(assinado.Id),
        ]);
    }
}
