namespace Unifesspa.UniPlus.Selecao.Application.Queries.Recursos;

using Microsoft.Extensions.Logging;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos.Reexame;

using Wolverine.Attributes;

/// <summary>
/// O armazenamento registra a leitura com a credencial da API, então cada endereço emitido vai ao log com quem o pediu, de qual arquivo e
/// em que forma de entrega, sem o endereço, o nome nem a chave do arquivo.
/// </summary>
public static partial class ObterAcessoAoArquivoDoReexameQueryHandler
{
    /// <summary>
    /// <c>[NonTransactional]</c>: a consulta não grava no banco, e a transação seguraria a conexão até o registro do acesso ser confirmado.
    /// </summary>
    [NonTransactional]
    public static async Task<Result<AcessoArquivoDoCandidatoDto>> Handle(ObterAcessoAoArquivoDoReexameQuery query,
        AberturaDoArquivoDoReexame abertura, IUserContext userContext, ILogger logger, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(abertura);
        ArgumentNullException.ThrowIfNull(userContext);
        Result<AcessoArquivoDoCandidatoDto> acesso = await abertura.AbrirAsync(query, cancellationToken).ConfigureAwait(false);
        if (acesso.IsSuccess)
        {
            LogAcessoEmitido(logger, userContext.UserId ?? string.Empty, query.ArquivoId, query.RecursoId, query.Forma);
        }

        return acesso;
    }

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Acesso de leitura ao arquivo {ArquivoId} do recurso {RecursoId} emitido a {Usuario} na forma {Forma}")]
    private static partial void LogAcessoEmitido(ILogger logger, string usuario, Guid arquivoId, Guid recursoId, FormaDeEntregaDoArquivo forma);
}
