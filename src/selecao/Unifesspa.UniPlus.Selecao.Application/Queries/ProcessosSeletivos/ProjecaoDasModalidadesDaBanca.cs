namespace Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Os códigos das modalidades da convocação que a banca declara, em ordem; ausentes quando a banca não declara o filtro, e vazios quando declara nenhuma.</summary>
internal static class ProjecaoDasModalidadesDaBanca
{
    internal static IReadOnlyList<string>? Codigos(bool declarado, IEnumerable<ModalidadeDaConvocacaoCopiada> modalidades) =>
        declarado ? [.. modalidades.Select(static modalidade => modalidade.Codigo).Order(StringComparer.Ordinal)] : null;
}
