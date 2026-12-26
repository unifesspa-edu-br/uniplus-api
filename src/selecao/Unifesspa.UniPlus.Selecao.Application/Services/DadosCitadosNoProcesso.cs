namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.HomologacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Referencias;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Os dados que as condições do processo citam em todo lugar onde a leitura do processo mostra um operador: a exibição das
/// páginas, as regras dos campos, dos grupos e dos termos, as derivações efetivas, os documentos exigidos, a aplicabilidade das
/// modalidades, o enquadramento da homologação e o critério de desempate sobre um dado.
/// </summary>
internal static class DadosCitadosNoProcesso
{
    public static IReadOnlyCollection<string> De(ProcessoSeletivo processo)
    {
        ArgumentNullException.ThrowIfNull(processo);

        return
        [
            .. CitadosNoFormulario(processo)
                .Concat(CitadosNaExigencia(processo))
                .Concat(CitadosNasBancas(processo))
                .Concat(processo.Etapas.SelectMany(static etapa => etapa.CondicaoDoPublico?.DadosCitados ?? []))
                .Concat(CitadosNaClassificacao(processo))
                .Distinct(StringComparer.Ordinal),
        ];
    }

    private static IEnumerable<string> CitadosNoFormulario(ProcessoSeletivo processo) =>
        processo.Formularios.SelectMany(static f => f.Paginas).SelectMany(static p => p.Exibicao?.DadosCitados ?? [])
            .Concat(processo.DadosColetados.SelectMany(static f => f.Condicoes).Select(static c => c.Dado))
            .Concat(processo.GruposColetados.SelectMany(static g => g.Condicoes).Select(static c => c.Dado))
            .Concat(processo.TermosExigidos.SelectMany(static t => t.Condicoes).Select(static c => c.Dado))
            .Concat(processo.Declaracao().DerivacoesEfetivas().SelectMany(static d => d.Regras).SelectMany(static r => r.Condicoes).Select(static c => c.Dado));

    private static IEnumerable<string> CitadosNaExigencia(ProcessoSeletivo processo) =>
        processo.DocumentosExigidos
            .Concat(processo.RegrasDeComprovacao.SelectMany(static r => r.EnumerarRegraEItens()).Select(static r => r.DocumentoExigido).OfType<DocumentoExigido>())
            .SelectMany(static d => d.Condicoes)
            .Select(static c => c.Dado);

    private static IEnumerable<string> CitadosNasBancas(ProcessoSeletivo processo) =>
        ReferenciasVivas.CondicoesDasBancas(processo.Declaracao()).Select(static condicao => condicao.Dado);

    private static IEnumerable<string> CitadosNaClassificacao(ProcessoSeletivo processo) =>
        processo.DistribuicaoVagas.SelectMany(static d => d.Modalidades).SelectMany(static m => m.RegraDeAplicabilidade.DadosCitados)
            .Concat(CitadosNaHomologacao(processo))
            .Concat(processo.CriteriosDesempate.Select(static c => c.Parametros).OfType<ParametrosDesempatePredicadoDado>().Select(static p => p.Condicao.Dado));

    private static IEnumerable<string> CitadosNaHomologacao(ProcessoSeletivo processo) =>
        processo.CronogramaFases
            .Select(static f => f.RegraDeHomologacao)
            .OfType<RegraDeHomologacaoDasInscricoes>()
            .SelectMany(static r => r.Alternativas)
            .SelectMany(static a => a.Condicoes)
            .SelectMany(static c => c.Enquadramento?.DadosCitados ?? []);
}
