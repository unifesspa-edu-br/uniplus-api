namespace Unifesspa.UniPlus.Configuracao.Application.Commands.RecursosAcessibilidade;

using Unifesspa.UniPlus.Application.Abstractions.Persistence;
using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Traduz as violações de unicidade conhecidas do cadastro.</summary>
internal static class UniqueConstraintViolation
{
    public static DomainError? ConflitoDeUnicidade(Exception excecao) =>
        ConstraintVioladaNaGravacao.NomeDaConstraintViolada(excecao) switch
        {
            RestricoesDoBanco.RecursoDeAcessibilidadeCodigoAtivos => CodigoJaExisteErro(),
            RestricoesDoBanco.RecursoDeAcessibilidadeNomeAtivos => NomeJaExisteErro(),
            _ => null,
        };

    public static DomainError CodigoJaExisteErro() =>
        new(RecursoAcessibilidadeErrorCodes.CodigoJaExiste,
            "Já existe um recurso de acessibilidade vivo com o código informado.");

    public static DomainError NomeJaExisteErro() =>
        new(RecursoAcessibilidadeErrorCodes.NomeJaExiste,
            "Já existe um recurso de acessibilidade vivo com o nome informado.");

}
