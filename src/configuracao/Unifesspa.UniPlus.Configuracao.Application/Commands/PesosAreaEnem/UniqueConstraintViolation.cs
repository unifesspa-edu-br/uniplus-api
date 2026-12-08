namespace Unifesspa.UniPlus.Configuracao.Application.Commands.PesosAreaEnem;

using Unifesspa.UniPlus.Application.Abstractions.Persistence;
using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Traduz a violação de unicidade do par de resolução e grupo.</summary>
internal static class UniqueConstraintViolation
{
    public static FieldError? ConflitoDeUnicidade(Exception excecao) =>
        ConstraintVioladaNaGravacao.NomeDaConstraintViolada(excecao) == RestricoesDoBanco.PesoPorAreaDoEnemResolucaoGrupoAtivos
            ? new FieldError("resolucao", ParJaExisteErro()) : null;

    public static DomainError ParJaExisteErro() =>
        new(PesoAreaEnemErrorCodes.ParJaExiste,
            "Já existe uma linha de pesos viva para a resolução e o grupo informados.");
}
