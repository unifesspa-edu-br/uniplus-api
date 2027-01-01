namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Decide a permissão nas fases do processo, cada uma na unidade que a conduz na versão vigente (ADR-0079), para o pedido que não
/// aponta uma fase. A versão vigente é lida uma só vez, qualquer que seja o número de fases.
/// </summary>
public sealed class AcessoEmAlgumaFase(ConfiguracaoVigenteDoProcesso vigentes, TimeProvider relogio)
{
    /// <summary>
    /// O desfecho do pedido que exige a permissão em ao menos uma fase, com o registro de acesso: o da fase que permitiu ou, sem
    /// nenhuma que permita, a recusa de cada fase avaliada. O processo que não existe, sem versão vigente ou sem fase com unidade é negado sem registro.
    /// </summary>
    /// <exception cref="InvalidOperationException">A configuração vigente existe e não pôde ser lida.</exception>
    /// <exception cref="RegistroDeAcessoNaoGravadoException">O registro exigido não foi gravado.</exception>
    public async Task<ResultadoDoAcesso> ExigirAsync(
        IVerificadorDeAcesso verificador, Guid processoId, PermissaoSelecao permissao, CancellationToken cancellationToken)
    {
        Result<ConfiguracaoVigente> vigente = await vigentes.LerAsync(processoId, relogio.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        if (vigente.IsFailure)
        {
            return ConfiguracaoVigenteDoProcesso.EhAusencia(vigente.Error!)
                ? ResultadoDoAcesso.Negado
                : throw ConfiguracaoVigenteDoProcesso.FalhaDeLeitura(vigente.Error!);
        }

        return await ExigenciaEmAlgumRecurso.ExigirAsync(
            verificador, FasesComRecurso(vigente.Value!.Configuracao, processoId).Select(fase => (permissao.Requisito, fase.Recurso)), cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// As fases em que a pessoa tem a permissão, sem registrar a permitida: o filtro da rota já registrou o pedido que permitiu.
    /// Sem nenhuma que permita, registra a recusa de cada fase avaliada em uma só chamada.
    /// </summary>
    /// <exception cref="RegistroDeAcessoNaoGravadoException">O registro exigido não foi gravado.</exception>
    internal static async Task<IReadOnlyList<FaseCronograma>> ExigirFasesPermitidasAsync(
        IVerificadorDeAcesso verificador, ConfiguracaoPublicada vigente, Guid processoId, PermissaoSelecao permissao, CancellationToken cancellationToken)
    {
        (List<FaseCronograma> permitidas, List<DecisaoDeAcesso> recusas) = await AvaliarFasesAsync(
            verificador, vigente, processoId, permissao, cancellationToken).ConfigureAwait(false);
        if (permitidas.Count == 0 && recusas.Count > 0)
        {
            await verificador.RegistrarDesfechoAsync(recusas, IntencaoDoRegistro.Pedido, cancellationToken).ConfigureAwait(false);
        }

        return permitidas;
    }

    private static async Task<(List<FaseCronograma> Permitidas, List<DecisaoDeAcesso> Recusas)> AvaliarFasesAsync(
        IVerificadorDeAcesso verificador, ConfiguracaoPublicada vigente, Guid processoId, PermissaoSelecao permissao, CancellationToken cancellationToken)
    {
        List<FaseCronograma> permitidas = [];
        List<DecisaoDeAcesso> recusas = [];
        foreach ((FaseCronograma fase, ResourceContext recurso) in FasesComRecurso(vigente, processoId))
        {
            DecisaoDeAcesso decisao = await verificador.AvaliarAsync(permissao.Requisito, recurso, cancellationToken).ConfigureAwait(false);
            if (decisao is DecisaoPermitida) permitidas.Add(fase);
            else recusas.Add(decisao);
        }

        return (permitidas, recusas);
    }

    // A fase sem unidade não tem onde decidir a permissão, e nunca recorre à unidade dona do processo.
    private static IEnumerable<(FaseCronograma Fase, ResourceContext Recurso)> FasesComRecurso(ConfiguracaoPublicada vigente, Guid processoId) =>
        from fase in vigente.Cronograma.CronogramaFases
        where fase.UnidadeResponsavel is not null
        orderby fase.Ordem
        select (fase, AcessoAoProcesso.ResourceDaFase(new UnidadeDaFase(fase.Id, fase.UnidadeResponsavel!.OrigemId), processoId));
}
