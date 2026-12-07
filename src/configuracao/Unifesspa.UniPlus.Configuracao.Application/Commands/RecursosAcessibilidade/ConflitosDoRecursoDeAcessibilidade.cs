namespace Unifesspa.UniPlus.Configuracao.Application.Commands.RecursosAcessibilidade;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;

internal static class ConflitosDoRecursoDeAcessibilidade
{
    public static Task<FieldError[]> ConsultarAsync(
        string? codigo, string? nome, IReadOnlyList<FieldError> campos, RecursoAcessibilidade? atual,
        IRecursoAcessibilidadeRepository repository, CancellationToken cancellationToken) =>
        RecusasDoCadastro.RepetidosAsync(campos,
            new(new("codigo", UniqueConstraintViolation.CodigoJaExisteErro()), codigo, atual?.Codigo.Valor,
                valor => repository.CodigoExisteEntreVivosAsync(valor, atual?.Id, cancellationToken)),
            new(new("nome", UniqueConstraintViolation.NomeJaExisteErro()), NormalizacaoDoCampoTextual.Aparar(nome), atual?.Nome,
                valor => repository.NomeExisteEntreVivosAsync(valor, atual?.Id, cancellationToken)));
}
