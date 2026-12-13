namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>A regra de divisão de votos que a etapa declara: opcional, e o código desconhecido é recusado com o valor e a etapa citados.</summary>
public static class RegraDeDivisaoDeVotosDaEtapa
{
    public const string Campo = "regraDeDivisaoDeVotos";

    private const int LimiteDaCitacao = 60;

    /// <param name="codigo">O código como foi escrito; ausente é a etapa sem a declaração.</param>
    /// <param name="etapa">Como a mensagem cita a etapa.</param>
    public static Result<RegraDeDivisaoDeVotos?> Ler(string? codigo, string etapa)
    {
        if (codigo is null)
        {
            return Result<RegraDeDivisaoDeVotos?>.Success(null);
        }

        return CatalogoDe<RegraDeDivisaoDeVotos>.TentarObter(codigo, out RegraDeDivisaoDeVotos valor)
            ? Result<RegraDeDivisaoDeVotos?>.Success(valor)
            : Result<RegraDeDivisaoDeVotos?>.ValidationFailure([new(Campo, new DomainError(
                ProcessoSeletivoErrorCodes.RegraDeDivisaoDeVotosInvalida,
                $"A regra de divisão de votos \"{Resumida(codigo)}\" informada na etapa \"{etapa}\" não é aceita. Escolha a regra \"Resultado favorável à pessoa candidata\" ou retire a declaração."))]);
    }

    internal static string Resumida(string valor) =>
        valor.Length <= LimiteDaCitacao ? valor : string.Concat(valor.AsSpan(0, LimiteDaCitacao - 1), "…");
}
