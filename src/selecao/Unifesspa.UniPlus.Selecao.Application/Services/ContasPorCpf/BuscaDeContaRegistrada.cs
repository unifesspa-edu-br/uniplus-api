namespace Unifesspa.UniPlus.Selecao.Application.Services.ContasPorCpf;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Queries.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Portarias;

/// <summary>
/// A busca da conta pelo CPF depois da permissão concedida: reserva do limite de consultas, registro de início, busca no
/// provedor de identidade e registro do desfecho antes de responder. O registro final que falha vira 503 sem dado da conta.
/// </summary>
public sealed class BuscaDeContaRegistrada(ILimiteDeConsultasDeConta limite, IContasPorCpf contas, IRegistroDaConsultaDeConta registro)
{
    /// <summary>
    /// Lê o CPF do corpo, já concedida a permissão. A recusa do corpo ou do CPF, como a falha da leitura, deixa o desfecho
    /// registrado com a busca não executada.
    /// </summary>
    internal async Task<Result<Cpf>> LerCpfAsync(
        RegistroDecisaoAcesso acessoPermitido, LeitorDoCorpoDaConsulta leitor, CancellationToken cancellationToken)
    {
        Result<Cpf> cpf = CpfDoCorpoDaConsulta.Ler(await LerCorpoAsync(leitor, acessoPermitido, cancellationToken).ConfigureAwait(false));
        if (cpf.IsFailure)
        {
            await RegistrarNaoExecutadaAsync(acessoPermitido, cancellationToken).ConfigureAwait(false);
        }

        return cpf;
    }

    /// <param name="serve">A conta achada que não passa é recusada como sem e-mail institucional; nulo aceita qualquer conta.</param>
    internal async Task<Result<ContaEncontrada>> BuscarAsync(
        RegistroDecisaoAcesso acessoPermitido, Cpf cpf, CancellationToken cancellationToken, Func<ContaEncontrada, bool>? serve = null)
    {
        ContaProcurada procurada = await ProcurarAsync(acessoPermitido, cpf, serve, cancellationToken).ConfigureAwait(false);

        return procurada.Recusa is { } recusa
            ? Result<ContaEncontrada>.Failure(recusa)
            : Result<ContaEncontrada>.Success(procurada.Conta!);
    }

    /// <summary>A mesma busca, que devolve a conta achada também quando ela é recusada, para a conferência que soma recusas.</summary>
    internal async Task<ContaProcurada> ProcurarAsync(
        RegistroDecisaoAcesso acessoPermitido, Cpf cpf, Func<ContaEncontrada, bool>? serve, CancellationToken cancellationToken)
    {
        await ReservarAsync(acessoPermitido, cancellationToken).ConfigureAwait(false);
        await registro.RegistrarInicioAsync(acessoPermitido, cancellationToken).ConfigureAwait(false);

        ContaEncontrada? conta = await ObterContaAsync(acessoPermitido, cpf, cancellationToken).ConfigureAwait(false);
        (SituacaoDaBuscaDeConta situacao, DomainError? recusa) = Desfecho(conta, serve);
        await registro.RegistrarFinalAsync(acessoPermitido, situacao, null, cancellationToken).ConfigureAwait(false);

        return new(conta, recusa);
    }

    private static (SituacaoDaBuscaDeConta, DomainError?) Desfecho(ContaEncontrada? conta, Func<ContaEncontrada, bool>? serve) =>
        conta is null ? (SituacaoDaBuscaDeConta.SemContaDisponivel, ConsultaDeContaErrors.ContaNaoEncontrada())
        : serve?.Invoke(conta) == false ? (SituacaoDaBuscaDeConta.ContaSemEmailInstitucional, PortariaErrors.ContaSemEmailInstitucional())
        : (SituacaoDaBuscaDeConta.Encontrada, null);

    // A leitura que falha, inclusive a do corpo acima do limite, deixa o desfecho registrado antes de a exceção seguir.
    private async Task<ReadOnlyMemory<byte>> LerCorpoAsync(
        LeitorDoCorpoDaConsulta leitor, RegistroDecisaoAcesso acessoPermitido, CancellationToken cancellationToken)
    {
        try
        {
            return await leitor(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception excecao) when (excecao is not OperationCanceledException)
        {
            await RegistrarNaoExecutadaAsync(acessoPermitido, cancellationToken).ConfigureAwait(false);
            throw;
        }
    }

    private Task RegistrarNaoExecutadaAsync(RegistroDecisaoAcesso acessoPermitido, CancellationToken cancellationToken) =>
        registro.RegistrarFinalAsync(acessoPermitido, SituacaoDaBuscaDeConta.BuscaNaoExecutada, null, cancellationToken);

    private async Task ReservarAsync(RegistroDecisaoAcesso acessoPermitido, CancellationToken cancellationToken)
    {
        ResultadoDaReservaDeConsulta reserva = await limite.ReservarAsync(
            acessoPermitido.AtorEmissor, acessoPermitido.AtorContaId, cancellationToken).ConfigureAwait(false);
        if (reserva is not ConsultaReservada)
        {
            await RegistrarNaoExecutadaAsync(acessoPermitido, cancellationToken).ConfigureAwait(false);
            throw RecusaDoLimite(reserva);
        }
    }

    // O excesso responde 429 com o prazo; a reserva que não se confirmou responde 503, como a consulta indisponível.
    private static Exception RecusaDoLimite(ResultadoDaReservaDeConsulta reserva) => reserva is LimiteDeConsultasExcedido excedido
        ? new LimiteDeConsultasExcedidoException(excedido.TempoRestante)
        : new ContasIndisponiveisException();

    // O provedor que falha deixa o desfecho registrado como falha na busca antes de a exceção seguir para o 503.
    private async Task<ContaEncontrada?> ObterContaAsync(RegistroDecisaoAcesso acessoPermitido, Cpf cpf, CancellationToken cancellationToken)
    {
        try
        {
            return await contas.ObterAsync(cpf, cancellationToken).ConfigureAwait(false);
        }
        catch (ContasIndisponiveisException)
        {
            await registro.RegistrarFinalAsync(acessoPermitido, SituacaoDaBuscaDeConta.FalhaNaBusca, null, cancellationToken).ConfigureAwait(false);
            throw;
        }
    }
}

internal sealed record ContaProcurada(ContaEncontrada? Conta, DomainError? Recusa)
{
    public override string ToString() => nameof(ContaProcurada);
}
