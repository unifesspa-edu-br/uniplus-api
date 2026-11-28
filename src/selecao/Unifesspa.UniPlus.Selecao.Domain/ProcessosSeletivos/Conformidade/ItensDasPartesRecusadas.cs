namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Um item pendente para cada parte do documento que a leitura recusou, na ordem em que o documento as traz. O código leva o
/// ponteiro da parte, porque várias partes recusadas podem dividir o mesmo código de erro. A mensagem é a da própria causa.
/// No processo gravado nada foi recusado e a lista é vazia.
/// </summary>
internal static class ItensDasPartesRecusadas
{
    internal static IReadOnlyList<ItemConformidade> Itens(ConfiguracaoDeclarada configuracao)
    {
        ArgumentNullException.ThrowIfNull(configuracao);

        return
        [
            .. configuracao.Origem.PartesRecusadas.Select(static parte => new ItemConformidade(
                $"{parte.Causa.Error.Code}:{parte.Causa.Field}",
                DimensaoConformidade.DoBlocoDoDocumento(parte.Causa.Field),
                parte.Causa.Error.Message,
                Ok: false)),
        ];
    }
}
