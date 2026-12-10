namespace Unifesspa.UniPlus.Autorizacao.Application.Queries.FilasDeAcesso;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Autorizacao.Application.Abstractions;
using Unifesspa.UniPlus.Autorizacao.Application.Commands.Pedidos;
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
        IProvidenciaRepository providencias,
        IPedidoDeConcessaoRepository pedidos,
        IVerificadorDeAcesso verificador,
        IUserContext userContext,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(providencias);
        ArgumentNullException.ThrowIfNull(pedidos);
        ArgumentNullException.ThrowIfNull(verificador);
        ArgumentNullException.ThrowIfNull(userContext);
        ArgumentNullException.ThrowIfNull(timeProvider);

        if (IdentidadeDoToken.PessoaDe(userContext) is not { } pessoa)
        {
            return Result<TotaisDasFilasDeAcessoDto>.Failure(PedidoHandlerErros.IdentidadeIncompleta());
        }

        return await CalcularAsync(pessoa, providencias, pedidos, verificador, timeProvider, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result<TotaisDasFilasDeAcessoDto>> CalcularAsync(
        PessoaNoToken pessoa,
        IProvidenciaRepository providencias,
        IPedidoDeConcessaoRepository pedidos,
        IVerificadorDeAcesso verificador,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        long? totalDeProvidencias = await ContarProvidenciasSePermitidoAsync(providencias, verificador, timeProvider, cancellationToken).ConfigureAwait(false);
        AcessoDoAprovador? acesso = await AcessoDoAprovador
            .ConsultarAsync(verificador, FinalidadeDoAcesso.Fila, pedidoId: null, cancellationToken).ConfigureAwait(false);
        if (acesso is null)
        {
            return Result<TotaisDasFilasDeAcessoDto>.Failure(PedidoHandlerErros.IdentidadeIncompleta());
        }

        return await CalcularTotaisDosPedidosAsync(totalDeProvidencias, acesso, pessoa, pedidos, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result<TotaisDasFilasDeAcessoDto>> CalcularTotaisDosPedidosAsync(
        long? totalDeProvidencias,
        AcessoDoAprovador acesso,
        PessoaNoToken pessoa,
        IPedidoDeConcessaoRepository pedidos,
        CancellationToken cancellationToken)
    {
        long? gestor = await ContarPedidosSePermitidoAsync(
            acesso.Funcional, FilaDePedidos.Gestor, pessoa, pedidos, cancellationToken).ConfigureAwait(false);
        long? representante = await ContarPedidosSePermitidoAsync(
            acesso.ProtecaoDeDados, FilaDePedidos.ProtecaoDeDados, pessoa, pedidos, cancellationToken).ConfigureAwait(false);

        return Result<TotaisDasFilasDeAcessoDto>.Success(new(totalDeProvidencias, gestor, representante));
    }

    private static async Task<long?> ContarProvidenciasSePermitidoAsync(
        IProvidenciaRepository providencias, IVerificadorDeAcesso verificador, TimeProvider timeProvider, CancellationToken cancellationToken)
    {
        DecisaoPermitida? permitida = (await AcessoAProvidencia
            .AvaliarLeituraAsync(verificador, cancellationToken).ConfigureAwait(false)).Permitida;
        return permitida is null ? null : await providencias.ContarPendentesAsync(timeProvider.GetUtcNow(), cancellationToken).ConfigureAwait(false);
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
