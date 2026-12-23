namespace Unifesspa.UniPlus.Ingresso.Application.Permissoes;

using Unifesspa.UniPlus.Authorization.Catalogo;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Ingresso.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Contracts;

/// <summary>
/// O que a publicação de uma chamada exige na unidade responsável pela fase. A primeira permissão decide se a pessoa
/// alcança a fase, e a falta dela responde como fase não encontrada; a falta de qualquer outra responde que o acesso foi
/// negado e diz qual falta. Toda conferência registra a sua decisão, e a primeira recusa encerra as seguintes.
/// </summary>
public static class AcessoParaPublicarChamada
{
    private static readonly PermissaoIngresso[] Exigidas =
        [PermissaoIngresso.ChamadasPublicar, PermissaoIngresso.ChamadasConsultar];

    public static async Task<AcessoNaFase> ExigirAsync(
        IAcessoNaFaseDoProcesso acessos, Guid processoSeletivoId, Guid faseId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(acessos);
        AcessoNaFase acesso = await acessos
            .ExigirAsync(Exigidas[0].Requisito, processoSeletivoId, faseId, cancellationToken).ConfigureAwait(false);

        for (int indice = 1; acesso.Resultado == ResultadoDoAcesso.Permitido && indice < Exigidas.Length; indice++)
        {
            AcessoNaFase seguinte = await acessos
                .ExigirAsync(Exigidas[indice].Requisito, processoSeletivoId, faseId, cancellationToken).ConfigureAwait(false);
            acesso = DizendoOQueFalta(Exigidas[indice], seguinte);
        }

        return acesso;
    }

    // As demais recusas, como a identidade incompleta e o impedimento, mantêm a resposta própria.
    private static AcessoNaFase DizendoOQueFalta(PermissaoIngresso permissao, AcessoNaFase acesso) =>
        acesso.Resultado == ResultadoDoAcesso.Negado
            ? acesso with
            {
                Recusa = ChamadaErrors.SemPermissaoParaPublicar(CatalogoDePermissoes<PermissaoIngresso>.Obter(permissao).Nome),
            }
            : acesso;
}
