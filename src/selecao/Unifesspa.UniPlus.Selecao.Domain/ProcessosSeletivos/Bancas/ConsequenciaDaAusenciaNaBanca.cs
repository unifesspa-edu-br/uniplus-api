namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>A consequência da ausência que muda o resultado pertence às bancas que avaliam o mérito; as demais admitem a consequência sem efeito no resultado.</summary>
public static class ConsequenciaDaAusenciaNaBanca
{
    public static Result<ConsequenciaDoDescumprimento?> Ler(string? codigo, string campo)
    {
        if (codigo is null)
        {
            return Result<ConsequenciaDoDescumprimento?>.Success(null);
        }

        return CatalogoDe<ConsequenciaDoDescumprimento>.TentarObter(codigo, out ConsequenciaDoDescumprimento valor)
            ? Result<ConsequenciaDoDescumprimento?>.Success(valor)
            : Result<ConsequenciaDoDescumprimento?>.ValidationFailure([new(campo, new DomainError(
                BancaErrorCodes.ConsequenciaDaAusenciaInvalida, "A consequência da ausência não é uma opção conhecida."))]);
    }

    public static IReadOnlyList<FieldError> Violacoes(
        IEnumerable<(TipoDeBancaCopiado Tipo, ConsequenciaDoDescumprimento? Consequencia)> bancas, string lista) =>
        [.. bancas.SelectMany((banca, posicao) => Violacao(banca.Tipo, banca.Consequencia, $"{lista}[{posicao}].consequenciaDaAusencia"))];

    public static IReadOnlyList<FieldError> Violacao(TipoDeBancaCopiado tipo, ConsequenciaDoDescumprimento? consequencia, string campo)
    {
        ArgumentNullException.ThrowIfNull(tipo);
        return consequencia is { } valor && valor.MudaOResultado() && !tipo.AvaliaOMerito
            ? [new FieldError(campo, new DomainError(BancaErrorCodes.ConsequenciaDaAusenciaSoEmBancaQueAvaliaOMerito,
                $"A banca não avalia o mérito, e a consequência declarada para a ausência muda o resultado. Nessa banca, declare «{ConsequenciaDoDescumprimento.SemEfeitoNoResultado.Rotulo()}» ou retire a consequência."))]
            : [];
    }
}
