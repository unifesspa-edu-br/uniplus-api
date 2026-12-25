namespace Unifesspa.UniPlus.Infrastructure.Core.Authorization;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;

/// <summary>Recusa acesso por designação onde o módulo de seleção não está disponível.</summary>
internal sealed class DesignacoesSemSelecao : IDesignacaoDeBanca
{
    public Task<bool> TemDesignacaoVigenteAsync(string emissor, string contaId, Guid processoId,
        VinculosDaBanca banca, DateTimeOffset instante, CancellationToken cancellationToken) => Task.FromResult(false);

    public Task<bool> IntegraABancaAsync(string emissor, string contaId, Guid processoId,
        VinculosDaBanca banca, DateTimeOffset instante, CancellationToken cancellationToken) => Task.FromResult(false);

    public Task<bool> ExercePresidenciaAsync(string emissor, string contaId, Guid processoId,
        VinculosDaBanca banca, DateTimeOffset instante, CancellationToken cancellationToken) => Task.FromResult(false);

    public Task<bool> ConduzOTrabalhoDaBancaAsync(string emissor, string contaId, Guid processoId,
        VinculosDaBanca banca, DateTimeOffset instante, CancellationToken cancellationToken) => Task.FromResult(false);

    public Task<bool> ExisteDesignacaoVigenteAsync(Guid bancaId, DateTimeOffset instante, CancellationToken cancellationToken) =>
        Task.FromResult(false);
}
