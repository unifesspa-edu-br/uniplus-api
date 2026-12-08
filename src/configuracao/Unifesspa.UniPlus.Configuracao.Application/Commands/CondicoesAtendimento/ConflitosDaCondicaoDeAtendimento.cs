namespace Unifesspa.UniPlus.Configuracao.Application.Commands.CondicoesAtendimento;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;

internal static class ConflitosDaCondicaoDeAtendimento
{
    public static Task<FieldError[]> ConsultarAsync(
        string? codigo, IReadOnlyList<FieldError> campos, CondicaoAtendimentoEspecializado? atual,
        ICondicaoAtendimentoRepository repository, CancellationToken cancellationToken) =>
        RecusasDoCadastro.RepetidosAsync(campos,
            new ValorUnico(UniqueConstraintViolation.CodigoRepetido(), codigo, atual?.Codigo.Valor,
                valor => repository.CodigoExisteEntreVivosAsync(valor, atual?.Id, cancellationToken)));
}
