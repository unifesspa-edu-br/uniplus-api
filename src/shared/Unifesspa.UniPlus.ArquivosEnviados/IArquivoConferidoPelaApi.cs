namespace Unifesspa.UniPlus.ArquivosEnviados;

using Unifesspa.UniPlus.Kernel.Results;

public interface IArquivoConferidoPelaApi : IArquivoEnviado
{
    Result ValidarConteudo(long tamanhoBytes, string contentType, byte[] conteudo);
    Result Confirmar(long tamanhoBytes, string hashSha256, TimeProvider clock);
}
