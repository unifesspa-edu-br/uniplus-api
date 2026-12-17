namespace Unifesspa.UniPlus.Selecao.Application.Queries.ComposicaoDasBancas;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// Procura a conta pelo CPF na ordem em que cada passo só depende do que o anterior confirmou: permissão na banca, CPF
/// válido, reserva do limite de consultas, registro de início e busca no provedor de identidade e, antes de responder,
/// registro do desfecho. Nenhuma parada antes da busca consome mais do que o passo que a causou, e o provedor só é
/// chamado depois de tudo isso. O registro final que falha vira 503 sem dado da conta.
/// </summary>
public sealed class ConsultarContaParaDesignacaoQueryHandler(
    AcessoDaConsultaDeConta acesso,
    ILimiteDeConsultasDeConta limite,
    IContasPorCpf contas,
    IRegistroDaConsultaDeConta registro)
{
    public async Task<Result<ContaParaDesignacaoDto>> Handle(ConsultarContaParaDesignacaoQuery consulta, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(consulta);

        Result<DecisaoPermitida> decisao = await acesso.DecidirAsync(consulta, cancellationToken).ConfigureAwait(false);
        if (decisao.IsFailure)
        {
            return Result<ContaParaDesignacaoDto>.Failure(decisao.Error!);
        }

        RegistroDecisaoAcesso acessoPermitido = decisao.Value!.Registro;
        Result<Cpf> cpf = Cpf.Criar(consulta.Cpf);

        return cpf.IsFailure
            ? await RecusarCpfAsync(acessoPermitido, cpf.Error!, cancellationToken).ConfigureAwait(false)
            : await ReservarEBuscarAsync(acessoPermitido, cpf.Value!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<ContaParaDesignacaoDto>> RecusarCpfAsync(
        RegistroDecisaoAcesso acessoPermitido, DomainError erroDoCpf, CancellationToken cancellationToken)
    {
        await registro.RegistrarFinalAsync(acessoPermitido, SituacaoDaBuscaDeConta.BuscaNaoExecutada, null, cancellationToken).ConfigureAwait(false);

        return Result<ContaParaDesignacaoDto>.ValidationFailure([new FieldError("cpf", erroDoCpf)]);
    }

    private async Task<Result<ContaParaDesignacaoDto>> ReservarEBuscarAsync(
        RegistroDecisaoAcesso acessoPermitido, Cpf cpf, CancellationToken cancellationToken)
    {
        ResultadoDaReservaDeConsulta reserva = await limite.ReservarAsync(
            acessoPermitido.AtorEmissor, acessoPermitido.AtorContaId, cancellationToken).ConfigureAwait(false);
        if (reserva is not ConsultaReservada)
        {
            await registro.RegistrarFinalAsync(acessoPermitido, SituacaoDaBuscaDeConta.BuscaNaoExecutada, null, cancellationToken).ConfigureAwait(false);
            throw RecusaDoLimite(reserva);
        }

        await registro.RegistrarInicioAsync(acessoPermitido, cancellationToken).ConfigureAwait(false);

        return await BuscarAsync(acessoPermitido, cpf, cancellationToken).ConfigureAwait(false);
    }

    // O excesso responde 429 com o prazo; a reserva que não se confirmou responde 503, como a consulta indisponível.
    private static Exception RecusaDoLimite(ResultadoDaReservaDeConsulta reserva) => reserva is LimiteDeConsultasExcedido excedido
        ? new LimiteDeConsultasExcedidoException(excedido.TempoRestante)
        : new ContasIndisponiveisException();

    private async Task<Result<ContaParaDesignacaoDto>> BuscarAsync(
        RegistroDecisaoAcesso acessoPermitido, Cpf cpf, CancellationToken cancellationToken)
    {
        ContaEncontrada? conta = await ProcurarAsync(acessoPermitido, cpf, cancellationToken).ConfigureAwait(false);
        SituacaoDaBuscaDeConta situacao = conta is null ? SituacaoDaBuscaDeConta.SemContaDisponivel : SituacaoDaBuscaDeConta.Encontrada;
        await registro.RegistrarFinalAsync(acessoPermitido, situacao, null, cancellationToken).ConfigureAwait(false);

        return conta is null
            ? Result<ContaParaDesignacaoDto>.Failure(ConsultaDeContaErrors.ContaNaoEncontrada())
            : Result<ContaParaDesignacaoDto>.Success(new(conta.ContaId, conta.NomeParaExibicao, cpf.Valor));
    }

    // O provedor que falha deixa o desfecho registrado como falha na busca antes de a exceção seguir para o 503.
    private async Task<ContaEncontrada?> ProcurarAsync(RegistroDecisaoAcesso acessoPermitido, Cpf cpf, CancellationToken cancellationToken)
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
