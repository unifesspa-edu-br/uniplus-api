namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Uma exigência que usa o arquivo enviado em outra, vista pela conferência: o caminho dela, a exigência indicada, quando existe, e como
/// as duas são cobradas. A cobrança é nula quando a leitura recusou alguma regra de comprovação, porque ela não se sabe.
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
        return DaLista(documentos, caminhos, regrasLidas, configuracao.Cronograma.CronogramaFases, existenciaConferivel);
    }

    internal static IReadOnlyList<VinculoDeEnvio> DaLista(
        IReadOnlyList<DocumentoExigido> documentos, IReadOnlyList<string> caminhos, IReadOnlyList<RegraDeComprovacao>? regras,
        IReadOnlyList<FaseCronograma> fases, bool existenciaConferivel = true)
    {
        CaminhosDasExigencias.ExigirUmParaCada(caminhos, documentos.Count, nameof(caminhos));

        return [.. documentos.Zip(caminhos)
            .Where(static item => item.First.ExigenciaDeEnvioChave is not null)
            .Select(item => De(item.First, item.Second, Indicacao(item.First, documentos), regras, fases) with { ExistenciaConferivel = existenciaConferivel })];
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
        IReadOnlyList<RegraDeComprovacao>? regras, IReadOnlyList<FaseCronograma> fases)
    {
        return new(
            dependente, caminho, indicada, ExistenciaConferivel: true,
            regras is null ? null : CobrancaDaExigencia.De(dependente.Id, regras),
            regras is null || indicada is null ? null : CobrancaDaExigencia.De(indicada.Id, regras),
            fases.Any(dependente.ExigidoNaFaseDeInscricao));
    }
}
