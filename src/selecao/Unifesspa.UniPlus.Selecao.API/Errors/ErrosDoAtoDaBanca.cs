namespace Unifesspa.UniPlus.Selecao.API.Errors;

using Microsoft.AspNetCore.Http;

using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>Recusas comuns aos atos que uma banca pratica sobre a configuração publicada do processo.</summary>
internal static class ErrosDoAtoDaBanca
{
    internal static IEnumerable<KeyValuePair<string, DomainErrorMapping>> Mapeamentos() =>
    [
        new(AtoDaBancaErrorCodes.ConfiguracaoMudou, new DomainErrorMapping(StatusCodes.Status409Conflict, "uniplus.selecao.ato_da_banca.configuracao_mudou", "A configuração do processo mudou durante a operação")),
        new(AtoDaBancaErrorCodes.DesignacaoMudou, new DomainErrorMapping(StatusCodes.Status409Conflict, AtoDaBancaErrorCodes.DesignacaoMudou, "Designação da banca mudou")),
    ];
}
