namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A repetição de uma exigência por um grupo repetível, vista pela conferência: o caminho da exigência, o grupo, o formulário que
/// entrega a exigência e a fase dela, nulos quando não se sabem (UNI-REQ-0069, UNI-REQ-0146).
/// </summary>
public sealed record RepeticaoDaExigencia(string Caminho, string Grupo, CodigoDoFormulario? Formulario, Guid? FaseId)
{
    /// <summary>
    /// As repetições da configuração: uma por regra de comprovação que declara o grupo, no caminho da regra no documento, na posição
    /// canônica que o ponteiro converte para a enviada; a regra que não repete fica de fora.
    /// </summary>
    public static IReadOnlyList<RepeticaoDaExigencia> DaConfiguracao(ConfiguracaoDeclarada configuracao)
    {
        ArgumentNullException.ThrowIfNull(configuracao);

        RegraDeComprovacao[] raizes = [.. configuracao.Exigencias.RegrasDeComprovacao.Where(static regra => regra.RegraQueContemId is null)];
        IReadOnlyList<string> caminhosDasRaizes = CaminhosDasExigencias.NaLista(PartesRecusadasDasExigencias.ListaDasRegras, raizes.Length);

        return DasRegras([.. raizes.SelectMany(static raiz => raiz.EnumerarRegraEItens())], CaminhosDasExigencias.DasRegras(raizes, caminhosDasRaizes));
    }

    /// <summary>As repetições das regras de comprovação recebidas, cada uma no caminho dela; a regra que não repete fica de fora.</summary>
    public static IReadOnlyList<RepeticaoDaExigencia> DasRegras(IReadOnlyList<RegraDeComprovacao> regras, IReadOnlyList<string> caminhos)
    {
        ArgumentNullException.ThrowIfNull(regras);
        ArgumentNullException.ThrowIfNull(caminhos);

        return
        [
            .. regras
                .Select((regra, posicao) => (regra, posicao))
                .Where(static item => item.regra.GrupoDoFormularioParaRepeticao is not null)
                .Select(item => DaRegra(item.regra, caminhos[item.posicao])),
        ];
    }

    private static RepeticaoDaExigencia DaRegra(RegraDeComprovacao regra, string caminho) =>
        new(
            caminho,
            regra.GrupoDoFormularioParaRepeticao!,
            regra.TentarFormularioComum(out CodigoDoFormulario? formulario) ? formulario : null,
            regra.FaseComum());
}
