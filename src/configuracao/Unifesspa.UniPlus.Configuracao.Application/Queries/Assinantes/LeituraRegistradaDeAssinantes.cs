namespace Unifesspa.UniPlus.Configuracao.Application.Queries.Assinantes;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Configuracao.Application.Commands.Assinantes;
using Unifesspa.UniPlus.Configuracao.Application.Permissoes;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// A decisão de acesso que antecede toda leitura de dado pessoal do cadastro de assinantes e o registro, por pessoa lida,
/// que a precede a resposta (ADR-0153). Sem permissão na unidade, o desfecho fica registrado e a resposta é a de «não existe».
/// </summary>
public static class LeituraRegistradaDeAssinantes
{
    /// <summary>Monta o resource pessoal da unidade, recusando identificador vazio.</summary>
    public static ResourceContext? ResourceDaUnidade(string resourceTipo, Guid unidadeId) =>
        unidadeId == Guid.Empty ? null : ResourceContext.From(resourceTipo, ClassificacaoDeProtecao.Pessoal, unidadeId).Value;

    /// <summary>
    /// Avalia o acesso sem registrá-lo e, só quando não é permitido, registra o desfecho recusado. O registro da
    /// permitida fica com quem lê, por pessoa.
    /// </summary>
    public static async Task<DecisaoDeAcesso> DecidirERegistrarRecusaAsync(
        PermissionRequirement requisito, ResourceContext resource, IVerificadorDeAcesso verificador, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(verificador);
        DecisaoDeAcesso decisao = await verificador.AvaliarAsync(requisito, resource, cancellationToken).ConfigureAwait(false);
        if (decisao is not DecisaoPermitida)
        {
            await verificador.RegistrarDesfechoAsync([decisao], IntencaoDoRegistro.Pedido, cancellationToken).ConfigureAwait(false);
        }

        return decisao;
    }

    internal static async Task<DecisaoPermitida?> PermitirAsync(
        Guid unidadeId, string resourceTipo, IVerificadorDeAcesso verificador, CancellationToken cancellationToken)
    {
        if (ResourceDaUnidade(resourceTipo, unidadeId) is not { } resource)
        {
            return null;
        }

        return await DecidirERegistrarRecusaAsync(PermissaoConfiguracao.AssinantesManter.Requisito, resource, verificador, cancellationToken).ConfigureAwait(false) as DecisaoPermitida;
    }

    /// <summary>Registra a leitura de cada pessoa entregue. A falha de gravação propaga e a resposta é recusada.</summary>
    internal static Task RegistrarAsync(
        DecisaoPermitida permitida, string resourceTipo, IReadOnlyCollection<Guid> pessoas, IVerificadorDeAcesso verificador, CancellationToken cancellationToken) =>
        pessoas.Count == 0
            ? verificador.RegistrarDesfechoAsync([permitida], IntencaoDoRegistro.Pedido, cancellationToken)
            : verificador.RegistrarParaCadaAsync(permitida, resourceTipo, pessoas, cancellationToken: cancellationToken);

    internal static Result<T> NaoEncontrado<T>() => Result<T>.Failure(RecusasDoCadastroDeAssinantes.NaoEncontrado);
}
