namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;

/// <summary>
/// Registra quem consultou os assinantes das fases na análise da retificação, com a permissão exercida e o processo.
/// Nada dos assinantes é gravado: nem nome, nem conta, nem unidade, nem quantidade.
/// </summary>
public sealed class RegistroDaLeituraDosAssinantes(IVerificadorDeAcesso verificador)
{
    /// <summary>Decide a consulta e a registra. Quem chama só mostra os assinantes se o resultado for de sucesso.</summary>
    /// <param name="unidadeDona">A unidade dona do processo.</param>
    /// <param name="processoId">O processo cuja análise consultou os assinantes.</param>
    /// <param name="cancellationToken">Cancela a decisão e o registro.</param>
    /// <returns>A recusa de quem não tem mais a permissão da rota.</returns>
    /// <exception cref="RegistroDeAcessoNaoGravadoException">O registro não foi gravado, e os assinantes não podem ser mostrados.</exception>
    internal async Task<Result> RegistrarAsync(Guid unidadeDona, Guid processoId, CancellationToken cancellationToken)
    {
        DecisaoDeAcesso decisao = await verificador.AvaliarAsync(
            PermissaoSelecao.ProcessosConfigurar.Requisito, AcessoAoProcesso.ResourceDoProcesso(unidadeDona, processoId), cancellationToken).ConfigureAwait(false);
        if (decisao is not DecisaoPermitida permitida)
        {
            await verificador.RegistrarDesfechoAsync([decisao], IntencaoDoRegistro.Pedido, cancellationToken).ConfigureAwait(false);
            return Result.Failure(AcessoAoProcesso.RecusaOuNaoEncontrado(decisao.Resultado, AcessoAoProcesso.NaoEncontrado()));
        }

        await verificador.RegistrarParaCadaAsync(permitida, ResourceTiposSelecao.ProcessoSeletivo, [processoId], cancellationToken: cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }
}
