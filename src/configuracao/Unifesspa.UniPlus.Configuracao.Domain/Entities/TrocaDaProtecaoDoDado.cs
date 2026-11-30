namespace Unifesspa.UniPlus.Configuracao.Domain.Entities;

using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.Services;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;

using static Unifesspa.UniPlus.Configuracao.Domain.Entities.ConferenciaDaDefinicaoDoDado;

/// <summary>
/// A troca da proteção de dados do dado e o que a decisão da proteção de dados faz com ela: a
/// recomendação de ajuste, que respeita o mínimo do domínio, e o aceite da recomendação. O dado só
/// muda por <see cref="DadoCandidato.AplicarProtecao"/>, e volta ao que era quando há recusa.
/// </summary>
internal static class TrocaDaProtecaoDoDado
{
    /// <summary>
    /// Troca a proteção do dado conferindo o que ele próprio exige — o mínimo do domínio e a coerência da
    /// hipótese com a classificação — e o que depende dele: só a recusa que a troca causa conta (ADR-0125).
    /// O dado não muda quando há recusa. Quem chama decide o que a troca faz com a aprovação.
    /// </summary>
    internal static Result Trocar(
        DadoCandidato dado,
        CodigoInformado<ClassificacaoDeProtecao> classificacao,
        string finalidade,
        CodigoInformado<HipoteseLegalTratamento> hipotese,
        CatalogoDeDados catalogo)
    {
        Result<ProtecaoDeDados> protecao = ValidarProtecao(dado.Dominio, classificacao, finalidade, hipotese);
        if (protecao.IsFailure)
        {
            return Result.ValidationFailure(protecao.Errors);
        }

        ProtecaoDeDados anterior = dado.Protecao;
        List<FieldError> novas = ConferenciaDasDependenciasDoDado.NovasRecusas(dado, catalogo, () => dado.AplicarProtecao(protecao.Value));
        dado.AplicarProtecao(novas.Count == 0 ? protecao.Value : anterior);
        return novas.Count == 0 ? Result.Success() : Result.ValidationFailure(novas);
    }

    internal static Result Recomendar(
        DadoCandidato dado, ClassificacaoDeProtecao? recomendada, string? justificativa, string ator, DateTimeOffset em)
    {
        Result recusa = AprovacaoDaProtecao.ConferirRecomendacao(recomendada, dado.ClassificacaoProtecao, dado.HipoteseLegal);
        if (recusa.IsFailure)
        {
            return recusa;
        }

        Result<ProtecaoDeDados> noMinimoDoDominio = ValidarProtecao(
            dado.Dominio, recomendada, dado.FinalidadeTratamento, dado.HipoteseLegal);
        if (noMinimoDoDominio.Errors.FirstOrDefault(static e => e.Field == "classificacaoProtecao") is { } abaixo)
        {
            return Result.ValidationFailure([abaixo with { Field = "classificacaoRecomendada" }]);
        }

        return dado.Aprovacao.RecomendarAjuste(recomendada, justificativa, ator, em);
    }

    internal static Result Aceitar(DadoCandidato dado, string ator, DateTimeOffset em, CatalogoDeDados catalogo)
    {
        Result<ClassificacaoDeProtecao> recomendada = dado.Aprovacao.RecomendacaoAAceitar();
        if (recomendada.IsFailure)
        {
            return Result.Failure(recomendada.Error!);
        }

        Result troca = Trocar(dado, recomendada.Value, dado.FinalidadeTratamento, dado.HipoteseLegal, catalogo);
        if (troca.IsFailure)
        {
            return troca;
        }

        return dado.Aprovacao.AceitarRecomendacao(recomendada.Value, ator, em);
    }
}
