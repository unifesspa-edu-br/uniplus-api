namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Fatos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

/// <summary>
/// No processo com inscrição pelo sistema, a regra de aplicabilidade de cada modalidade ofertada cita só
/// dados conhecidos ao fim da fase que coleta inscrição, coletados pelo formulário da inscrição ou derivados
/// dele (UNI-REQ-0076, UNI-REQ-0075). O dado que só fica conhecido depois, como o grupo da convocação, é
/// recusado; a recusa aponta a ocorrência da modalidade na oferta pela posição no documento, leva o dado só na origem e não repete
/// nenhum dos dois no texto. O processo de
/// resultado importado e o processo sem vagas por modalidade não são conferidos.
/// </summary>
public static class RegrasDasModalidadesNaInscricao
{
    public static IReadOnlyList<FieldError> Conferir(
        ProcessoDosFormularios processo, ConhecimentoDosFatos conhecimento, IReadOnlyList<RegraDaModalidadeOfertada> modalidades)
    {
        ArgumentNullException.ThrowIfNull(processo);
        ArgumentNullException.ThrowIfNull(conhecimento);
        ArgumentNullException.ThrowIfNull(modalidades);

        return processo.InscricaoPeloSistema && FimDaInscricao(conhecimento) is { } ponto
            ? [.. NaOrdemDoDocumento(conhecimento, modalidades).SelectMany(modalidade => RecusasDaModalidade(conhecimento, modalidade, ponto))]
            : [];
    }

    // A oferta se percorre na ordem em que o documento a trouxe; dentro dela, as modalidades seguem a posição que cada uma tem.
    private static IOrderedEnumerable<RegraDaModalidadeOfertada> NaOrdemDoDocumento(
        ConhecimentoDosFatos conhecimento, IReadOnlyList<RegraDaModalidadeOfertada> modalidades) =>
        modalidades
            .OrderBy(modalidade => conhecimento.Origem.PosicaoDeOrigem(LeituraDasDistribuicoesDeVagas.Lista, modalidade.PosicaoDaOferta))
            .ThenBy(static modalidade => modalidade.PosicaoNaOferta);

    /// <summary>O ponto ao fim da inscrição: a última fase que coleta inscrição, sem formulário, que alcança os obrigatórios dela.</summary>
    private static PontoDeUso? FimDaInscricao(ConhecimentoDosFatos conhecimento) =>
        conhecimento.Cronograma
            .Where(static fase => fase.ColetaInscricao)
            .OrderByDescending(static fase => fase.Ordem)
            .FirstOrDefault() is { } faseDaInscricao
            ? new PontoDeUso(faseDaInscricao, null)
            : null;

    private static IEnumerable<FieldError> RecusasDaModalidade(ConhecimentoDosFatos conhecimento, RegraDaModalidadeOfertada modalidade, PontoDeUso ponto) =>
        modalidade.DadosCitados
            .Distinct(StringComparer.Ordinal)
            .Where(dado => conhecimento.NoPonto(dado, ponto) != ConhecimentoDoFatoNoPonto.Conhecido || !VemDaInscricao(conhecimento, dado, []))
            .Select(dado => new FieldError(
                modalidade.Campo,
                new DomainError(
                    ProcessoSeletivoErrorCodes.RegraDeModalidadeCitaFatoNaoColetado,
                    "A regra da modalidade cita fato que não é conhecido ao fim da fase que coleta inscrição."),
                Origem: dado));

    /// <summary>O fato é coletado por formulário obrigatório de fase que coleta inscrição, ou é derivado só de fatos assim.</summary>
    private static bool VemDaInscricao(ConhecimentoDosFatos conhecimento, string fato, HashSet<string> emAvaliacao)
    {
        if (conhecimento.Coletas.Any(coleta => ColetadoNaInscricao(conhecimento, coleta, fato)))
        {
            return true;
        }

        if (!conhecimento.Catalogo.DependenciasDosDerivados.TryGetValue(fato, out IReadOnlyCollection<string>? dependencias) || !emAvaliacao.Add(fato))
        {
            return false;
        }

        bool todasDaInscricao = dependencias.All(dependencia => VemDaInscricao(conhecimento, dependencia, emAvaliacao));
        emAvaliacao.Remove(fato);
        return todasDaInscricao;
    }

    private static bool ColetadoNaInscricao(ConhecimentoDosFatos conhecimento, ColetaDoFormulario coleta, string fato) =>
        coleta.Formulario.Obrigatorio
        && coleta.Produz(fato)
        && conhecimento.Cronograma.Any(fase => fase.Id == coleta.Formulario.FaseId && fase.ColetaInscricao);
}
