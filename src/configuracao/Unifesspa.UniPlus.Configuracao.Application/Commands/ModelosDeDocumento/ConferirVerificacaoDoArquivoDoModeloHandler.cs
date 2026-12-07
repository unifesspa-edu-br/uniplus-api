namespace Unifesspa.UniPlus.Configuracao.Application.Commands.ModelosDeDocumento;

using Unifesspa.UniPlus.Application.Abstractions.ArquivosEnviados;
using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento;
using Unifesspa.UniPlus.Verificador.Contratos;

public static class ConferirVerificacaoDoArquivoDoModeloHandler
{
    public static async Task<IEnumerable<object>> Handle(
        ConferirVerificacaoDoArquivoDoModelo mensagem, IModeloDeDocumentoRepository repository, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(mensagem);
        ArgumentNullException.ThrowIfNull(repository);
        ModeloDeDocumento? modelo = await repository.ObterPorArquivoIdAsync(mensagem.ArquivoId, cancellationToken).ConfigureAwait(false);
        ArquivoDoModeloDeDocumento? arquivo = modelo?.Arquivos.FirstOrDefault(a => a.Id == mensagem.ArquivoId);
        return arquivo?.Situacao == SituacaoDoArquivoDoModelo.EmVerificacao
            ? [PedidoDeVerificacaoDoArquivoEnviado.De(arquivo, DestinoDoResultado.Configuracao), mensagem]
            : [];
    }
}
