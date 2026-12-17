namespace Unifesspa.UniPlus.Selecao.Application.Queries.ComposicaoDasBancas;

using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Unicode;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// Procura a conta pelo CPF na ordem em que cada passo só depende do que o anterior confirmou: permissão na banca, leitura
/// do corpo e CPF válido, reserva do limite de consultas, registro de início e busca no provedor de identidade e, antes de
/// responder, registro do desfecho. O corpo só é lido, uma única vez, depois da permissão, e a recusa dele, como a do CPF
/// ou a falha da leitura, deixa a busca não executada. Nenhuma parada antes da busca consome mais do que o passo que a causou, e o provedor só é chamado
/// depois de tudo isso. O registro final que falha vira 503 sem dado da conta.
/// </summary>
public sealed class ConsultarContaParaDesignacaoQueryHandler(
    AcessoDaConsultaDeConta acesso,
    ILimiteDeConsultasDeConta limite,
    IContasPorCpf contas,
    IRegistroDaConsultaDeConta registro)
{
    private static readonly JsonSerializerOptions OpcoesDoPedido = new(JsonSerializerDefaults.Web) { NumberHandling = JsonNumberHandling.Strict };

    public async Task<Result<ContaParaDesignacaoDto>> Handle(ConsultarContaParaDesignacaoQuery consulta, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(consulta);

        Result<DecisaoPermitida> decisao = await acesso.DecidirAsync(consulta, cancellationToken).ConfigureAwait(false);

        return decisao.IsFailure
            ? Result<ContaParaDesignacaoDto>.Failure(decisao.Error!)
            : await ConsultarComAcessoAsync(decisao.Value!.Registro, consulta.LeitorDoCorpo, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<ContaParaDesignacaoDto>> ConsultarComAcessoAsync(
        RegistroDecisaoAcesso acessoPermitido, LeitorDoCorpoDaConsulta leitor, CancellationToken cancellationToken)
    {
        ReadOnlyMemory<byte> corpo = await LerCorpoAsync(leitor, acessoPermitido, cancellationToken).ConfigureAwait(false);
        Result<Cpf> cpf = CpfDoCorpo(corpo);

        return cpf.IsFailure
            ? await RecusarPedidoAsync(acessoPermitido, cpf.Errors, cancellationToken).ConfigureAwait(false)
            : await ReservarEBuscarAsync(acessoPermitido, cpf.Value!, cancellationToken).ConfigureAwait(false);
    }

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
            await registro.RegistrarFinalAsync(acessoPermitido, SituacaoDaBuscaDeConta.BuscaNaoExecutada, null, cancellationToken).ConfigureAwait(false);
            throw;
        }
    }

    // Corpo ausente, ilegível ou de tipo incorreto recusa com 400; o CPF vazio ou inválido recusa com 422, no campo cpf.
    private static Result<Cpf> CpfDoCorpo(ReadOnlyMemory<byte> corpo)
    {
        Result<PedidoDeConsultaDeConta> pedido = PedidoDoCorpo(corpo);
        if (pedido.IsFailure)
        {
            return Result<Cpf>.ValidationFailure(pedido.Errors);
        }

        Result<Cpf> cpf = Cpf.Criar(pedido.Value!.Cpf);

        return cpf.IsSuccess ? cpf : Result<Cpf>.ValidationFailure([new FieldError("cpf", cpf.Error!)]);
    }

    private static Result<PedidoDeConsultaDeConta> PedidoDoCorpo(ReadOnlyMemory<byte> corpo) =>
        corpo.IsEmpty ? Result<PedidoDeConsultaDeConta>.Failure(ConsultaDeContaErrors.CorpoAusente())
        : !Utf8.IsValid(corpo.Span) ? Result<PedidoDeConsultaDeConta>.Failure(ConsultaDeContaErrors.CorpoIlegivel())
        : PedidoDoTexto(corpo);

    private static Result<PedidoDeConsultaDeConta> PedidoDoTexto(ReadOnlyMemory<byte> corpo)
    {
        try
        {
            using JsonDocument documento = JsonDocument.Parse(corpo);
            return PedidoDoDocumento(documento);
        }
        catch (JsonException)
        {
            return Result<PedidoDeConsultaDeConta>.Failure(ConsultaDeContaErrors.CorpoIlegivel());
        }
    }

    private static Result<PedidoDeConsultaDeConta> PedidoDoDocumento(JsonDocument documento)
    {
        try
        {
            PedidoDeConsultaDeConta? pedido = documento.Deserialize<PedidoDeConsultaDeConta>(OpcoesDoPedido);

            return pedido is null
                ? Result<PedidoDeConsultaDeConta>.Failure(ConsultaDeContaErrors.CorpoAusente())
                : Result<PedidoDeConsultaDeConta>.Success(pedido);
        }
        catch (JsonException)
        {
            return Result<PedidoDeConsultaDeConta>.Failure(ConsultaDeContaErrors.CorpoComTipoIncorreto());
        }
    }

    private async Task<Result<ContaParaDesignacaoDto>> RecusarPedidoAsync(
        RegistroDecisaoAcesso acessoPermitido, IReadOnlyList<FieldError> recusas, CancellationToken cancellationToken)
    {
        await registro.RegistrarFinalAsync(acessoPermitido, SituacaoDaBuscaDeConta.BuscaNaoExecutada, null, cancellationToken).ConfigureAwait(false);

        return Result<ContaParaDesignacaoDto>.ValidationFailure(recusas);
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
