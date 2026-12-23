namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Entities;

using ProcessosSeletivos.Ordenacao;

/// <summary>
/// Regras da configuração publicada de uma versão, usadas na avaliação da inscrição.
/// A pré-visualização também usa este tipo para avaliar a configuração viva do processo.
/// </summary>
public sealed record RegrasDeComprovacaoDaVersao
{
    private RegrasDeComprovacaoDaVersao(IReadOnlyList<RegraDeComprovacao> regrasSemGrupo)
    {
        RegrasSemGrupo = [.. OrdemDaConfiguracao.RegrasDeComprovacao(regrasSemGrupo)];
    }

    /// <summary>Regras sem grupo que as contenha.</summary>
    public IReadOnlyList<RegraDeComprovacao> RegrasSemGrupo { get; }

    /// <summary>Todas as exigências destas regras, com as dos grupos.</summary>
    internal IReadOnlyList<DocumentoExigido> Exigencias() =>
        [.. RegrasSemGrupo.SelectMany(static regra => regra.EnumerarRegraEItens()).Select(static n => n.DocumentoExigido).OfType<DocumentoExigido>()];

    /// <summary>As regras sem grupo que atendem à condição; cada grupo entra ou sai com todos os itens.</summary>
    internal RegrasDeComprovacaoDaVersao Somente(Func<RegraDeComprovacao, bool> condicao) => new([.. RegrasSemGrupo.Where(condicao)]);

    /// <summary>
    /// Constrói, a partir da configuração reidratada da versão publicada, as regras sem grupo que as contenha; a que está num grupo
    /// entra por ele.
    /// </summary>
    public static RegrasDeComprovacaoDaVersao DaConfiguracaoPublicada(IReadOnlyList<RegraDeComprovacao> regras)
    {
        ArgumentNullException.ThrowIfNull(regras);
        return new RegrasDeComprovacaoDaVersao([.. regras.Where(static regra => regra.RegraQueContemId is null)]);
    }

    /// <summary>
    /// As regras da configuração viva do processo — o rascunho —, para a
    /// pré-visualização: mostra o que a configuração em edição exigiria, não o que foi publicado.
    /// </summary>
    public static RegrasDeComprovacaoDaVersao DaConfiguracaoViva(ProcessoSeletivo processo)
    {
        ArgumentNullException.ThrowIfNull(processo);
        return new RegrasDeComprovacaoDaVersao([.. processo.RegrasDeComprovacaoSemGrupo]);
    }
}
