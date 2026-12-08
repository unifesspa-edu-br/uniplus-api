namespace Unifesspa.UniPlus.Configuracao.Application.Commands.TiposDeficiencia;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Atualiza o cadastro e reúne as recusas de campo e dos valores aceitos, preservando a unicidade na gravação.</summary>
public static class AtualizarTipoDeficienciaCommandHandler
{
    public static async Task<Result> Handle(
        AtualizarTipoDeficienciaCommand command,
        ITipoDeficienciaRepository repository,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        Result<(CodigoTipoDeficiencia Codigo, string Nome, string Descricao)> campos =
            TipoDeficiencia.ValidarCamposEditaveis(command.Codigo, command.Nome, command.Descricao);
        TipoDeficiencia? tipo = await repository.ObterPorIdAsync(command.Id, cancellationToken).ConfigureAwait(false);
        if (tipo is null)
        {
            return RecusasDoCadastro.RegistroNaoEncontrado(campos.Errors, new DomainError(
                TipoDeficienciaErrorCodes.NaoEncontrado, "Tipo de deficiência não encontrado."));
        }

        return await AtualizarExistenteAsync(command, tipo, campos.Errors, repository, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result> AtualizarExistenteAsync(
        AtualizarTipoDeficienciaCommand command, TipoDeficiencia tipo, IReadOnlyList<FieldError> campos,
        ITipoDeficienciaRepository repository, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        IReadOnlyList<FieldError> recusas = RecusasDoCadastro.Juntar(campos,
            await ConflitosDoTipoDeDeficiencia.ConsultarAsync(command.Codigo, command.Nome, campos, tipo, repository, cancellationToken).ConfigureAwait(false));
        if (recusas.Count > 0)
        {
            return Result.ValidationFailure(recusas);
        }

        Result atualizar = tipo.Atualizar(command.Codigo, command.Nome, command.Descricao, command.Permanente);
        return atualizar.IsFailure ? atualizar : await GravacaoDoCadastro.SalvarTraduzindoCorridaNoCampoAsync(
            unitOfWork, UniqueConstraintViolation.ConflitoDeUnicidade, cancellationToken).ConfigureAwait(false);
    }

}
