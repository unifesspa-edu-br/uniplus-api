namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A repetição de uma exigência por um grupo repetível, vista pela conferência: o caminho da exigência, o grupo, o formulário que
/// entrega a exigência e a fase dela, nulos quando não se sabem (UNI-REQ-0069, UNI-REQ-0146).
/// </summary>
public sealed record RepeticaoDaExigencia(string Caminho, string Grupo, CodigoDoFormulario? Formulario, Guid? FaseId)
{
    /// <summary>
    /// As repetições da configuração: uma por regra de comprovação que declara o grupo, no caminho da regra no documento, na posição
    /// canônica que o ponteiro converte para a enviada; a regra que não repete fica de fora. A regra que a leitura retirou entra só
    /// com o grupo que declara, na posição enviada, para a recusa do grupo sair junto com a do documento.
    /// </summary>
    public static IReadOnlyList<RepeticaoDaExigencia> DaConfiguracao(ConfiguracaoDeclarada configuracao)
    {
        ArgumentNullException.ThrowIfNull(configuracao);

        RepeticaoDaExigencia[] adotadas = [.. CaminhosDasExigencias.RegrasDaConfiguracao(configuracao)
            .Where(static item => item.Regra.GrupoDoFormularioParaRepeticao is not null)
            .Select(static item => DaRegra(item.Regra, item.Caminho))];
        IReadOnlyList<RegraDeComprovacaoEnviada> enviadas = configuracao.Origem.RegrasEnviadasQueDeclaramGrupo;
        return enviadas.Count == 0 ? adotadas : NaOrdemEnviada(adotadas, enviadas, configuracao.Origem);
    }

    // A regra retirada pela leitura entra só com o grupo: os campos dele dependem dos documentos da regra.
    private static RepeticaoDaExigencia[] NaOrdemEnviada(
        RepeticaoDaExigencia[] adotadas, IReadOnlyList<RegraDeComprovacaoEnviada> enviadas, OrigemNoDocumento origem)
    {
        Dictionary<string, RepeticaoDaExigencia> porPonteiro = adotadas.ToDictionary(r => PonteiroNoDocumento.Converter(r.Caminho, origem)!, StringComparer.Ordinal);
        return [.. enviadas.Select(enviada =>
        {
            string ponteiro = PonteiroNoDocumento.Converter(enviada.Caminho, OrigemNoDocumento.Identidade)!;
            return porPonteiro.GetValueOrDefault(ponteiro) ?? new(ponteiro, enviada.GrupoDeclarado!, null, null);
        })];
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
