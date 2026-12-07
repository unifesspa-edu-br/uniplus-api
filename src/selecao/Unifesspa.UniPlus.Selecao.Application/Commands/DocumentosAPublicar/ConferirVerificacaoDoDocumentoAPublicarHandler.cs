namespace Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosAPublicar;

using Unifesspa.UniPlus.Application.Abstractions.ArquivosEnviados;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Verificador.Contratos;

public static class ConferirVerificacaoDoDocumentoAPublicarHandler
{
    public static async Task<IEnumerable<object>> Handle(
        ConferirVerificacaoDoDocumentoAPublicar mensagem, IDocumentoAPublicarRepository repository, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(mensagem);
        ArgumentNullException.ThrowIfNull(repository);
        DocumentoAPublicar? documento = await repository.ObterPorIdAsync(mensagem.DocumentoId, cancellationToken).ConfigureAwait(false);
        return documento?.Situacao == StatusArquivoEnviado.EmVerificacao
            ? [PedidoDeVerificacaoDoArquivoEnviado.De(documento, DestinoDoResultado.DocumentosAPublicar), mensagem]
            : [];
    }
}
