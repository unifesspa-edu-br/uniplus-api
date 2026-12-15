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
internal static class LeituraRegistradaDeAssinantes
{
    public static async Task<DecisaoPermitida?> PermitirAsync(
        Guid unidadeId, string resourceTipo, IVerificadorDeAcesso verificador, CancellationToken cancellationToken)
    {
        ResourceContext resource = ResourceContext.From(resourceTipo, ClassificacaoDeProtecao.Pessoal, unidadeId).Value!;
        DecisaoDeAcesso decisao = await verificador.AvaliarAsync(PermissaoConfiguracao.AssinantesManter.Requisito, resource, cancellationToken).ConfigureAwait(false);
        if (decisao is DecisaoPermitida permitida)
        {
            return permitida;
        }

        await verificador.RegistrarDesfechoAsync([decisao], IntencaoDoRegistro.Pedido, cancellationToken).ConfigureAwait(false);
        return null;
    }

    /// <summary>Registra a leitura de cada pessoa entregue. A falha de gravação propaga e a resposta é recusada.</summary>
    public static Task RegistrarAsync(
        DecisaoPermitida permitida, string resourceTipo, IReadOnlyCollection<Guid> pessoas, IVerificadorDeAcesso verificador, CancellationToken cancellationToken) =>
        pessoas.Count == 0
            ? verificador.RegistrarDesfechoAsync([permitida], IntencaoDoRegistro.Pedido, cancellationToken)
            : verificador.RegistrarParaCadaAsync(permitida, resourceTipo, pessoas, cancellationToken: cancellationToken);

    public static Result<T> NaoEncontrado<T>() => Result<T>.Failure(RecusasDoCadastroDeAssinantes.NaoEncontrado);
}
