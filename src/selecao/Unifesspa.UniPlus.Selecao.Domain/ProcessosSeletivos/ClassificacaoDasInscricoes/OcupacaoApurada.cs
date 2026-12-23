namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.OcupacaoDasVagas;

/// <summary>A ocupação de uma oferta numa forma só, tenha ela chegado ao fim ou parado num empate.</summary>
internal sealed record OcupacaoApurada(
    IReadOnlyList<VagaPreenchida> Preenchidas,
    IReadOnlyDictionary<string, int> SemCandidato,
    VagasEmDisputa? Disputa,
    IReadOnlyDictionary<string, int> NaoCalculadas)
{
    /// <exception cref="InvalidOperationException">A versão publicada não declara o que a ocupação precisa.</exception>
    internal static OcupacaoApurada De(ResultadoDaOcupacao resultado) => resultado switch
    {
        OcupacaoConcluida concluida => new(concluida.Preenchidas, concluida.SemCandidato, null, new Dictionary<string, int>()),
        OcupacaoInterrompidaPorEmpate parada => new(parada.Preenchidas, parada.SemCandidato, parada.Disputa, parada.NaoCalculadas),
        OcupacaoImpedidaPelaVersao impedida => throw new InvalidOperationException($"A versão publicada não permite ocupar as vagas: {impedida.Falta}."),
        _ => throw new InvalidOperationException("A ocupação das vagas devolveu um resultado desconhecido."),
    };

    /// <summary>Junta a ocupação das vagas que sobraram desta, na mesma contagem da ordem de preenchimento.</summary>
    internal OcupacaoApurada SeguidaDe(OcupacaoApurada daSobra) => daSobra with
    {
        Preenchidas = [.. Preenchidas, .. daSobra.Preenchidas.Select(vaga => vaga with { OrdemDePreenchimento = Preenchidas.Count + vaga.OrdemDePreenchimento })],
    };

    /// <summary>A mesma ocupação, em que a vaga sem candidato ainda pode ser ocupada e por isso não está calculada.</summary>
    internal OcupacaoApurada ComASobraNaoCalculada() => this with
    {
        SemCandidato = new Dictionary<string, int>(),
        NaoCalculadas = SemCandidato.Concat(NaoCalculadas).ToDictionary(StringComparer.Ordinal),
    };
}
