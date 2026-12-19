namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;

/// <summary>Confere as linhas declaradas contra o remanejamento publicado.</summary>
public static class ConferenciaDoRemanejamentoPublicado
{
    private const string Campo = "preenchimentoDasVagas.quadroDeRemanejamento";
    private const string Mensagem = "O remanejamento publicado não muda: a linha mantém os destinos antigos, na mesma ordem, seguidos do destino final.";

    public static IReadOnlyList<FieldError> Conferir(ConfiguracaoCascataRemanejamento? ordemAntigaPublicada, PreenchimentoDeclarado documento)
    {
        ArgumentNullException.ThrowIfNull(documento);
        if (ordemAntigaPublicada is null || documento.Linhas is not { Count: > 0 }) return [];
        IReadOnlyList<LinhaAceita> linhas = PreenchimentoDasVagas.ConferirForma(documento).Itens.Linhas;
        ILookup<string, DestinoRemanejamento> origens = ordemAntigaPublicada.Destinos.ToLookup(destino => destino.ModalidadeOrigemCodigo, StringComparer.Ordinal);
        return [.. Divergencias(linhas, origens, ordemAntigaPublicada.FallbackCodigo), .. Ausencias(linhas, origens)];
    }

    private static IEnumerable<FieldError> Divergencias(IReadOnlyList<LinhaAceita> linhas, ILookup<string, DestinoRemanejamento> origens, string final) =>
        linhas.Where(linha => linha.Completa && origens.Contains(linha.Codigo) && !Igual(linha, origens[linha.Codigo], final))
            .OrderBy(linha => linha.Indice).Select(linha => Recusa($"{Campo}[{linha.Indice}].destinos"));

    private static bool Igual(LinhaAceita linha, IEnumerable<DestinoRemanejamento> destinos, string final) =>
        linha.Destinos.Select(destino => destino.Codigo).SequenceEqual(
            destinos.OrderBy(destino => destino.Ordem).Select(destino => destino.ModalidadeDestinoCodigo).Append(final), StringComparer.Ordinal);

    private static IEnumerable<FieldError> Ausencias(IReadOnlyList<LinhaAceita> linhas, ILookup<string, DestinoRemanejamento> origens) =>
        origens.Select(origem => origem.Key).Where(origem => !linhas.Any(linha => linha.Codigo == origem))
            .OrderBy(origem => origem, StringComparer.Ordinal).Select(_ => Recusa(Campo));

    private static FieldError Recusa(string campo) => new(campo, new DomainError(RetificacaoErrorCodes.RemanejamentoPublicadoAlterado, Mensagem));
}
