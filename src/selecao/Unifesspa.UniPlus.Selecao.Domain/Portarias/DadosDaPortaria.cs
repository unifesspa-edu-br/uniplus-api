namespace Unifesspa.UniPlus.Selecao.Domain.Portarias;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>Número, data e análises informados no cadastro ou na alteração de uma portaria.</summary>
public sealed record DadosDaPortaria(string? Numero, DateOnly? Data, IReadOnlyList<Guid> Analises)
{
    /// <summary>Confere os três juntos e devolve o número na forma em que é gravado.</summary>
    internal Result<string> Conferir(DateOnly hoje)
    {
        Result<string> numero = PortariaDeDesignacao.NormalizarNumero(Numero);
        List<FieldError> erros = [];
        if (numero.IsFailure) erros.Add(new("numero", PortariaErrors.NumeroInvalido()));
        if (Data is null || Data > hoje) erros.Add(new("data", PortariaErrors.DataInvalida()));
        if (Analises.Count == 0 || Analises.Contains(Guid.Empty) || Analises.Distinct().Count() != Analises.Count)
        {
            erros.Add(new("analises", PortariaErrors.AnaliseInvalida()));
        }

        return erros.Count > 0 ? Result<string>.ValidationFailure(erros) : numero;
    }
}
