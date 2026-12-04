namespace Unifesspa.UniPlus.Configuracao.Application.Commands.CondicoesAtendimento;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Contracts;

/// <summary>Recusa a exclusão da condição reservada ou citada por processo seletivo.</summary>
public static class RemoverCondicaoAtendimentoCommandHandler
{
    private const int LimiteDeProcessos = 5;

    public static async Task<Result> Handle(
        RemoverCondicaoAtendimentoCommand command, ICondicaoAtendimentoRepository repository,
        IProcessosQueCitamCadastroReader reader, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(reader);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        CondicaoAtendimentoEspecializado? condicao = await repository.ObterPorIdAsync(command.Id, cancellationToken).ConfigureAwait(false);
        return condicao is null
            ? Result.Failure(new DomainError(CondicaoAtendimentoErrorCodes.NaoEncontrada, "Condição de atendimento especializado não encontrada."))
            : await RemoverSePermitidoAsync(condicao, repository, reader, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result> RemoverSePermitidoAsync(
        CondicaoAtendimentoEspecializado condicao, ICondicaoAtendimentoRepository repository,
        IProcessosQueCitamCadastroReader reader, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        List<FieldError> recusas = [];
        if (condicao.Codigo.EhProtegido)
            recusas.Add(new FieldError(null, new DomainError(CondicaoAtendimentoErrorCodes.RemocaoBloqueadaCodigoProtegido,
                $"A condição reservada '{CodigoCondicao.Pcd}' não pode ser removida.")));
        await AcrescentarCitacoesAsync(condicao, reader, recusas, cancellationToken).ConfigureAwait(false);
        if (recusas.Count > 0) return Result.ValidationFailure(recusas);
        repository.Remover(condicao);
        await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }

    private static async Task AcrescentarCitacoesAsync(CondicaoAtendimentoEspecializado condicao,
        IProcessosQueCitamCadastroReader reader, List<FieldError> recusas, CancellationToken cancellationToken)
    {
        ProcessosQueCitamCadastro processos = await reader.ListarAsync(
            CadastroCitadoPorProcesso.CondicaoDeAtendimento, condicao.Id, LimiteDeProcessos, cancellationToken).ConfigureAwait(false);
        if (processos.Total > 0)
            recusas.Add(new FieldError(null, new DomainError(CondicaoAtendimentoErrorCodes.RemocaoBloqueadaPorProcessoSeletivo,
                $"A condição de atendimento {condicao.Codigo.Valor} não pode ser excluída porque é citada por {processos.Relacao()}.")));
    }
}
