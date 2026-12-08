namespace Unifesspa.UniPlus.Regras.Formularios;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>
/// A conversão de uma derivação do formulário portável. Todas as regras são lidas, e o código do dado é conferido
/// mesmo quando uma regra é recusada; a derivação só é criada sem nenhuma recusa, porque a criação depende das regras
/// e do código do dado lidos.
/// </summary>
internal static class ConversaoDaDerivacaoPortavel
{
    internal static Result<DerivacaoDoDado> Derivacao(DerivacaoPortavel derivacao)
    {
        RecusasDoElemento recusas = new();
        List<RegraDerivacao> regras = recusas.Lista(derivacao.Regras, "regras", regra => Regra(derivacao.Booleano, regra!));
        string? violacao = DerivacaoDoDado.Violacao(derivacao.DadoCodigo);
        recusas.Recusar(ConversaoDoPortavel.Estrutura(violacao), "dadoCodigo");
        if (recusas.Recusas.Count > 0 && violacao is null)
        {
            recusas.Recusar(Autorreferencia(derivacao));
        }

        return recusas.ConferidoPor(() => DerivacaoDasRegras(derivacao, regras));
    }

    private static DomainError? Autorreferencia(DerivacaoPortavel derivacao)
    {
        IEnumerable<string> citados = (derivacao.Regras ?? [])
            .SelectMany(static regra => EntradaDeRegras.LerPredicado(regra.Quando).ParaAConferencia?.DadosCitados ?? []);
        Result<DerivacaoDoDado>? recusa = DerivacaoDoDado.RecusaDeAutorreferencia(derivacao.DadoCodigo.Trim(), citados);
        return recusa is null ? null : new DomainError(FormularioPortavelErrorCodes.DerivacaoInvalida, recusa.Error!.Message);
    }

    private static Result<RegraDerivacao> Regra(bool booleano, RegraDerivacaoPortavel regra)
    {
        RecusasDoElemento recusas = new();
        PredicadoDnf? quando = recusas.Parte(RegrasDoPortavel.Predicado(regra.Quando), "quando");

        return recusas.ConferidoPor(() => ComContribuicao(booleano, quando!, regra.Contribui));
    }

    private static Result<RegraDerivacao> ComContribuicao(bool booleano, PredicadoDnf quando, string? contribui)
    {
        RecusasDoElemento recusas = new();
        RegraDerivacao? regra = recusas.Parte(
            booleano ? Result<RegraDerivacao>.Success(RegraDerivacao.CriarBooleana(quando)) : RegraDerivacao.Criar(quando, contribui ?? string.Empty),
            "contribui");

        return recusas.Montado(() => regra!);
    }

    /// <summary>
    /// As dependências são as que as regras citam, e o domínio do categórico é o que elas contribuem: o
    /// avaliador não usa mais que isso do derivado.
    /// </summary>
    private static Result<DerivacaoDoDado> DerivacaoDasRegras(DerivacaoPortavel derivacao, List<RegraDerivacao> regras)
    {
        string[] dependencias = [.. regras.SelectMany(static r => r.DadosCitados).Distinct(StringComparer.Ordinal)];
        Result<DerivacaoDoDado> lida = derivacao.Booleano
            ? DerivacaoDoDado.CriarBooleana(derivacao.DadoCodigo, regras, dependencias)
            : DerivacaoDoDado.Criar(
                derivacao.DadoCodigo, regras, dependencias, [.. regras.Select(static r => r.Contribui!).Distinct(StringComparer.Ordinal)]);
        return lida.IsSuccess
            ? lida
            : Result<DerivacaoDoDado>.Failure(new DomainError(FormularioPortavelErrorCodes.DerivacaoInvalida, lida.Error!.Message));
    }
}
