namespace Unifesspa.UniPlus.Configuracao.Application.Commands.OfertasCurso;

using Unifesspa.UniPlus.Application.Abstractions.Persistence;
using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// A recusa de um código de oferta que outra oferta viva já tem, e o reconhecimento da violação do índice único que a
/// corrida entre dois cadastros produz: o handler confere antes e o índice decide quando as duas conferências passam juntas.
/// </summary>
internal static class CodigoDaOfertaEmUso
{
    public static DomainError Recusa() => new(
        OfertaCursoErrorCodes.CodigoJaEmUso,
        "Já existe uma oferta de curso viva com este código.");

    /// <summary>A mesma recusa apontada no campo do pedido: o status continua o do conflito, e o <c>errors[]</c> traz o campo.</summary>
    public static FieldError NoCampo() => new("codigo", Recusa());

    /// <summary>
    /// A recusa do código em uso por outra oferta viva, que não a de <paramref name="excetoId"/>. O código que o formato recusa não é
    /// consultado: quem o recusa é a declaração.
    /// </summary>
    public static async Task<FieldError[]> ConsultarAsync(
        string? codigo, Guid? excetoId, IOfertaCursoRepository repository, CancellationToken cancellationToken)
    {
        Result<CodigoOfertaCurso> aceito = CodigoOfertaCurso.Criar(codigo);

        return aceito.IsSuccess && await repository.CodigoExisteEntreVivosAsync(aceito.Value!.Valor, excetoId, cancellationToken).ConfigureAwait(false)
            ? [NoCampo()]
            : [];
    }

    public static bool ViolaOIndice(Exception exception) =>
        ConstraintVioladaNaGravacao.NomeDaConstraintViolada(exception) == RestricoesDoBanco.OfertaDeCursoCodigoAtivos;
}
