namespace Unifesspa.UniPlus.Selecao.Application.Abstractions;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Lê o que o cálculo ligado a um resultado publicado diz de uma inscrição.</summary>
public interface IResultadoDaPessoaNaClassificacao
{
    /// <summary>
    /// O resultado da inscrição no cálculo ligado ao último ato da cadeia de correção; nulo quando o ato não tem cálculo ligado.
    /// A inscrição que ficou fora do cálculo ligado não é nula: vem sem curso algum e sem parecer.
    /// </summary>
    Task<ResultadoDaPessoaNaClassificacao?> ObterAsync(
        Guid processoSeletivoId, Guid ultimoAtoDaCadeiaId, Guid inscricaoId, CancellationToken cancellationToken);
}

/// <summary>O resultado de uma inscrição num cálculo da classificação. Sem curso algum, a inscrição não participou dele.</summary>
/// <param name="VersaoConfiguracaoId">A versão da configuração que o cálculo usou.</param>
/// <param name="Cursos">Como a inscrição ficou em cada curso escolhido.</param>
/// <param name="Parecer">O parecer sobre a inscrição, quando há.</param>
/// <param name="Sentido">O sentido registrado no cálculo, nulo quando a inscrição não participou.</param>
public sealed record ResultadoDaPessoaNaClassificacao(
    Guid VersaoConfiguracaoId, IReadOnlyList<ResultadoDaPessoaNoCurso> Cursos, ParecerDaPessoaNaClassificacao? Parecer,
    SentidoDoMotivo? Sentido);

/// <summary>Como a inscrição ficou num curso escolhido. A modalidade da vaga vem preenchida quando a situação é classificada.</summary>
public sealed record ResultadoDaPessoaNoCurso(
    int NumeroDaOpcao, Guid OfertaCursoOrigemId, SituacaoNoCurso Situacao, string? ModalidadeDaVagaCodigo);

/// <summary>O parecer que o cálculo guarda da inscrição, pela versão da configuração que ele usou.</summary>
public sealed record ParecerDaPessoaNaClassificacao(
    Guid VersaoConfiguracaoId, Guid BancaId, Guid MotivoId, IReadOnlyList<string> ItensDescumpridos, TextoSensivelCifrado? TextoComplementar);
