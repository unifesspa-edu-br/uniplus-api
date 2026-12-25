namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ComposicaoDasBancas;

using System.Collections.Concurrent;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>O contador de consultas no lugar do banco: devolve o desfecho combinado e conta quantas reservas foram pedidas.</summary>
internal sealed class LimiteDeConsultasSimulado : ILimiteDeConsultasDeConta
{
    private int _reservas;

    public ResultadoDaReservaDeConsulta Resultado { get; set; } = new ConsultaReservada();

    public int Reservas => Volatile.Read(ref _reservas);

    public Task<ResultadoDaReservaDeConsulta> ReservarAsync(string emissor, string contaId, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _reservas);

        return Task.FromResult(Resultado);
    }
}

/// <summary>O provedor de identidade no lugar do Keycloak: devolve a conta combinada e guarda os CPFs que recebeu.</summary>
internal sealed class ContasPorCpfSimulado : IContasPorCpf
{
    private readonly ConcurrentQueue<string> _cpfs = new();

    public ContaEncontrada? Conta { get; set; } =
        new(TestAuthHandler.DefaultIssuer, "conta-procurada-ficticia", "Maria de Souza Ficticia", "maria.ficticia@instituicao.test");

    public IReadOnlyList<string> CpfsConsultados => [.. _cpfs];

    public Task<ContaEncontrada?> ObterAsync(Cpf cpf, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(cpf);
        _cpfs.Enqueue(cpf.Valor);

        return Task.FromResult(Conta);
    }
}

/// <summary>
/// O registro restrito de acesso que guarda em memória o que recebeu. Com <see cref="FalharNaEntradaFinal"/> ligado, recusa
/// a entrada do desfecho como o registro real recusa quando não consegue gravar.
/// </summary>
internal sealed class RegistroDaConsultaObservado : IRegistroOperacionalRestrito
{
    private readonly ConcurrentQueue<RegistroDecisaoAcesso> _registrados = new();

    public bool FalharNaEntradaFinal { get; set; }

    public IReadOnlyList<RegistroDecisaoAcesso> Registrados => [.. _registrados];

    public IReadOnlyList<RegistroDecisaoAcesso> DaConta(string contaId) => [.. _registrados.Where(r => r.AtorContaId == contaId)];

    public Task RegistrarAsync(IReadOnlyList<RegistroDecisaoAcesso> registros, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(registros);
        if (FalharNaEntradaFinal && registros.Any(r => r.ConsultaDeConta?.Momento == MomentoDaConsultaDeConta.Final))
        {
            throw new RegistroDeAcessoNaoGravadoException();
        }

        foreach (RegistroDecisaoAcesso registro in registros)
        {
            _registrados.Enqueue(registro);
        }

        return Task.CompletedTask;
    }
}
