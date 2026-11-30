namespace Unifesspa.UniPlus.Configuracao.Domain.Entities;

using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;

using static Unifesspa.UniPlus.Configuracao.Domain.Entities.ConferenciaDaDefinicaoDoDado;

/// <summary>
/// No dado de sistema só a proteção de dados muda pela tela: a definição que o sistema calcula ou lê é
/// travada, e a alteração que a toca é recusada inteira. Os eixos não informados são ignorados; os
/// informados precisam ser os que o dado já tem.
/// </summary>
internal static class RedefinicaoDoDadoDeSistema
{
    internal static readonly DomainError RecusaDaDefinicao = new(
        DadoCandidatoErrorCodes.DefinicaoDoDadoDeSistemaTravada,
        "Dado de sistema só tem editáveis o nome, a descrição, o componente de exibição e a proteção de dados (classificação, finalidade e hipótese legal). "
        + "Código, domínio, cardinalidade, origem, fonte e formato dos valores, valores de domínio, regras padrão, ponto de resolução, "
        + "escopo e ativação continuam travados, porque o sistema calcula ou lê a definição.");

    /// <summary>
    /// A recusa que a alteração merece antes de tocar na proteção — o token fora do vocabulário, ou a
    /// definição travada —, ou <see langword="null"/> quando só a proteção muda.
    /// </summary>
    internal static Result? Recusa(DefinicaoDoDado definicao, EixosDaDefinicao atuais)
    {
        List<FieldError> foraDoVocabulario = [.. ForaDoVocabulario(definicao)];
        if (foraDoVocabulario.Count > 0)
        {
            return Result.ValidationFailure(foraDoVocabulario);
        }

        return TocaNaDefinicao(definicao, atuais) ? Result.Failure(RecusaDaDefinicao) : null;
    }

    // O token que o vocabulário não conhece é erro de vocabulário no campo, e não troca de definição travada.
    private static IEnumerable<FieldError> ForaDoVocabulario(DefinicaoDoDado definicao) => Presentes(
        ForaDoVocabularioFechado(definicao.Dominio, "dominio", DadoCandidatoErrorCodes.DominioInvalido, "Domínio do dado fora do vocabulário fechado."),
        ForaDoVocabularioFechado(definicao.Cardinalidade, "cardinalidade", DadoCandidatoErrorCodes.CardinalidadeInvalida, "Cardinalidade do dado fora do vocabulário fechado."),
        ForaDoVocabularioFechado(definicao.FonteValores, "fonteValores", DadoCandidatoErrorCodes.FonteValoresInvalida, "Fonte dos valores do dado fora do vocabulário fechado."),
        ForaDoVocabularioFechado(definicao.Formato, "formato", DadoCandidatoErrorCodes.FormatoInvalido, "Formato do dado fora do vocabulário fechado."),
        ForaDoVocabularioFechado(definicao.Escopo, "escopo", DadoCandidatoErrorCodes.EscopoInvalido, "Escopo do dado fora do vocabulário fechado."));

    private static FieldError? ForaDoVocabularioFechado<T>(CodigoInformado<T> informado, string campo, string codigo, string mensagem)
        where T : struct, Enum =>
        informado.Desconhecido ? new FieldError(campo, new DomainError(codigo, mensagem)) : null;

    private static bool TocaNaDefinicao(DefinicaoDoDado definicao, EixosDaDefinicao atuais) =>
        Difere(definicao.Dominio, atuais.Dominio)
        || Difere(definicao.Cardinalidade, atuais.Cardinalidade)
        || Difere(definicao.FonteValores, atuais.FonteValores)
        || Difere(definicao.Formato, atuais.Formato)
        || Difere(definicao.Escopo, atuais.Escopo)
        || (!string.IsNullOrWhiteSpace(definicao.PontoResolucao)
            && !string.Equals(definicao.PontoResolucao.Trim(), atuais.PontoResolucao, StringComparison.Ordinal));

    private static bool Difere<T>(CodigoInformado<T> informado, T? atual)
        where T : struct, Enum =>
        informado.Informado && !Nullable.Equals(informado.Valor, atual);
}
