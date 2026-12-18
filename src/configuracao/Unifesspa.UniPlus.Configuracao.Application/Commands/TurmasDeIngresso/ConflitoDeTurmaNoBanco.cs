namespace Unifesspa.UniPlus.Configuracao.Application.Commands.TurmasDeIngresso;

using Unifesspa.UniPlus.Application.Abstractions.Persistence;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Kernel.Results;

internal static class ConflitoDeTurmaNoBanco
{
    public static FieldError? Recusa(Exception excecao) => ConstraintVioladaNaGravacao.NomeDaConstraintViolada(excecao) switch
    {
        "ux_turmas_de_ingresso_oferta_ano_numero" => new("numero", new DomainError(TurmaDeIngressoErrorCodes.NumeroJaEmUso, "Já existe turma com esse número no ano.")),
        "ux_turmas_de_ingresso_oferta_ano_periodo_nome" => new("nome", new DomainError(TurmaDeIngressoErrorCodes.NomeJaEmUso, "Já existe turma com esse nome no período.")),
        _ => null,
    };
}
