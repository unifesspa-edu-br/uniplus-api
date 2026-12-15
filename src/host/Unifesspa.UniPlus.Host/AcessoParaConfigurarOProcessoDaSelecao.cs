namespace Unifesspa.UniPlus.Host;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Configuracao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

internal sealed class AcessoParaConfigurarOProcessoDaSelecao(IUnidadeDonaDoProcesso unidades) : IAcessoParaConfigurarOProcesso
{
    public Task<ResultadoDoAcesso> ExigirAsync(IVerificadorDeAcesso verificador, Guid processoSeletivoId, CancellationToken cancellationToken) =>
        AcessoAoProcesso.VerificarAsync(verificador, unidades, processoSeletivoId, PermissaoSelecao.ProcessosConfigurar,
            unidade => AcessoAoProcesso.ResourceDoProcesso(unidade, processoSeletivoId), cancellationToken);
}
