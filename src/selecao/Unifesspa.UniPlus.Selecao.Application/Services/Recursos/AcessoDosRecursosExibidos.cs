namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

internal sealed class AcessoDosRecursosExibidos(AcessoAsInscricoesExibidas exibidas)
{
    internal async Task<Result> RegistrarAsync(FaseComRecursosSemBanca fase,
        IReadOnlyList<RecursoQueAguardaBanca> recursos, CancellationToken cancellationToken)
    {
        foreach (IGrouping<UnidadeDaFase, RecursoQueAguardaBanca> daUnidade in recursos.GroupBy(recurso => Unidade(fase, recurso)))
        {
            Result registro = await RegistrarNaUnidadeAsync(fase.ProcessoSeletivoId, daUnidade, cancellationToken).ConfigureAwait(false);
            if (registro.IsFailure) return registro;
        }

        return Result.Success();
    }

    private async Task<Result> RegistrarNaUnidadeAsync(Guid processoId,
        IGrouping<UnidadeDaFase, RecursoQueAguardaBanca> recursos, CancellationToken cancellationToken)
    {
        Result<DecisaoPermitida> decisao = await exibidas.DecidirAsync(null, PermissaoSelecao.BancasIndicar.Requisito,
            AcessoAoProcesso.ResourceDaIndicacaoDeBanca(recursos.Key, processoId), cancellationToken).ConfigureAwait(false);
        if (decisao.IsFailure) return Result.Failure(decisao.Error!);
        await exibidas.RegistrarAsync(decisao.Value!, recursos.Select(static recurso => recurso.InscricaoId), cancellationToken)
            .ConfigureAwait(false);
        return Result.Success();
    }

    private static UnidadeDaFase Unidade(FaseComRecursosSemBanca fase, RecursoQueAguardaBanca recurso) =>
        fase.Lugares.Single(lugar => lugar.Lugar.TipoFaseOrigemId == recurso.TipoFaseOrigemId
            && lugar.Lugar.EtapaProcessoId == recurso.EtapaProcessoId).Unidade;
}
