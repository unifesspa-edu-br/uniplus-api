namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Abstractions;

using Domain.Entities;
using Domain.Interfaces;
using Domain.ValueObjects;

using DTOs;

using Kernel.Results;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;

/// <summary>
/// Confere o pedido do candidato contra o formulário e o endereço e, sem recusa, grava o rascunho. A validação é estrutural:
/// só recusa por campo a resposta que viola uma restrição do formulário; nunca por obrigatoriedade, que é exigida somente na
/// submissão.
/// </summary>
public sealed class SalvamentoDoRascunho(ConferenciaDoPedidoDoRascunho conferenciaDoPedido, IInscricaoRepository inscricoes, IUnitOfWork unitOfWork)
{
    public async Task<Result> SalvarAsync(
        PedidoDoRascunho pedido, InscricaoRequest request, PrecondicaoIfMatch precondicao, IUserContext userContext, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(userContext);
        IReadOnlyList<FieldError> recusas = await conferenciaDoPedido.RecusasAsync(pedido, cancellationToken).ConfigureAwait(false);
        if (recusas.Count > 0)
        {
            return Result.ValidationFailure(recusas);
        }

        Result salvar = SalvarPreenchimento(pedido, request, precondicao, userContext);
        return salvar.IsFailure ? Result.ValidationFailure(salvar.Errors) : await GravarAsync(pedido.Inscricao, cancellationToken).ConfigureAwait(false);
    }

    private static Result SalvarPreenchimento(PedidoDoRascunho pedido, InscricaoRequest request, PrecondicaoIfMatch precondicao, IUserContext usuario) =>
        pedido.Inscricao.Salvar(PreenchimentoDoCandidato.ParaValidacao(OpcoesDeCursoDaInscricao.Reidratar(request.OfertaCursoId, request.OfertaCursoSegundaOpcaoId), pedido.Corpo.Respostas, pedido.Corpo.Grupos, pedido.Corpo.Aceites).ComAvaliacao(ConferenciaDoPedidoDoRascunho.AvaliarFormulario(pedido).Value!.Formulario), pedido.Contexto.Admitidas with { NomeCivilDoLogin = usuario.NomeCompleto, NomeSocialDoLogin = usuario.NomeSocial }, precondicao);

    private async Task<Result> GravarAsync(Inscricao inscricao, CancellationToken cancellationToken)
    {
        await inscricoes.AtualizarAsync(inscricao, cancellationToken).ConfigureAwait(false);
        await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }

}
