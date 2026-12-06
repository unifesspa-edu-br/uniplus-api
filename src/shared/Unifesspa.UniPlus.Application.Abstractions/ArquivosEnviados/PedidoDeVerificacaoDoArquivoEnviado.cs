namespace Unifesspa.UniPlus.Application.Abstractions.ArquivosEnviados;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Verificador.Contratos;

public static class PedidoDeVerificacaoDoArquivoEnviado
{
    public static PedidoDeVerificacaoDeArquivo De(IArquivoEnviado arquivo, DestinoDoResultado destino)
    {
        ArgumentNullException.ThrowIfNull(arquivo);
        return new PedidoDeVerificacaoDeArquivo(
            arquivo.Id, arquivo.ObjectKey,
            arquivo.ETag ?? throw new InvalidOperationException($"O arquivo {arquivo.Id} em verificação não tem ETag."),
            arquivo.ChaveDefinitivaPrevista, FormatosDoContratoDoVerificador.ParaContrato(arquivo.FormatoDoConteudo),
            arquivo.TamanhoMaximoBytes, destino);
    }
}
