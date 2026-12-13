namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Declaração opcional da distribuição de cadastros entre os avaliadores.</summary>
public sealed record DistribuicaoDosCadastrosDaBanca
{
    private DistribuicaoDosCadastrosDaBanca(int? limite, FormaDeAtribuicaoAosAvaliadores? forma) =>
        (LimiteDeCadastrosPorAvaliador, FormaDeAtribuicaoAosAvaliadores) = (limite, forma);

    public int? LimiteDeCadastrosPorAvaliador { get; }

    public FormaDeAtribuicaoAosAvaliadores? FormaDeAtribuicaoAosAvaliadores { get; }

    /// <summary>Confere as declarações independentes e reúne as recusas na ordem dos campos.</summary>
    public static Result<DistribuicaoDosCadastrosDaBanca> Criar(decimal? limite, string? forma)
    {
        List<FieldError> erros = [];
        ConferirLimite(limite, erros);
        FormaDeAtribuicaoAosAvaliadores? conhecida = ConferirForma(forma, erros);
        return erros.Count > 0
            ? Result<DistribuicaoDosCadastrosDaBanca>.ValidationFailure(erros)
            : Result<DistribuicaoDosCadastrosDaBanca>.Success(new(limite.HasValue ? (int)limite.Value : null, conhecida));
    }

    private static void ConferirLimite(decimal? limite, List<FieldError> erros)
    {
        if (limite is <= 0 or > int.MaxValue || (limite.HasValue && decimal.Truncate(limite.Value) != limite.Value))
        {
            erros.Add(new("limiteDeCadastrosPorAvaliador", new DomainError(BancaErrorCodes.LimiteDeCadastrosInvalido, "Informe um número de cadastros por avaliador maior que zero.")));
        }
    }

    private static FormaDeAtribuicaoAosAvaliadores? ConferirForma(string? forma, List<FieldError> erros)
    {
        if (forma is null)
        {
            return null;
        }

        if (CatalogoDe<FormaDeAtribuicaoAosAvaliadores>.TentarObter(forma, out FormaDeAtribuicaoAosAvaliadores valor))
        {
            return valor;
        }

        erros.Add(new("formaDeAtribuicaoAosAvaliadores", new DomainError(BancaErrorCodes.FormaDeAtribuicaoInvalida, "Informe uma forma de atribuição conhecida.")));
        return null;
    }
}
