namespace Unifesspa.UniPlus.Configuracao.Application.Commands.CategoriasDocumento;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Contracts;

/// <summary>Recusa a exclusão de categoria de documento citada por processo seletivo não excluído (ADR-0061, emenda de 2026-12-04).</summary>
public static class RemoverCategoriaDocumentoCommandHandler
{
    private const int LimiteDeProcessos = 5;

    public static async Task<Result> Handle(
        RemoverCategoriaDocumentoCommand command, ICategoriaDocumentoRepository repository,
        IProcessosQueCitamCadastroReader reader, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(reader);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        CategoriaDocumento? categoria = await repository.ObterPorIdAsync(command.Id, cancellationToken).ConfigureAwait(false);
        return categoria is null
            ? Result.Failure(new DomainError(CategoriaDocumentoErrorCodes.NaoEncontrada, "Categoria de documento não encontrada."))
            : await RemoverSeNaoCitadaAsync(categoria, repository, reader, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result> RemoverSeNaoCitadaAsync(
        CategoriaDocumento categoria, ICategoriaDocumentoRepository repository, IProcessosQueCitamCadastroReader reader,
        IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        ProcessosQueCitamCadastro processos = await reader.ListarAsync(CadastroCitadoPorProcesso.CategoriaDeDocumento, categoria.Id, LimiteDeProcessos, cancellationToken).ConfigureAwait(false);
        if (processos.Total > 0)
        {
            return Result.Failure(new DomainError(CategoriaDocumentoErrorCodes.RemocaoBloqueadaPorProcessoSeletivo, MensagemDeRecusa(categoria, processos)));
        }

        repository.Remover(categoria);
        await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }

    private static string MensagemDeRecusa(CategoriaDocumento categoria, ProcessosQueCitamCadastro processos) =>
        $"A categoria de documento {categoria.Codigo.Valor} não pode ser excluída porque é citada por {processos.Relacao()}.";
}
