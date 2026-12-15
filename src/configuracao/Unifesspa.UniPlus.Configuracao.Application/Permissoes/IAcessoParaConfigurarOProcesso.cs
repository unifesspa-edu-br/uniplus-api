namespace Unifesspa.UniPlus.Configuracao.Application.Permissoes;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;

public interface IAcessoParaConfigurarOProcesso
{
    Task<ResultadoDoAcesso> ExigirAsync(IVerificadorDeAcesso verificador, Guid processoSeletivoId, CancellationToken cancellationToken);
}
