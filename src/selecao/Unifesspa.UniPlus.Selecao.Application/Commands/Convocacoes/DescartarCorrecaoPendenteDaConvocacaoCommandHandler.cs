namespace Unifesspa.UniPlus.Selecao.Application.Commands.Convocacoes;

using Domain.Interfaces;
using Domain.ValueObjects;

using Kernel.Results;

using Services.Convocacoes;
using Services.Inscricoes;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;

/// <summary>
/// Descarta a correção pendente do formulário que esta convocação enviou; a de outra convocação não se apaga aqui. Não confere
/// o prazo: o que ficou sem enviar pode ser descartado depois dele (ADR-0141).
/// </summary>
public static class DescartarCorrecaoPendenteDaConvocacaoCommandHandler
{
    public static async Task<Result> Handle(
        DescartarCorrecaoPendenteDaConvocacaoCommand command, AcessoAConvocacao acesso, ICorrecaoPendenteRepository correcoes,
        DescarteDaCorrecaoPendente descarte, IUserContext userContext, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(acesso);
        ArgumentNullException.ThrowIfNull(correcoes);
        ArgumentNullException.ThrowIfNull(descarte);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        Result<FormularioDeUmaConvocacao> pedido = await acesso.ObterFormularioAsync(
            command.ProcessoSeletivoId, command.Formulario, userContext, cancellationToken).ConfigureAwait(false);
        return pedido.IsFailure
            ? Result.Failure(pedido.Error!)
            : await DescartarAsync(pedido.Value!, correcoes, descarte, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result> DescartarAsync(
        FormularioDeUmaConvocacao pedido, ICorrecaoPendenteRepository correcoes, DescarteDaCorrecaoPendente descarte,
        IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        string codigo = pedido.Pedido.Formulario.Codigo.Valor;
        CorrecoesDaInscricao daConvocacao = await correcoes
            .ObterDaConvocacaoAsync(pedido.Inscricao.Id, pedido.Convocacao.Convocacao.Id, cancellationToken).ConfigureAwait(false);
        CorrecoesDaInscricao doFormulario = daConvocacao.SomenteDosFormularios(daConvocacao.RecebeCorrecao(codigo) ? [codigo] : []);
        Result resultado = await descarte.DescartarAsync(pedido.Inscricao, doFormulario, cancellationToken).ConfigureAwait(false);
        if (resultado.IsSuccess)
        {
            await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        }

        return resultado;
    }
}
