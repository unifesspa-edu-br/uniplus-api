namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Selecao.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

internal sealed class AcessoNaFaseDoProcesso(IVerificadorDeAcesso verificador, IUnidadeDaFaseNaVersaoVigente fases) : IAcessoNaFaseDoProcesso
{
    public async Task<AcessoNaFase> ExigirAsync(
        PermissionRequirement permissao, Guid processoSeletivoId, Guid faseId, CancellationToken cancellationToken = default)
    {
        ResultadoDoAcesso resultado = await AcessoAoProcesso
            .ExigirNaFaseAsync(verificador, fases, processoSeletivoId, faseId, permissao, cancellationToken)
            .ConfigureAwait(false);

        return new AcessoNaFase(resultado, resultado == ResultadoDoAcesso.Permitido
            ? null
            : AcessoAoProcesso.RecusaOuNaoEncontrado(resultado, AcessoAoProcesso.NaoEncontrado()));
    }
}
