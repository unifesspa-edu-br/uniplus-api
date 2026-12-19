namespace Unifesspa.UniPlus.Configuracao.Application.Commands.Modalidades;

using Unifesspa.UniPlus.Application.Abstractions.Persistence;
using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Traduz a violação do índice de nome de modalidade ativa na gravação.</summary>
internal static class UniqueConstraintViolation
{
    public static FieldError? RecusaDoIndiceViolado(Exception ex) =>
        ConstraintVioladaNaGravacao.NomeDaConstraintViolada(ex) == RestricoesDoBanco.ModalidadeNomeAtivos
            ? NomeRepetido() : null;

    public static FieldError NomeRepetido() => new("nome", NomeJaExisteErro());

    private static DomainError NomeJaExisteErro() =>
        new(ModalidadeErrorCodes.NomeJaExiste, "Já existe uma modalidade ativa com o nome informado.");
}
