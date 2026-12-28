namespace Unifesspa.UniPlus.Selecao.Application.Services.ContasPorCpf;

using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Unicode;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Queries.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;

/// <summary>
/// O CPF do corpo da consulta de conta. Corpo ausente, ilegível ou de tipo incorreto recusa com 400; o CPF vazio ou
/// inválido recusa com 422, no campo cpf.
/// </summary>
internal static class CpfDoCorpoDaConsulta
{
    private static readonly JsonSerializerOptions OpcoesDoPedido = new(JsonSerializerDefaults.Web) { NumberHandling = JsonNumberHandling.Strict };

    internal static Result<Cpf> Ler(ReadOnlyMemory<byte> corpo)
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
}
