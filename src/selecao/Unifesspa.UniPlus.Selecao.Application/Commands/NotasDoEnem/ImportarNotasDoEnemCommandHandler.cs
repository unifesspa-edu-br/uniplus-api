namespace Unifesspa.UniPlus.Selecao.Application.Commands.NotasDoEnem;

using Domain.Enums;
using Domain.Interfaces;

using DTOs.NotasDoEnem;

using Kernel.Results;

using Services.NotasDoEnem;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;

/// <summary>Prepara o retorno do INEP antes do bloqueio e confirma o lote na mesma transação.</summary>
public static class ImportarNotasDoEnemCommandHandler
{
    public static async Task<Result<ImportacaoDeNotasDto>> Handle(ImportarNotasDoEnemCommand command,
        PreparacaoDaImportacaoDeNotas preparacao, RecebimentoDoRetornoDoInep importacao,
        IProcessoSeletivoRepository processos, IUnitOfWork unitOfWork, RegistroDoRecebimentoDoRetorno registro, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(preparacao);
        ArgumentNullException.ThrowIfNull(importacao);
        ArgumentNullException.ThrowIfNull(processos);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(registro);
        Result<ImportacaoDeNotasPreparada> preparada = await preparacao.PrepararAsync(command, cancellationToken).ConfigureAwait(false);
        return preparada.IsFailure ? Result<ImportacaoDeNotasDto>.ValidationFailure(preparada.Errors)
            : await ConcluirEConfirmarAsync(command, preparada.Value!, importacao, processos, unitOfWork, registro, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result<ImportacaoDeNotasDto>> ConcluirEConfirmarAsync(ImportarNotasDoEnemCommand command,
        ImportacaoDeNotasPreparada preparada, RecebimentoDoRetornoDoInep importacao, IProcessoSeletivoRepository processos,
        IUnitOfWork unitOfWork, RegistroDoRecebimentoDoRetorno registro, CancellationToken cancellationToken)
    {
        // Publicações e importações do processo leem a versão divulgada e o instante após o bloqueio.
        await processos.TravarAsync(command.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        Result<DesfechoDoRecebimento> resultado = await importacao.ConcluirAsync(command, preparada, cancellationToken).ConfigureAwait(false);
        if (resultado.IsFailure)
        {
            return Result<ImportacaoDeNotasDto>.ValidationFailure(resultado.Errors);
        }
        if (resultado.Value!.Efeito is EfeitoDoRecebimentoDoRetorno.RegistrarSoORecebimento or EfeitoDoRecebimentoDoRetorno.RegistrarLoteERecebimento)
        {
            await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        }
        return registro.Responder(resultado.Value!);
    }
}
