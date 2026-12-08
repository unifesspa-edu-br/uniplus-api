namespace Unifesspa.UniPlus.Selecao.Application.Commands.MotivosDeDecisao;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;

/// <summary>Handler convention-based da edição de motivo; só a descrição muda, e por isso não há unicidade a reconferir.</summary>
public static class AtualizarMotivoDeDecisaoCommandHandler
{
    public static Task<Result> Handle(
        AtualizarMotivoDeDecisaoCommand command,
        IMotivoDeDecisaoRepository repository,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(unitOfWork);

        return AlteracaoDoMotivo.AplicarAsync(command.Id, ValidacaoDoMotivo.ValidarDescricao(command.Descricao).Errors, motivo => motivo.Atualizar(command.Descricao), repository, unitOfWork, cancellationToken);
    }
}
