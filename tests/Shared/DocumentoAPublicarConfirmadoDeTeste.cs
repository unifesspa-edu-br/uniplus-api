namespace Unifesspa.UniPlus.Testes.Compartilhado;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

public sealed class DocumentoAPublicarConfirmadoDeTeste(DocumentoAPublicar documento)
{
    public Result Confirmar(long tamanho, string hash, TimeProvider relogio)
    {
        ArgumentNullException.ThrowIfNull(relogio);
        Result envio = documento.EnviarParaVerificacao("etag-de-teste");
        if (envio.IsFailure) return envio;
        return documento.RegistrarVerificado(tamanho, hash, relogio.GetUtcNow(), documento.ChaveDefinitivaPrevista)
            ? Result.Success()
            : throw new InvalidOperationException("O documento não estava em verificação.");
    }
}
