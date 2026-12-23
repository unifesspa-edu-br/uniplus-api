namespace Unifesspa.UniPlus.Selecao.Application.Abstractions;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Lê o que o cálculo ligado a um resultado publicado diz de uma inscrição.</summary>
public interface IResultadoDaPessoaNaClassificacao
{
    /// <summary>
    /// O resultado da inscrição no cálculo ligado ao último ato da cadeia de correção; nulo quando o ato não tem cálculo ligado.
    /// A inscrição que ficou fora do cálculo ligado não é nula: é a situação de quem não participou.
    /// </summary>
    Task<ResultadoDaPessoaNaClassificacao?> ObterAsync(
        Guid processoSeletivoId, Guid ultimoAtoDaCadeiaId, Guid inscricaoId, CancellationToken cancellationToken);
}

/// <summary>O resultado de uma inscrição num cálculo da classificação. A vaga vem preenchida quando a situação é classificada.</summary>
public sealed record ResultadoDaPessoaNaClassificacao(
    SituacaoNaClassificacao Situacao, VagaNaClassificacao? Vaga, ParecerDaPessoaNaClassificacao? Parecer);

/// <summary>A vaga que o cálculo atribuiu à inscrição, pela versão da configuração que ele usou.</summary>
public sealed record VagaNaClassificacao(Guid VersaoConfiguracaoId, Guid OfertaCursoOrigemId, string ModalidadeCodigo);

/// <summary>O parecer que o cálculo guarda da inscrição, pela versão da configuração que ele usou.</summary>
public sealed record ParecerDaPessoaNaClassificacao(
    Guid VersaoConfiguracaoId, Guid BancaId, Guid MotivoId, IReadOnlyList<string> ItensDescumpridos, TextoSensivelCifrado? TextoComplementar);
