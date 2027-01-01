namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Uma exigência que usa o arquivo enviado em outra, vista pela conferência: o caminho dela, a exigência indicada, quando existe, e como
/// as duas são cobradas. A cobrança é nula quando não se sabe: a leitura recusou alguma regra de comprovação, ou a regra do documento
/// foi cortada por um documento recusado da mesma regra — alguma regra enviada a cita e nenhuma adotada o cita.
/// </summary>
internal sealed record VinculoDeEnvio(
    DocumentoExigido Dependente, string Caminho, DocumentoExigido? Indicada, bool ExistenciaConferivel,
    CobrancaDaExigencia? CobrancaDaDependente, CobrancaDaExigencia? CobrancaDaIndicada, bool NaInscricao)
{
    internal string ChaveDaDependente => Dependente.Chave.Valor;

    internal string ChaveIndicada => Indicada is { } indicada ? indicada.Chave.Valor : Dependente.ExigenciaDeEnvioChave!.Value.Valor;

    /// <summary>A exigência que recebe o arquivo; nula quando a indicada não existe ou é a própria dependente.</summary>
    internal DocumentoExigido? Origem => Indicada is { } origem && origem.Id != Dependente.Id ? origem : null;

    /// <summary>Os vínculos da configuração, cada dependente no caminho dela no documento.</summary>
    internal static IReadOnlyList<VinculoDeEnvio> DaConfiguracao(ConfiguracaoDeclarada configuracao) =>
        DaLista(
            configuracao,
            [.. configuracao.Exigencias.DocumentosExigidos],
            CaminhosDasExigencias.NaLista("exigencias", configuracao.Exigencias.DocumentosExigidos.Count),
            [.. configuracao.Exigencias.RegrasDeComprovacao]);

    /// <summary>Os vínculos da lista de exigências, na ordem dela, com os <paramref name="caminhos"/> na mesma ordem.</summary>
    internal static IReadOnlyList<VinculoDeEnvio> DaLista(
        ConfiguracaoDeclarada configuracao, IReadOnlyList<DocumentoExigido> documentos, IReadOnlyList<string> caminhos,
        IReadOnlyList<RegraDeComprovacao> regras)
    {
        bool existenciaConferivel = !configuracao.Origem.TemParteRecusadaEm(PartesRecusadasDasExigencias.ListaDasExigencias)
            && !configuracao.Origem.LeituraDeixouExigenciaDeFora;
        IReadOnlyList<RegraDeComprovacao>? regrasLidas = PartesRecusadasDasExigencias.RegrasLidasPorInteiro(configuracao) ? regras : null;
        return DaLista(documentos, caminhos, regrasLidas, configuracao.Cronograma.CronogramaFases, existenciaConferivel, configuracao.Origem);
    }

    internal static IReadOnlyList<VinculoDeEnvio> DaLista(
        IReadOnlyList<DocumentoExigido> documentos, IReadOnlyList<string> caminhos, IReadOnlyList<RegraDeComprovacao>? regras,
        IReadOnlyList<FaseCronograma> fases, bool existenciaConferivel = true, OrigemNoDocumento? origem = null)
    {
        CaminhosDasExigencias.ExigirUmParaCada(caminhos, documentos.Count, nameof(caminhos));

        return [.. documentos.Zip(caminhos)
            .Where(static item => item.First.ExigenciaDeEnvioChave is not null)
            .Select(item => De(item.First, item.Second, Indicacao(item.First, documentos), regras, fases, origem) with { ExistenciaConferivel = existenciaConferivel })];
    }

    /// <summary>
    /// O vínculo que existiria se <paramref name="dependente"/> passasse a usar o arquivo de <paramref name="origem"/>,
    /// para perguntar à conferência se ele seria aceito.
    /// </summary>
    internal static VinculoDeEnvio Suposto(
        DocumentoExigido dependente, DocumentoExigido origem, IReadOnlyList<RegraDeComprovacao> regras, IReadOnlyList<FaseCronograma> fases) =>
        De(dependente, string.Empty, origem, regras, fases);

    private static DocumentoExigido? Indicacao(DocumentoExigido dependente, IReadOnlyList<DocumentoExigido> documentos) =>
        documentos.FirstOrDefault(candidata => candidata.Chave == dependente.ExigenciaDeEnvioChave);

    private static VinculoDeEnvio De(
        DocumentoExigido dependente, string caminho, DocumentoExigido? indicada,
        IReadOnlyList<RegraDeComprovacao>? regras, IReadOnlyList<FaseCronograma> fases, OrigemNoDocumento? origem = null)
    {
        return new(
            dependente, caminho, indicada, ExistenciaConferivel: true,
            Cobranca(dependente, regras, origem),
            Cobranca(indicada, regras, origem),
            fases.Any(dependente.ExigidoNaFaseDeInscricao));
    }

    // A regra cortada por documento recusado leva a cobrança embora das regras adotadas; a origem diz se alguma regra enviada a citava.
    private static CobrancaDaExigencia? Cobranca(DocumentoExigido? documento, IReadOnlyList<RegraDeComprovacao>? regras, OrigemNoDocumento? origem)
    {
        if (regras is null || documento is null)
        {
            return null;
        }
        bool cortada = origem is not null && origem.AlgumaRegraEnviadaCita(documento.Chave.Valor)
            && !regras.Any(regra => regra.DocumentoExigidoId == documento.Id);
        return cortada ? null : CobrancaDaExigencia.De(documento.Id, regras);
    }
}
