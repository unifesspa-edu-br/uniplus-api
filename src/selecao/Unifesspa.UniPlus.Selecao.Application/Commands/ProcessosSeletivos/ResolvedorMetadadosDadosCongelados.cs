namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Abstractions;

using Domain.Entities;

using Kernel.Results;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Referencias;

/// <summary>
/// Resolve o metadado congelável (congelamento dos parâmetros na publicação, UNI-REQ-0019) de cada dado do candidato citado em
/// alguma <see cref="CondicaoGatilho"/> de alguma <see cref="DocumentoExigido"/> viva do
/// processo — mapeando <see cref="DadoCandidatoView"/> (Configuração) para
/// <see cref="MetadadoDadoCongelado"/> (Application.Abstractions), nunca reaproveitando
/// <see cref="Regras.ValueObjects.DescritorDadoCandidato"/> (VO mínimo do validador de
/// predicado, propósito distinto: validação de forma, não congelamento de evidência).
/// </summary>
/// <remarks>
/// Espelha <see cref="ConferenciaDeConformidadeLegal"/>/<see cref="ConferenciaDoTipoDeAto"/>
/// em estilo: helper estático compartilhado pelos dois handlers que congelam
/// (<c>Publicar</c> e <c>Retificar</c>) — os dois precisam do
/// mesmo metadado congelado, pela mesma razão (qualquer um deles pode congelar uma versão
/// com gatilho de documento vivo). Não faz I/O próprio: recebe o catálogo já lido pelo
/// handler (uma leitura só por congelamento, compartilhada com a conferência de
/// coletabilidade e o resolvedor de valores selecionáveis) — duas leituras abririam janela para
/// a conferência aprovar sobre um catálogo e este resolvedor congelar sobre outro.
/// </remarks>
internal static class ResolvedorMetadadosDadosCongelados
{
    private static readonly IReadOnlySet<string> NenhumDadoExcluido = new HashSet<string>(StringComparer.Ordinal);

    internal static IReadOnlySet<string> Ausentes(ProcessoSeletivo processo, IReadOnlyDictionary<string, DadoCandidatoView> catalogo) =>
        processo.DocumentosExigidos.SelectMany(static documento => documento.Condicoes)
            .Select(static condicao => condicao.Dado).Where(dado => !catalogo.ContainsKey(dado)).ToHashSet(StringComparer.Ordinal);

    /// <summary>
    /// <see langword="null"/> quando o processo não tem nenhuma condição de gatilho. Quando
    /// existe ao menos uma, todo código referenciado tem de resolver contra
    /// <paramref name="catalogo"/>: o vocabulário de dados é fechado e append-only (ADR-0111),
    /// então um código que não resolve é defesa em profundidade — nunca deveria acontecer, mas
    /// aborta o congelamento com um erro nomeado por dado ausente, na ordem das condições, em vez
    /// de deixar o canonicalizador congelar um metadado incompleto em silêncio.
    /// </summary>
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

        IReadOnlyList<string> codigos = [.. processo.DocumentosExigidos
            .SelectMany(static d => d.Condicoes)
            .Select(static c => c.Dado)
            .Where(c => !dadosExcluidos.Contains(c))
            .Distinct(StringComparer.Ordinal)];

        return codigos.Count == 0
            ? Result<IReadOnlyDictionary<string, MetadadoDadoCongelado>?>.Success(null)
            : ResolverOsCitados(processo, catalogo, codigos);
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
            $"O dado '{codigo}', citado numa condição de gatilho de documento exigido, não foi encontrado " +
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
