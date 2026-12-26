namespace Unifesspa.UniPlus.Selecao.Application.Services.ConfirmacaoDoEmail;

using Convocacoes;

using Domain.Errors;
using Domain.Interfaces;

using Kernel.Results;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;

/// <summary>
/// O formulário em que se pede ou se digita o código: aberto, com o envio no prazo, como para salvar.
/// O envio já feito não impede, porque o endereço se troca enquanto o prazo corre.
/// </summary>
public sealed class AcessoAoCodigoDoEmail(IProcessoSeletivoRepository processos, AcessoAConvocacao acesso)
{
    /// <summary>O formulário da candidata, com o processo travado para que a versão não mude durante o pedido.</summary>
    public async Task<Result<FormularioDeUmaConvocacao>> ObterFormularioAsync(
        Guid processoSeletivoId, FormularioPedido formulario, IUserContext userContext, CancellationToken cancellationToken)
    {
        await processos.TravarParaLeituraAsync(processoSeletivoId, cancellationToken).ConfigureAwait(false);

        return await acesso.ObterFormularioAsync(processoSeletivoId, formulario, userContext, cancellationToken).ConfigureAwait(false);
    }

    public static FieldError CampoNaoPedido() => new(null, new DomainError(
        ConfirmacaoDoEmailErrorCodes.CampoNaoPedido, "Este formulário não pede o endereço para videoconferência."));
}
