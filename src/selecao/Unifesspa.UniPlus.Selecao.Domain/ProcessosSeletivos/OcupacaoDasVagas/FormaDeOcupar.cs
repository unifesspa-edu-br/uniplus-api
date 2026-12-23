namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.OcupacaoDasVagas;

/// <summary>Como uma regra do momento do remanejamento ocupa as vagas da oferta.</summary>
/// <param name="Ocupar">Oferece as vagas às pessoas de uma opção de curso.</param>
/// <param name="RemanejaASobraNoFim">Se a vaga que ninguém ocupou nas duas opções, em todos os cursos, ainda é remanejada.</param>
internal sealed record FormaDeOcupar(
    Func<IReadOnlyList<ModalidadeAOcupar>, PessoasDaOferta, ResultadoDaOcupacao> Ocupar, bool RemanejaASobraNoFim);
