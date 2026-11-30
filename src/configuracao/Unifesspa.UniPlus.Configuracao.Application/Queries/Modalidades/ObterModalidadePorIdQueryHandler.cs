namespace Unifesspa.UniPlus.Configuracao.Application.Queries.Modalidades;

using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Application.Mappings;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Leituras;

public static class ObterModalidadePorIdQueryHandler
{
    public static async Task<Result<ModalidadeDto>> Handle(
        ObterModalidadePorIdQuery query,
        IModalidadeRepository repository,
        IDadoCandidatoRepository dados,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(dados);

        Modalidade? modalidade = await repository
            .ObterPorIdParaLeituraAsync(query.Id, cancellationToken)
            .ConfigureAwait(false);

        return modalidade is null
            ? Result<ModalidadeDto>.Failure(new DomainError(ModalidadeErrorCodes.NaoEncontrada, "Modalidade não encontrada."))
            : await LerComQuantidadesAsync(modalidade, dados, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result<ModalidadeDto>> LerComQuantidadesAsync(
        Modalidade modalidade, IDadoCandidatoRepository dados, CancellationToken cancellationToken)
    {
        QuantidadesDosDadosCitados quantidades = await QuantidadesDoCatalogo
            .LerAsync(dados, modalidade.RegraDeAplicabilidade.DadosCitados, cancellationToken).ConfigureAwait(false);
        return Result<ModalidadeDto>.Success(modalidade.ToDto(quantidades));
    }
}
