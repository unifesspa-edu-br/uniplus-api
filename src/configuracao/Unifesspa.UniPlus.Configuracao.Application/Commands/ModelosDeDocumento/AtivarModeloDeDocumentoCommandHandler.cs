namespace Unifesspa.UniPlus.Configuracao.Application.Commands.ModelosDeDocumento;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento;
using Unifesspa.UniPlus.Kernel.Results;

public static class AtivarModeloDeDocumentoCommandHandler
{
    public static async Task<(Result Resposta, IEnumerable<object> Eventos)> Handle(AtivarModeloDeDocumentoCommand command, IModeloDeDocumentoRepository repository,
        IUnitOfWork unitOfWork, TimeProvider clock, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ModeloDeDocumento? modelo = await repository.ObterPorIdAsync(command.Id, cancellationToken).ConfigureAwait(false);
        if (modelo is null) return (Result.Failure(new DomainError(ModeloDeDocumentoDoCadastroErrorCodes.NaoEncontrado, "O modelo de documento informado não existe.")), []);
        if (modelo.Situacao == SituacaoDoModeloDeDocumento.Ativo) return (Result.Success(), []);
        Result resultado = modelo.Ativar(clock);
        if (resultado.IsFailure) return (resultado, []);
        ModeloDeDocumento? anterior = await repository.ObterAtivoDoTipoAsync(modelo.TipoDeDocumentoId, cancellationToken).ConfigureAwait(false);
        if (anterior is not null && anterior.Id != modelo.Id) anterior.Inativar();
        await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        return (Result.Success(), modelo.DequeueDomainEvents().Cast<object>());
    }

}
