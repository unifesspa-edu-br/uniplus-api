namespace Unifesspa.UniPlus.Autorizacao.Application.Queries.FilasDeAcesso;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Autorizacao.Application.Abstractions;
using Unifesspa.UniPlus.Autorizacao.Application.Commands.Pedidos;
using Unifesspa.UniPlus.Autorizacao.Application.DTOs;
using Unifesspa.UniPlus.Autorizacao.Application.Queries.Pedidos;
using Unifesspa.UniPlus.Autorizacao.Application.Queries.Providencias;
using Unifesspa.UniPlus.Autorizacao.Domain.Interfaces;
using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Calcula os totais de cada fila somente quando a permissão correspondente está presente.</summary>
public static class ObterTotaisDasFilasDeAcessoQueryHandler
{
    public static async Task<Result<TotaisDasFilasDeAcessoDto>> Handle(
        ObterTotaisDasFilasDeAcessoQuery query,
        LeituraDaProvidencia leitura,
        IPedidoDeConcessaoRepository pedidos,
        IVerificadorDeAcesso verificador,
        IUserContext userContext,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(leitura);
        ArgumentNullException.ThrowIfNull(pedidos);
        ArgumentNullException.ThrowIfNull(verificador);
        ArgumentNullException.ThrowIfNull(userContext);

        if (IdentidadeDoToken.PessoaDe(userContext) is not { } pessoa)
        {
            return Result<TotaisDasFilasDeAcessoDto>.Failure(PedidoHandlerErros.IdentidadeIncompleta());
        }

        return await CalcularAsync(pessoa, leitura, pedidos, verificador, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result<TotaisDasFilasDeAcessoDto>> CalcularAsync(
        PessoaNoToken pessoa, LeituraDaProvidencia leitura, IPedidoDeConcessaoRepository pedidos,
        IVerificadorDeAcesso verificador, CancellationToken cancellationToken)
    {
        AcessoDoAprovador? acesso = await AcessoDoAprovador
            .ConsultarAsync(verificador, FinalidadeDoAcesso.Fila, pedidoId: null, cancellationToken).ConfigureAwait(false);
        if (acesso is null)
        {
            return Result<TotaisDasFilasDeAcessoDto>.Failure(PedidoHandlerErros.IdentidadeIncompleta());
        }

        long? totalDeProvidencias = await leitura.ContarPendentesAsync(verificador, cancellationToken).ConfigureAwait(false);
        long? gestor = await ContarPedidosSePermitidoAsync(
            acesso.Autoriza(FilaDePedidos.Gestor) is not null, FilaDePedidos.Gestor, pessoa, pedidos, cancellationToken).ConfigureAwait(false);
        long? representante = await ContarPedidosSePermitidoAsync(
            acesso.Autoriza(FilaDePedidos.ProtecaoDeDados) is not null, FilaDePedidos.ProtecaoDeDados, pessoa, pedidos, cancellationToken).ConfigureAwait(false);

        return Result<TotaisDasFilasDeAcessoDto>.Success(new(totalDeProvidencias, gestor, representante));
    }

    private static async Task<long?> ContarPedidosSePermitidoAsync(
        bool permitido,
        FilaDePedidos fila,
        PessoaNoToken pessoa,
        IPedidoDeConcessaoRepository pedidos,
        CancellationToken cancellationToken)
    {
        if (!permitido)
        {
            return null;
        }

        FiltroDePedidos filtro = new(fila, null, pessoa.Identidade, pessoa.EmailVerificadoNormalizado);
        return await pedidos.ContarAsync(filtro, cancellationToken).ConfigureAwait(false);
    }
}
