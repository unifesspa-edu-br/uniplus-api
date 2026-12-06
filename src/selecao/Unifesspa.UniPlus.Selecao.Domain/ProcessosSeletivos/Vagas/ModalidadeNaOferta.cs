namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed record ModalidadeNaOferta(int Oferta, int Posicao, ModalidadeSelecionada Modalidade)
{
    // A origem preserva a ordem enviada; na gravação a própria lista é o documento.
    internal static IEnumerable<ModalidadeNaOferta> Ocorrencias(IEnumerable<ConfiguracaoDistribuicaoVagas> distribuicao, OrigemNoDocumento? origem = null) =>
        distribuicao.SelectMany(static (oferta, indice) => oferta.Modalidades.Select(
            (modalidade, posicao) => new ModalidadeNaOferta(indice, posicao, modalidade)))
            .OrderBy(ocorrencia => (origem ?? OrigemNoDocumento.Identidade).PosicaoDeOrigem(LeituraDasDistribuicoesDeVagas.Lista, ocorrencia.Oferta))
            .ThenBy(ocorrencia => ocorrencia.PosicaoNoDocumento(origem));

    internal int PosicaoNoDocumento(OrigemNoDocumento? origem) =>
        (origem ?? OrigemNoDocumento.Identidade).PosicaoDeOrigem($"{LeituraDasDistribuicoesDeVagas.Lista}[{Oferta}].modalidades", Posicao);

    internal string Campo => $"{LeituraDasDistribuicoesDeVagas.Lista}[{Oferta}].modalidadeIds[{Posicao}]";
}
