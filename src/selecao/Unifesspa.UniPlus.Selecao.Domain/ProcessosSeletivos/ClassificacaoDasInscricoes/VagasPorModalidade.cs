namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>Conta, por modalidade da oferta, as vagas preenchidas, sem candidato, em disputa e não calculadas.</summary>
internal static class VagasPorModalidade
{
    /// <returns>Uma contagem por modalidade da oferta, na ordem de ocupação do processo.</returns>
    internal static IReadOnlyList<VagasDaModalidadeNoCalculo> Contar(
        PreenchimentoDasVagas preenchimento, ConfiguracaoDistribuicaoVagas oferta, OcupacaoApurada ocupacao) =>
        [.. preenchimento.OrdemDeOcupacao.Join(oferta.VagasOfertadas,
            static posicao => posicao.ModalidadeCodigo, static vaga => vaga.ModalidadeCodigo,
            (_, vaga) => Contar(vaga, ocupacao), StringComparer.Ordinal)];

    private static VagasDaModalidadeNoCalculo Contar(VagaOfertada vaga, OcupacaoApurada ocupacao)
    {
        string modalidade = vaga.ModalidadeCodigo;
        bool disputada = string.Equals(ocupacao.Disputa?.ModalidadeDaVaga, modalidade, StringComparison.Ordinal);
        return new(
            modalidade,
            vaga.Quantidade,
            ocupacao.Preenchidas.Count(preenchida => string.Equals(preenchida.ModalidadeDaVaga, modalidade, StringComparison.Ordinal)),
            ocupacao.SemCandidato.GetValueOrDefault(modalidade),
            disputada ? ocupacao.Disputa!.Vagas : 0,
            ocupacao.NaoCalculadas.GetValueOrDefault(modalidade),
            disputada ? ocupacao.Disputa!.ModalidadeUtilizada : null);
    }
}
