namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed record ModalidadeNaOferta(int Oferta, int Posicao, ModalidadeSelecionada Modalidade)
{
    internal string Campo => $"{LeituraDasDistribuicoesDeVagas.Lista}[{Oferta}].modalidadeIds[{Posicao}]";
}
