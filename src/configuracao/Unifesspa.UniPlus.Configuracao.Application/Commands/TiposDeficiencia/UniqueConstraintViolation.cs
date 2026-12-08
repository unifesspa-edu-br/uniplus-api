namespace Unifesspa.UniPlus.Configuracao.Application.Commands.TiposDeficiencia;

using Unifesspa.UniPlus.Application.Abstractions.Persistence;
using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Traduz as violações de unicidade conhecidas do cadastro.</summary>
internal static class UniqueConstraintViolation
{
    public static FieldError? ConflitoDeUnicidade(Exception excecao) =>
        ConstraintVioladaNaGravacao.NomeDaConstraintViolada(excecao) switch
        {
            RestricoesDoBanco.TipoDeDeficienciaCodigoAtivos => CodigoRepetido(),
            RestricoesDoBanco.TipoDeDeficienciaNomeAtivos => NomeRepetido(),
            _ => null,
        };

    public static FieldError CodigoRepetido() => new("codigo", CodigoJaExisteErro());

    public static DomainError CodigoJaExisteErro() =>
        new(TipoDeficienciaErrorCodes.CodigoJaExiste,
            "Já existe um tipo de deficiência vivo com o código informado.");

    public static FieldError NomeRepetido() => new("nome", NomeJaExisteErro());

    public static DomainError NomeJaExisteErro() =>
        new(TipoDeficienciaErrorCodes.NomeJaExiste,
            "Já existe um tipo de deficiência vivo com o nome informado.");
}
