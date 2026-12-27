namespace Unifesspa.UniPlus.Selecao.Application.Queries.Recursos;

using Microsoft.Extensions.Logging;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Wolverine.Attributes;

/// <summary>
/// O armazenamento registra a leitura com a credencial da API, então cada endereço emitido vai ao log com quem o pediu, de qual
/// arquivo e em que forma de entrega, sem o endereço, o nome nem a chave do arquivo.
/// </summary>
public static partial class ObterAcessoAoArquivoDoRecursoDaBancaQueryHandler
{
    [NonTransactional]
    public static async Task<Result<AcessoArquivoDoCandidatoDto>> Handle(ObterAcessoAoArquivoDoRecursoDaBancaQuery query,
        AcessoAoJulgamentoDaBanca acesso, AberturaDoArquivoDoRecursoDaBanca abertura, TimeProvider relogio, IUserContext userContext,
        ILogger logger, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(acesso);
        ArgumentNullException.ThrowIfNull(abertura);
        ArgumentNullException.ThrowIfNull(relogio);
        ArgumentNullException.ThrowIfNull(userContext);
        Result<RecursoAbertoPelaBanca> aberto = await acesso.AbrirRecursoAsync(query.ProcessoSeletivoId, query.AtoAutorizado,
            query.JulgamentoId, relogio.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        if (aberto.IsFailure) { return Result<AcessoArquivoDoCandidatoDto>.Failure(aberto.Error!); }

        Result<AcessoArquivoDoCandidatoDto> emitido = await abertura
            .AbrirAsync(aberto.Value!, query.ArquivoId, query.Forma, cancellationToken).ConfigureAwait(false);
        if (emitido.IsSuccess) { LogAcessoEmitido(logger, userContext.UserId ?? string.Empty, query.ArquivoId, query.JulgamentoId, query.Forma); }

        return emitido;
    }

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Acesso de leitura ao arquivo {ArquivoId} do recurso julgado em {JulgamentoId} emitido a {Usuario} na forma {Forma}")]
    private static partial void LogAcessoEmitido(ILogger logger, string usuario, Guid arquivoId, Guid julgamentoId, FormaDeEntregaDoArquivo forma);
}
