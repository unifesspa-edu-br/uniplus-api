namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed record ModalidadeNaOferta(int Oferta, int Posicao, ModalidadeSelecionada Modalidade)
{
    // A origem preserva a ordem enviada; na gravação a própria lista é o documento.
    internal static IEnumerable<ModalidadeNaOferta> Ocorrencias(IEnumerable<ConfiguracaoDistribuicaoVagas> distribuicao, OrigemNoDocumento? origem = null) =>
        NaOrdemDoDocumento(distribuicao.SelectMany(static (oferta, indice) => oferta.Modalidades.Select(
            (modalidade, posicao) => new ModalidadeNaOferta(indice, posicao, modalidade))), origem);

    internal static IEnumerable<ModalidadeNaOferta> PrimeirasPorCodigo(IEnumerable<ModalidadeNaOferta> ocorrencias) =>
        ocorrencias.DistinctBy(static ocorrencia => ocorrencia.Modalidade.Codigo, StringComparer.Ordinal);

    internal static IOrderedEnumerable<ModalidadeNaOferta> NaOrdemDoDocumento(IEnumerable<ModalidadeNaOferta> ocorrencias, OrigemNoDocumento? origem) =>
        ocorrencias.OrderBy(ocorrencia => (origem ?? OrigemNoDocumento.Identidade).PosicaoDeOrigem(LeituraDasDistribuicoesDeVagas.Lista, ocorrencia.Oferta))
            .ThenBy(ocorrencia => ocorrencia.PosicaoNoDocumento(origem));

    internal int PosicaoNoDocumento(OrigemNoDocumento? origem) =>
        (origem ?? OrigemNoDocumento.Identidade).PosicaoDeOrigem($"{LeituraDasDistribuicoesDeVagas.Lista}[{Oferta}].modalidades", Posicao);

    internal FieldError Recusar(string codigo, string mensagem) => new(Campo, new DomainError(codigo, mensagem));

    internal string Campo => $"{LeituraDasDistribuicoesDeVagas.Lista}[{Oferta}].modalidadeIds[{Posicao}]";
}
