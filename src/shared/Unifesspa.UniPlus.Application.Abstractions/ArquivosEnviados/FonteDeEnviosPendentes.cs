namespace Unifesspa.UniPlus.Application.Abstractions.ArquivosEnviados;

using Unifesspa.UniPlus.ArquivosEnviados;

public sealed record FonteDeEnviosPendentes(
    IArquivoEnviadoRepository Repositorio,
    Func<string, CancellationToken, Task> RemoverObjeto);
