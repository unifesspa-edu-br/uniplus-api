namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A pessoa candidata não envia de novo o documento que o sistema já tem. O aviso sai só onde o vínculo de envio
/// seria aceito pela conferência dele, para pedir apenas o que o administrador consegue fazer.
/// </summary>
internal static class AvisosDoEnvioUnico
{
    /// <summary>
    /// Um aviso por exigência que repete o envio; quando o vínculo serve nos dois sentidos, avisa a declarada depois.
    /// A origem sugerida nunca é uma que também recebe aviso: seguir as duas sugestões formaria um vínculo em cadeia.
    /// </summary>
    internal static IReadOnlyList<AvisoConformidade> Da(ConfiguracaoDeclarada configuracao, CronogramaDoProcesso cronograma)
    {
        if (!LidasPorInteiro(configuracao))
        {
            return [];
        }

        DocumentoExigido[] exigencias = [.. CitacaoDaExigencia.Lidas(configuracao)];
        (DocumentoExigido Dependente, DocumentoExigido[] Origens)[] repetidas = [.. exigencias
            .Where(dependente => PodePassarAUsarOutroArquivo(cronograma, dependente, exigencias))
            .Select(dependente => (Dependente: dependente, Origens: OrigensPara(configuracao, cronograma, dependente, exigencias)))
            .Where(static par => par.Origens.Length > 0)];
        HashSet<Guid> avisadas = [.. repetidas.Select(static par => par.Dependente.Id)];
        return [.. repetidas.SelectMany(par => par.Origens.Where(origem => !avisadas.Contains(origem.Id)).Take(1)
            .Select(origem => Aviso(configuracao, par.Dependente, origem)))];
    }

    private static bool LidasPorInteiro(ConfiguracaoDeclarada configuracao) =>
        PartesRecusadasDasExigencias.RegrasLidasPorInteiro(configuracao)
        && !configuracao.Origem.TemParteRecusadaEm(PartesRecusadasDasExigencias.ListaDasExigencias)
        && !configuracao.Origem.LeituraDeixouExigenciaDeFora;

    // A que já usa outro arquivo, ou cujo arquivo outra usa, formaria uma cadeia; sem a fase lida, não se sabe se é da inscrição.
    private static bool PodePassarAUsarOutroArquivo(CronogramaDoProcesso cronograma, DocumentoExigido exigencia, DocumentoExigido[] exigencias) =>
        exigencia.ExigenciaDeEnvioChave is null && !cronograma.FaseSemJulgar(exigencia.ExigidoNaFaseId)
        && !exigencias.Any(outra => outra.ExigenciaDeEnvioChave == exigencia.Chave);

    private static DocumentoExigido[] OrigensPara(
        ConfiguracaoDeclarada configuracao, CronogramaDoProcesso cronograma, DocumentoExigido dependente, DocumentoExigido[] exigencias)
    {
        int posicao = Array.IndexOf(exigencias, dependente);
        return [.. exigencias.Where((origem, indice) => origem.Id != dependente.Id && SeriaAceito(configuracao, dependente, origem)
            && (indice < posicao || !PodePassarAUsarOutroArquivo(cronograma, origem, exigencias) || !SeriaAceito(configuracao, origem, dependente)))];
    }

    private static bool SeriaAceito(ConfiguracaoDeclarada configuracao, DocumentoExigido dependente, DocumentoExigido origem)
    {
        VinculoDeEnvio vinculo = VinculoDeEnvio.Suposto(
            dependente, origem, [.. configuracao.Exigencias.RegrasDeComprovacao], configuracao.Cronograma.CronogramaFases);
        return ConferenciaDaExigenciaDeEnvio.Recusas.All(recusa => recusa(vinculo) is null);
    }

    private static AvisoConformidade Aviso(ConfiguracaoDeclarada configuracao, DocumentoExigido dependente, DocumentoExigido origem)
    {
        string recebe = CitacaoDaExigencia.No(configuracao, origem);
        string repete = CitacaoDaExigencia.No(configuracao, dependente);
        return new(CodigosDeAvisoDeConformidade.ExigenciaDoMesmoTipoSemEnvioUnico, DimensaoConformidade.ExigenciasDocumentais,
            $"As exigências {recebe} e {repete} pedem o mesmo tipo de documento, e a pessoa pode ter de enviá-lo duas vezes. "
            + $"Se for o mesmo documento, indique na exigência {repete} que ela usa o arquivo enviado em {recebe}.");
    }
}
