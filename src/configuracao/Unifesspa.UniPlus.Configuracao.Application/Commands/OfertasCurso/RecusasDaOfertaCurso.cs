namespace Unifesspa.UniPlus.Configuracao.Application.Commands.OfertasCurso;

using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Kernel.Results;

internal static class RecusasDaOfertaCurso
{
    public static DomainError NaoEncontrada() => new(OfertaCursoErrorCodes.NaoEncontrada, "Oferta de curso não encontrada.");
}
