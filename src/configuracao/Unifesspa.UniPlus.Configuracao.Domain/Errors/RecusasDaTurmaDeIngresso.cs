namespace Unifesspa.UniPlus.Configuracao.Domain.Errors;

using Unifesspa.UniPlus.Kernel.Results;

public static class RecusasDaTurmaDeIngresso
{
    public static FieldError NumeroEmUsoNoAno() => new("numero", new DomainError(
        TurmaDeIngressoErrorCodes.NumeroJaEmUsoNoAno,
        "Já existe uma turma com este número nesta oferta, no mesmo ano de ingresso."));

    public static FieldError NomeEmUsoNoPeriodo() => new("nome", new DomainError(
        TurmaDeIngressoErrorCodes.NomeJaEmUsoNoPeriodo,
        "Já existe uma turma com este nome nesta oferta, no mesmo ano e período de ingresso."));
}
