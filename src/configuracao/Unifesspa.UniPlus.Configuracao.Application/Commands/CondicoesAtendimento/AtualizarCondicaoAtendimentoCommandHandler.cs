namespace Unifesspa.UniPlus.Configuracao.Application.Commands.CondicoesAtendimento;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Atualiza o cadastro e reúne as recusas de campo e dos valores aceitos, preservando a unicidade na gravação.</summary>
public static class AtualizarCondicaoAtendimentoCommandHandler
{
    public static async Task<Result> Handle(
        AtualizarCondicaoAtendimentoCommand command,
        ICondicaoAtendimentoRepository repository,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        Result<(CodigoCondicao Codigo, string Nome, string? Descricao)> campos =
            CondicaoAtendimentoEspecializado.ValidarCamposEditaveis(command.Codigo, command.Nome, command.Descricao);
        CondicaoAtendimentoEspecializado? condicao = await repository.ObterPorIdAsync(command.Id, cancellationToken).ConfigureAwait(false);
        if (condicao is null)
        {
            return RecusasDoCadastro.RegistroNaoEncontrado(campos.Errors, new DomainError(
                CondicaoAtendimentoErrorCodes.NaoEncontrada, "Condição de atendimento especializado não encontrada."));
        }

        return await AtualizarExistenteAsync(command, condicao, campos.Errors, repository, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result> AtualizarExistenteAsync(
        AtualizarCondicaoAtendimentoCommand command, CondicaoAtendimentoEspecializado condicao, IReadOnlyList<FieldError> campos,
        ICondicaoAtendimentoRepository repository, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        FieldError[] conflitos = await ConflitosDaCondicaoDeAtendimento.ConsultarAsync(command.Codigo, campos, condicao, repository, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<FieldError> recusas = RecusasDoCadastro.Juntar(campos,
            [.. condicao.RecusasDoCodigoReservado(command.Codigo), .. conflitos]);
        if (recusas.Count > 0)
        {
            return Result.ValidationFailure(recusas);
        }

        Result atualizar = condicao.Atualizar(command.Codigo, command.Nome, command.Descricao);
        return atualizar.IsFailure ? atualizar : await GravacaoDoCadastro.SalvarTraduzindoCorridaNoCampoAsync(
            unitOfWork, UniqueConstraintViolation.ConflitoDeUnicidade, cancellationToken).ConfigureAwait(false);
    }

}
