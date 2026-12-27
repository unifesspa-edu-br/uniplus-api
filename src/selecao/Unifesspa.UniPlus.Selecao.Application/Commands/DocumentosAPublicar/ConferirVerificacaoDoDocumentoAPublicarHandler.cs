namespace Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosAPublicar;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public static class ConferirVerificacaoDoDocumentoAPublicarHandler
{
    public static async Task<IEnumerable<object>> Handle(
        ConferirVerificacaoDoDocumentoAPublicar mensagem, IDocumentoAPublicarRepository repository, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(mensagem);
        ArgumentNullException.ThrowIfNull(repository);
        DocumentoAPublicar? documento = await repository.ObterPorIdAsync(mensagem.DocumentoId, cancellationToken).ConfigureAwait(false);
        return documento?.Situacao == StatusArquivoEnviado.EmVerificacao
            ? [await PedidoDeVerificacaoDoDocumentoAPublicar.MontarAsync(documento, repository, cancellationToken).ConfigureAwait(false), mensagem]
            : [];
    }
}
