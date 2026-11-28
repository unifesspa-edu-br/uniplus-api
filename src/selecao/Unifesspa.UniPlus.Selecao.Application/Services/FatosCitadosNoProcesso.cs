namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.HomologacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Os dados que as condições do processo citam em todo lugar onde a leitura do processo mostra um operador: a exibição das
/// páginas, as regras dos campos, dos grupos e dos termos, a derivação, os documentos exigidos, a aplicabilidade das
/// modalidades, o enquadramento da homologação e o critério de desempate sobre um dado.
/// </summary>
internal static class FatosCitadosNoProcesso
{
    public static IReadOnlyCollection<string> De(ProcessoSeletivo processo)
    {
        ArgumentNullException.ThrowIfNull(processo);

        return
        [
            .. CitadosNoFormulario(processo)
                .Concat(CitadosNaExigencia(processo))
                .Concat(CitadosNaClassificacao(processo))
                .Distinct(StringComparer.Ordinal),
        ];
    }

    private static IEnumerable<string> CitadosNoFormulario(ProcessoSeletivo processo) =>
        processo.Formularios.SelectMany(static f => f.Paginas).SelectMany(static p => p.Exibicao?.FatosCitados ?? [])
            .Concat(processo.FatosColetados.SelectMany(static f => f.Condicoes).Select(static c => c.Fato))
            .Concat(processo.GruposColetados.SelectMany(static g => g.Condicoes).Select(static c => c.Fato))
            .Concat(processo.TermosExigidos.SelectMany(static t => t.Condicoes).Select(static c => c.Fato))
            .Concat(processo.RegrasDerivacao.SelectMany(static d => d.Regras).SelectMany(static r => r.Condicoes).Select(static c => c.Fato));

    private static IEnumerable<string> CitadosNaExigencia(ProcessoSeletivo processo) =>
        processo.DocumentosExigidos
            .Concat(processo.RegrasDeComprovacao.SelectMany(static r => r.EnumerarRegraEItens()).Select(static r => r.DocumentoExigido).OfType<DocumentoExigido>())
            .SelectMany(static d => d.Condicoes)
            .Select(static c => c.Fato);

    private static IEnumerable<string> CitadosNaClassificacao(ProcessoSeletivo processo) =>
        processo.DistribuicaoVagas.SelectMany(static d => d.Modalidades).SelectMany(static m => m.RegraDeAplicabilidade.FatosCitados)
            .Concat(CitadosNaHomologacao(processo))
            .Concat(processo.CriteriosDesempate.Select(static c => c.Parametros).OfType<ParametrosDesempatePredicadoFato>().Select(static p => p.Condicao.Fato));

    private static IEnumerable<string> CitadosNaHomologacao(ProcessoSeletivo processo) =>
        processo.CronogramaFases
            .Select(static f => f.RegraDeHomologacao)
            .OfType<RegraDeHomologacaoDasInscricoes>()
            .SelectMany(static r => r.Alternativas)
            .SelectMany(static a => a.Condicoes)
            .SelectMany(static c => c.Enquadramento?.FatosCitados ?? []);
}
