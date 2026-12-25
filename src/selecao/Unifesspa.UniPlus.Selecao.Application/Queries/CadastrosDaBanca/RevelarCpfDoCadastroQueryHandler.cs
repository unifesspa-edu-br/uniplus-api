namespace Unifesspa.UniPlus.Selecao.Application.Queries.CadastrosDaBanca;

using Microsoft.Extensions.Logging;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;

using Wolverine.Attributes;

/// <summary>Cada CPF revelado vai ao log com quem o pediu e de qual cadastro, sem o número.</summary>
public static partial class RevelarCpfDoCadastroQueryHandler
{
    /// <summary>
    /// <c>[NonTransactional]</c>: a consulta não grava no banco, e a transação seguraria a conexão até o registro do acesso ser confirmado.
    /// </summary>
    [NonTransactional]
    public static async Task<Result<CampoReveladoDto>> Handle(RevelarCpfDoCadastroQuery query, QuemLeOsCadastros quemLe,
        RevelacaoDoCpfDoCadastro revelacao, IUserContext userContext, ILogger logger, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(quemLe);
        ArgumentNullException.ThrowIfNull(revelacao);
        ArgumentNullException.ThrowIfNull(userContext);
        Result<LeitorDosCadastros> leitor = await quemLe.IdentificarAsync(query.AtoAutorizado, query.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        if (leitor.IsFailure) return Result<CampoReveladoDto>.Failure(leitor.Error!);

        Result<CampoReveladoDto> cpf = await revelacao.RevelarAsync(query, leitor.Value!, cancellationToken).ConfigureAwait(false);
        if (cpf.IsSuccess) LogCpfRevelado(logger, query.AvaliacaoId, userContext.UserId ?? string.Empty);
        return cpf;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "CPF da pessoa candidata do cadastro {AvaliacaoId} revelado a {Usuario}")]
    private static partial void LogCpfRevelado(ILogger logger, Guid avaliacaoId, string usuario);
}
