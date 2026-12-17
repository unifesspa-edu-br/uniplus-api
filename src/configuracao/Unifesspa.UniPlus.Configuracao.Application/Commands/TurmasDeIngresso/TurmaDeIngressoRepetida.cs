namespace Unifesspa.UniPlus.Configuracao.Application.Commands.TurmasDeIngresso;

using Unifesspa.UniPlus.Application.Abstractions.Persistence;
using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Reconhece a violação dos índices únicos de número e de nome da turma. A trava da oferta faz as gravações passarem uma de
/// cada vez, então o índice só decide uma gravação que não passou pela trava; mesmo assim a recusa é a do conflito, nunca 500.
/// </summary>
internal static class TurmaDeIngressoRepetida
{
    /// <summary>A recusa que corresponde ao índice violado, ou nulo quando a exceção é de outra causa e deve propagar.</summary>
    public static FieldError? Recusa(Exception exception) =>
        ConstraintVioladaNaGravacao.NomeDaConstraintViolada(exception) switch
        {
            RestricoesDoBanco.TurmaDeIngressoNumeroNoAno => RecusasDaTurmaDeIngresso.NumeroEmUsoNoAno(),
            RestricoesDoBanco.TurmaDeIngressoNomeNoPeriodo => RecusasDaTurmaDeIngresso.NomeEmUsoNoPeriodo(),
            _ => null,
        };
}
