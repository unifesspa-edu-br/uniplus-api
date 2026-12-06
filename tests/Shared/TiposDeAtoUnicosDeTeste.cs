namespace Unifesspa.UniPlus.Testes.Compartilhado;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Os tipos de ato únicos por objeto que o catálogo de teste declara, para os gates de publicação.</summary>
internal static class TiposDeAtoUnicosDeTeste
{
    /// <summary>Catálogo sem tipo único: o cronograma do teste não ocupa nenhuma vaga de linhagem.</summary>
    public static TiposDeAtoUnicosPorObjeto Nenhum { get; } =
        TiposDeAtoUnicosPorObjeto.ParaChecklist(new Dictionary<string, string>(StringComparer.Ordinal), []);
    public static TiposDeAtoUnicosPorObjeto Do(ProcessoSeletivo processo)
    {
        IGrouping<string, DeclaracaoDeAto>[] declaracoes = TiposDeAtoDoCronograma.DeclaracoesDeAtos(processo.Declaracao())
            .GroupBy(static item => item.AtoCodigo, StringComparer.Ordinal).ToArray();
        Dictionary<string, ClassificacaoDoTipoDeAto> classificacoes = declaracoes.ToDictionary(static grupo => grupo.Key,
            static grupo => new ClassificacaoDoTipoDeAto(grupo.Any(static item => item.Papel is not null), false), StringComparer.Ordinal);
        Dictionary<string, string> nomes = declaracoes.ToDictionary(static grupo => grupo.Key, static grupo => $"Nome de {grupo.Key}", StringComparer.Ordinal);
        return TiposDeAtoUnicosPorObjeto.ParaChecklist(new Dictionary<string, string>(), [], classificacoes, nomes);
    }
}
