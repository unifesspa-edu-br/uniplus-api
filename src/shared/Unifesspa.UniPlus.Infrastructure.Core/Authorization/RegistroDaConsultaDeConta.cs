namespace Unifesspa.UniPlus.Infrastructure.Core.Authorization;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;

/// <summary>
/// Grava as entradas da consulta de conta pelo CPF no registro restrito de acesso: cada chamada publica uma entrada e só
/// retorna depois que o destino a confirmou. A falha de gravação segue a do registro de acesso e sai como
/// <see cref="RegistroDeAcessoNaoGravadoException"/>.
/// </summary>
public sealed class RegistroDaConsultaDeConta(IRegistroOperacionalRestrito registro) : IRegistroDaConsultaDeConta
{
    /// <inheritdoc />
    public Task RegistrarInicioAsync(RegistroDecisaoAcesso decisao, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(decisao);

        return registro.RegistrarAsync([decisao.ComConsultaDeConta(ConsultaDeContaRegistrada.Inicio())], cancellationToken);
    }

    /// <inheritdoc />
    public Task RegistrarFinalAsync(
        RegistroDecisaoAcesso decisao,
        SituacaoDaBuscaDeConta situacao,
        Guid? bancaSolicitadaId,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(decisao);

        return registro.RegistrarAsync(
            [decisao.ComConsultaDeConta(ConsultaDeContaRegistrada.Final(situacao, bancaSolicitadaId))], cancellationToken);
    }
}
