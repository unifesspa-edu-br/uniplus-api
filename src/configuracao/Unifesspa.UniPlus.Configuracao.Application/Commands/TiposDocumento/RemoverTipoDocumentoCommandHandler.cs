namespace Unifesspa.UniPlus.Configuracao.Application.Commands.TiposDocumento;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Contracts;

/// <summary>Recusa a exclusão de tipo de documento citado por processo seletivo não excluído.</summary>
public static class RemoverTipoDocumentoCommandHandler
{
    private const int LimiteDeProcessos = 5;

    public static async Task<Result> Handle(
        RemoverTipoDocumentoCommand command, ITipoDocumentoRepository repository,
        IProcessosQueCitamCadastroReader reader, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(reader);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        TipoDocumento? tipo = await repository.ObterPorIdAsync(command.Id, cancellationToken).ConfigureAwait(false);
        return tipo is null
            ? Result.Failure(new DomainError(TipoDocumentoErrorCodes.NaoEncontrado, "Tipo de documento não encontrado."))
            : await RemoverSeNaoCitadoAsync(tipo, repository, reader, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result> RemoverSeNaoCitadoAsync(
        TipoDocumento tipo, ITipoDocumentoRepository repository, IProcessosQueCitamCadastroReader reader,
        IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        ProcessosQueCitamCadastro processos = await reader.ListarAsync(CadastroCitadoPorProcesso.TipoDeDocumento, tipo.Id, LimiteDeProcessos, cancellationToken).ConfigureAwait(false);
        if (processos.Total > 0)
        {
            return Result.Failure(new DomainError(TipoDocumentoErrorCodes.RemocaoBloqueadaPorProcessoSeletivo, MensagemDeRecusa(tipo, processos)));
        }

        repository.Remover(tipo);
        await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }

    private static string MensagemDeRecusa(TipoDocumento tipo, ProcessosQueCitamCadastro processos) =>
        $"O tipo de documento {tipo.Codigo} não pode ser excluído porque é citado por {processos.Relacao()}.";
}
