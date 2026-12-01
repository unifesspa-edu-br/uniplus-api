namespace Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosDaInscricao;

using Domain.Entities;
using Domain.Interfaces;
using Domain.ProcessosSeletivos.Formularios;
using Domain.ValueObjects;

using Kernel.Results;

using Services;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;

public sealed class EncerrarPrazoDoPreenchimentoCommandHandler(
    IEncerramentoDoPrazoRepository encerramento, IInscricaoRepository inscricoes,
    IUnitOfWork unitOfWork, TimeProvider timeProvider, PrazoDoFormularioResolver prazos)
{
    public async Task Handle(EncerrarPrazoDoPreenchimentoCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ContextoDoEncerramento? contexto = await encerramento.ObterAsync(command.PreenchimentoId, cancellationToken).ConfigureAwait(false);
        if (contexto is null || contexto.PrazoEncerradoNoFim == command.Fim || command.Fim >= timeProvider.GetUtcNow())
            return;
        Result<IReadOnlyDictionary<CodigoDoFormulario, JanelaDeTempo>> vigentes = await prazos.PrazosAsync(contexto.ProcessoId, cancellationToken).ConfigureAwait(false);
        if (vigentes.IsFailure)
            throw new InvalidOperationException($"Não foi possível resolver os prazos do processo {contexto.ProcessoId}: {vigentes.Error}");
        if (!vigentes.Value!.Any(p => p.Key.Valor == contexto.FormularioCodigo && p.Value.Fim == command.Fim)
            || !await inscricoes.TentarAvancarRevisaoAsync(contexto.InscricaoId, contexto.Revisao, false, cancellationToken).ConfigureAwait(false))
            return;
        new DocumentosDoPreenchimento(command.PreenchimentoId, contexto.Documentos, contexto.Arquivos, contexto.Comprovante)
            .EncerrarPrazo(command.Fim);
        encerramento.MarcarEncerrado(command.PreenchimentoId, command.Fim);
        await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
    }
}
