namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.OcupacaoDasVagas;

/// <summary>Ocupa cada vaga só com quem concorre na modalidade dela: a que fica sem candidato não passa a outra modalidade.</summary>
internal static class OcupacaoNaPropriaModalidade
{
    internal static ResultadoDaOcupacao Ocupar(IReadOnlyList<ModalidadeAOcupar> modalidades, PessoasDaOferta pessoas) =>
        RemanejamentoNaHora.Ocupar([.. modalidades.Select(static modalidade => modalidade with { Destinos = [] })], pessoas);
}
