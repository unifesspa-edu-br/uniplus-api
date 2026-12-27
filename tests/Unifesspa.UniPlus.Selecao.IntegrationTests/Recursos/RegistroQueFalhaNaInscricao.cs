namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;

/// <summary>O registro do pedido feito na borda passa; só o de cada inscrição exibida falha.</summary>
internal sealed class RegistroQueFalhaNaInscricao : IRegistroOperacionalRestrito
{
    public Task RegistrarAsync(IReadOnlyList<RegistroDecisaoAcesso> registros, CancellationToken cancellationToken) =>
        registros.Any(static registro => registro.InscricaoId is not null)
            ? throw new RegistroDeAcessoNaoGravadoException(new InvalidOperationException("falha de teste"))
            : Task.CompletedTask;
}
