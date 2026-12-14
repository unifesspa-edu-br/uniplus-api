namespace Unifesspa.UniPlus.Autorizacao.Application.Commands.RevisoesDasConcessoes;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Autorizacao.Application.Commands.Perfis;
using Unifesspa.UniPlus.Autorizacao.Application.DTOs;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Os handlers das decisões da revisão das concessões; os casos de uso vivem em <see cref="DecisoesDaRevisao"/>.</summary>
public static class DecidirNaRevisaoDasConcessoesCommandHandler
{
    public static async Task<(Result<RevisaoDasConcessoesDto> Resposta, IEnumerable<object> Mensagens)> Handle(
        EnviarDecisoesDaRevisaoCommand command, DecisoesDaRevisao decisoes, IVerificadorDeAcesso verificador, IRegistroDePedidosDeEmail registro, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(registro);
        ArgumentNullException.ThrowIfNull(decisoes);

        return await CascataAsync(await decisoes.EnviarDecisoesDaGestaoAsync(command.PerfilId, command.Dados, verificador, cancellationToken).ConfigureAwait(false), registro, cancellationToken).ConfigureAwait(false);
    }

    public static async Task<(Result<RevisaoDasConcessoesDto> Resposta, IEnumerable<object> Mensagens)> Handle(
        DecidirRetidaDaRevisaoCommand command, DecisoesDaRevisao decisoes, IVerificadorDeAcesso verificador, IRegistroDePedidosDeEmail registro, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(registro);
        ArgumentNullException.ThrowIfNull(decisoes);

        return await CascataAsync(await decisoes
            .DecidirRetidaAsync(command.PerfilId, command.ConcessaoId, command.Dados, verificador, cancellationToken)
            .ConfigureAwait(false), registro, cancellationToken).ConfigureAwait(false);
    }

    public static async Task<(Result<RevisaoDasConcessoesDto> Resposta, IEnumerable<object> Mensagens)> Handle(
        DecidirEtapaDaProtecaoDaRevisaoCommand command, DecisoesDaRevisao decisoes, IVerificadorDeAcesso verificador, IRegistroDePedidosDeEmail registro, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(registro);
        ArgumentNullException.ThrowIfNull(decisoes);

        return await CascataAsync(await decisoes
            .DecidirEtapaDaProtecaoAsync(command.PerfilId, command.Dados, verificador, cancellationToken)
            .ConfigureAwait(false), registro, cancellationToken).ConfigureAwait(false);
    }

    public static async Task<(Result<RevisaoDasConcessoesDto> Resposta, IEnumerable<object> Mensagens)> Handle(
        EncerrarRevisaoDoPerfilCommand command, DecisoesDaRevisao decisoes, IVerificadorDeAcesso verificador, IRegistroDePedidosDeEmail registro, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(registro);
        ArgumentNullException.ThrowIfNull(decisoes);

        return await CascataAsync(await decisoes.EncerrarAsync(command.PerfilId, command.Dados, verificador, cancellationToken).ConfigureAwait(false), registro, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<(Result<RevisaoDasConcessoesDto> Resposta, IEnumerable<object> Mensagens)> CascataAsync(
        GravacaoDaOperacao<RevisaoDasConcessoesDto> gravacao, IRegistroDePedidosDeEmail registro, CancellationToken cancellationToken) =>
        (gravacao.Resultado, await registro.ConverterAsync(gravacao.Avisos, cancellationToken).ConfigureAwait(false));
}
