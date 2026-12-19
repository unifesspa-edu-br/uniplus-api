namespace Unifesspa.UniPlus.Configuracao.Application.Commands.Modalidades;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Confere e grava a alteração da modalidade.</summary>
public static class AtualizarModalidadeCommandHandler
{
    public static async Task<Result> Handle(
        AtualizarModalidadeCommand command, IModalidadeRepository repository,
        IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(unitOfWork);

        Modalidade? modalidade = await repository.ObterPorIdAsync(command.Id, cancellationToken).ConfigureAwait(false);
        DeclaracaoDaModalidade declaracao = new(command.Nome, command.Descricao, command.BaseLegal);
        Result conferencia = await ConferirPedidoAsync(command, declaracao, modalidade, repository, cancellationToken).ConfigureAwait(false);
        if (conferencia.IsFailure || modalidade is null)
        {
            return conferencia;
        }

        Result atualizada = modalidade.Atualizar(declaracao);
        return atualizada.IsFailure ? atualizada : await GravacaoDoCadastro.SalvarTraduzindoCorridaNoCampoAsync(unitOfWork, UniqueConstraintViolation.RecusaDoIndiceViolado, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result> ConferirPedidoAsync(
        AtualizarModalidadeCommand command, DeclaracaoDaModalidade declaracao, Modalidade? modalidade,
        IModalidadeRepository repository, CancellationToken cancellationToken)
    {
        List<FieldError> recusas = RecusasDoPedido(command, declaracao);
        if (modalidade is null)
        {
            return RecusasDoCadastro.RegistroNaoEncontrado(recusas, new DomainError(
                ModalidadeErrorCodes.NaoEncontrada, "Modalidade de concorrência não encontrada."));
        }

        recusas.AddRange(await RecusasDoCadastro.RepetidosAsync(recusas,
            new ValorUnico(UniqueConstraintViolation.NomeRepetido(), NormalizacaoDoCampoTextual.Aparar(command.Nome), modalidade.Nome,
                nome => repository.NomeExisteEntreVivosAsync(nome, modalidade.Id, cancellationToken))).ConfigureAwait(false));

        return recusas.Count > 0 ? Result.ValidationFailure(recusas) : Result.Success();
    }

    private static List<FieldError> RecusasDoPedido(AtualizarModalidadeCommand command, DeclaracaoDaModalidade declaracao)
    {
        List<FieldError> recusas = [.. ValidacaoDosCamposDaModalidade.ValidarCampos(declaracao).Errors];
        if (command.OutrosCampos is { Count: > 0 })
        {
            recusas.Add(new FieldError(null, new DomainError(
                ModalidadeErrorCodes.EstruturaProtegidaNaoEditavel,
                "O pedido traz campo além de nome, descrição e base legal. Só esses três campos mudam pelo cadastro; natureza, composição das vagas, remanejamento, regra de aplicabilidade e ação no indeferimento são entregues pelo sistema.")));
        }

        return recusas;
    }

}
