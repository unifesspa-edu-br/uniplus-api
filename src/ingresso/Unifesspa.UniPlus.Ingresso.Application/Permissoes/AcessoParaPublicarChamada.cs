namespace Unifesspa.UniPlus.Ingresso.Application.Permissoes;

using Unifesspa.UniPlus.Authorization.Catalogo;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Ingresso.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Contracts;

/// <summary>
/// O que a publicação de uma chamada exige na unidade responsável pela fase. A primeira permissão decide se a pessoa
/// alcança a fase, e a falta dela responde como fase não encontrada; a falta de qualquer outra responde que o acesso foi
/// negado e diz qual falta. A primeira recusa encerra as seguintes. Quem publica precisa poder ver os dados de quem
/// convoca, mas a publicação não os entrega: dessas permissões só a recusa fica no registro de acessos.
/// </summary>
public static class AcessoParaPublicarChamada
{
    private static readonly Exigencia[] Exigidas =
    [
        new(PermissaoIngresso.ChamadasPublicar),
        new(PermissaoIngresso.ChamadasConsultar),
        new(PermissaoIngresso.ConvocacoesConsultar, RegistraSoARecusa: true),
        new(PermissaoIngresso.DadosIdentificadoresConsultar, RegistraSoARecusa: true),
        new(PermissaoIngresso.DadosSensiveisConsultar, RegistraSoARecusa: true),
    ];

    public static async Task<AcessoNaFase> ExigirAsync(
        IAcessoNaFaseDoProcesso acessos, Guid processoSeletivoId, Guid faseId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(acessos);
        AcessoNaFase acesso = await Exigidas[0]
            .DecidirAsync(acessos, processoSeletivoId, faseId, cancellationToken).ConfigureAwait(false);

        for (int indice = 1; acesso.Resultado == ResultadoDoAcesso.Permitido && indice < Exigidas.Length; indice++)
        {
            AcessoNaFase seguinte = await Exigidas[indice]
                .DecidirAsync(acessos, processoSeletivoId, faseId, cancellationToken).ConfigureAwait(false);
            acesso = DizendoOQueFalta(Exigidas[indice].Permissao, seguinte);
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

    private sealed record Exigencia(PermissaoIngresso Permissao, bool RegistraSoARecusa = false)
    {
        public Task<AcessoNaFase> DecidirAsync(
            IAcessoNaFaseDoProcesso acessos, Guid processoSeletivoId, Guid faseId, CancellationToken cancellationToken) =>
            RegistraSoARecusa
                ? acessos.ExigirSemEntregarDadoAsync(Permissao.Requisito, processoSeletivoId, faseId, cancellationToken)
                : acessos.ExigirAsync(Permissao.Requisito, processoSeletivoId, faseId, cancellationToken);
    }
}
