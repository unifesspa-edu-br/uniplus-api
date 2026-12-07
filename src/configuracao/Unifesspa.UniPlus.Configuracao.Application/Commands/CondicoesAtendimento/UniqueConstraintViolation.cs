namespace Unifesspa.UniPlus.Configuracao.Application.Commands.CondicoesAtendimento;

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
            RestricoesDoBanco.CondicaoDeAtendimentoCodigoAtivos => CodigoJaExisteErro(),
            _ => null,
        };

    public static DomainError CodigoJaExisteErro() =>
        new(CondicaoAtendimentoErrorCodes.CodigoJaExiste,
            "Já existe uma condição de atendimento especializado viva com o código informado.");
}
