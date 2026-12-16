namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>A declaração de público exigida de cada etapa.</summary>
public static class CondicaoDoPublicoDaEtapa
{
    public static IEnumerable<FieldError> Recusas(PredicadoDnf? predicado, string campo) =>
        (predicado?.NasPosicoes ?? []).SelectMany(item => RecusasDaComparacao(item.Condicao, $"{campo}[{item.Clausula}][{item.Posicao}]"));

    private static IEnumerable<FieldError> RecusasDaComparacao(CondicaoDnf condicao, string campo)
    {
        if (condicao.Dado.Length > DadoDoCatalogo.CodigoMaxLength)
            yield return new FieldError(campo, new DomainError(PredicadoDnfErrorCodes.DadoDesconhecido, "O código do dado é longo demais."));
        if (!ValorDaCondicaoNoEnvelope.Representavel(condicao.Valor))
            yield return new FieldError(campo, new DomainError(PredicadoDnfErrorCodes.ValorIncompativelComTipo,
                "O valor deve ser um inteiro, texto, booleano ou lista de textos."));
    }

    public static DomainError Impossivel() => new(EtapaProcessoErrorCodes.CondicaoDoPublicoImpossivel,
        "A condição de público da etapa não alcança nenhuma modalidade oferecida pelo processo.");

    public static DomainError Obrigatoria() => new(
        EtapaProcessoErrorCodes.CondicaoDoPublicoObrigatoria,
        "A etapa precisa declarar a condição de público.");
}
