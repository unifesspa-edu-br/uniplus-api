namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

/// <summary>
/// A regra de aplicabilidade de uma ocorrência de modalidade ofertada no processo, no que a conferência olha: a posição canônica da
/// oferta de vagas, a posição da modalidade dentro dela e os dados que a regra cita (UNI-REQ-0076, UNI-REQ-0075). A mesma modalidade
/// pode estar em várias ofertas, e cada ocorrência é uma regra.
/// </summary>
public sealed record RegraDaModalidadeOfertada(int PosicaoDaOferta, int PosicaoNaOferta, IReadOnlyCollection<string> DadosCitados)
{
    /// <summary>O campo da ocorrência da modalidade na oferta, com a posição canônica de cada item.</summary>
    public string Campo => $"{LeituraDasDistribuicoesDeVagas.Lista}[{PosicaoDaOferta}].modalidadeIds[{PosicaoNaOferta}]";
}
