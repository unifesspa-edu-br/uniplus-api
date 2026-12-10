namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Abstractions;

using Domain.Entities;

using Kernel.Results;

using Services;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Referencias;

/// <summary>
/// Resolve no catálogo os metadados dos dados citados em gatilhos de documentos e dos demais dados citados que não são coletados.
/// O catálogo recebido é compartilhado pelas conferências da publicação e da retificação.
/// Recebe o catálogo já lido: uma segunda leitura deixaria a conferência aprovar um catálogo e o congelamento gravar outro.
/// O dado citado não coletado é congelado para a leitura do processo publicado não consultar o catálogo vivo.
/// </summary>
internal static class ResolvedorMetadadosDadosCongelados
{
    private static readonly IReadOnlySet<string> NenhumDadoExcluido = new HashSet<string>(StringComparer.Ordinal);

    internal static IReadOnlySet<string> Ausentes(ProcessoSeletivo processo, IReadOnlyDictionary<string, DadoCandidatoView> catalogo) =>
        Codigos(processo).Where(dado => !catalogo.ContainsKey(dado)).ToHashSet(StringComparer.Ordinal);

    /// <summary>Resolve os dados citados, recusando cada código ausente do catálogo.</summary>
    public static Result<IReadOnlyDictionary<string, MetadadoDadoCongelado>?> Resolver(
        ProcessoSeletivo processo,
        IReadOnlyDictionary<string, DadoCandidatoView> catalogo) =>
        Resolver(processo, catalogo, NenhumDadoExcluido);

    /// <summary>
    /// Resolve o metadado dos dados citados, menos os dos dados excluídos (os que o catálogo deixou de aceitar, recusados
    /// pela conferência de coletabilidade): o dado excluído que o catálogo não tem não repete a causa nem interrompe a
    /// resolução dos demais.
    /// </summary>
    internal static Result<IReadOnlyDictionary<string, MetadadoDadoCongelado>?> Resolver(
        ProcessoSeletivo processo,
        IReadOnlyDictionary<string, DadoCandidatoView> catalogo,
        IReadOnlySet<string> dadosExcluidos)
    {
        ArgumentNullException.ThrowIfNull(processo);
        ArgumentNullException.ThrowIfNull(catalogo);
        ArgumentNullException.ThrowIfNull(dadosExcluidos);

        IReadOnlyList<string> codigos = [.. Codigos(processo).Where(c => !dadosExcluidos.Contains(c))];

        return codigos.Count == 0
            ? Result<IReadOnlyDictionary<string, MetadadoDadoCongelado>?>.Success(null)
            : ResolverOsCitados(processo, catalogo, codigos);
    }

    private static IReadOnlyList<string> Codigos(ProcessoSeletivo processo)
    {
        IEnumerable<string> coletados = processo.DadosColetados.Select(static d => d.DadoCodigo)
            .Concat(processo.GruposColetados.SelectMany(static g => g.Subitens).Select(static d => d.DadoCodigo));
        return [.. processo.DocumentosExigidos.SelectMany(static d => d.Condicoes).Select(static c => c.Dado)
            .Concat(DadosCitadosNoProcesso.De(processo).Except(coletados, StringComparer.Ordinal))
            .Distinct(StringComparer.Ordinal)];
    }

    private static Result<IReadOnlyDictionary<string, MetadadoDadoCongelado>?> ResolverOsCitados(
        ProcessoSeletivo processo, IReadOnlyDictionary<string, DadoCandidatoView> catalogo, IReadOnlyList<string> codigos)
    {
        IReadOnlyList<FieldError> ausentes = [.. codigos.Where(codigo => !catalogo.ContainsKey(codigo)).Select(static codigo => new FieldError(null, DadoNaoEncontrado(codigo)))];

        return ausentes.Count > 0
            ? Result<IReadOnlyDictionary<string, MetadadoDadoCongelado>?>.ValidationFailure(ausentes)
            : Result<IReadOnlyDictionary<string, MetadadoDadoCongelado>?>.Success(MetadadosDosDados(processo, catalogo, codigos));
    }

    private static Dictionary<string, MetadadoDadoCongelado> MetadadosDosDados(
        ProcessoSeletivo processo, IReadOnlyDictionary<string, DadoCandidatoView> catalogo, IReadOnlyList<string> codigos)
    {
        IReadOnlySet<(string Dado, string Valor)> valoresCitados = ReferenciasVivas.Vinculos(processo.Declaracao()).Valores;

        return codigos.ToDictionary(
            static codigo => codigo,
            codigo => Metadado(catalogo[codigo], VocabularioDeDados.ValoresVigentes(catalogo[codigo], valoresCitados)),
            StringComparer.Ordinal);
    }

    private static DomainError DadoNaoEncontrado(string codigo) =>
        new(
            "ProcessoSeletivo.DadoCongeladoNaoEncontrado",
            $"O dado '{codigo}', citado numa condição do processo, não foi encontrado " +
            "no catálogo de dados do candidato — o congelamento não persiste um metadado incompleto.");

    private static MetadadoDadoCongelado Metadado(DadoCandidatoView dado, IReadOnlyList<DadoValorDominioViewItem> vigentes) =>
        new(
            dado.Codigo,
            dado.DominioValor,
            dado.OrigemValor,
            dado.CardinalidadeValor,
            dado.PontoResolucao,
            dado.Binding,
            vigentes.Count > 0 ? [.. vigentes.Select(static v => v.Codigo)] : dado.ValoresDominio,
            vigentes.Count > 0
                ? [.. vigentes.Select(static v => new ValorDominioDeclaradoCongelado(v.Codigo, v.Descricao, v.Ordem))]
                : null);
}
