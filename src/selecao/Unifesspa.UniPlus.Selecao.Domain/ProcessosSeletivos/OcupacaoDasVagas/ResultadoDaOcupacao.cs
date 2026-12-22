namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.OcupacaoDasVagas;

/// <summary>O resultado da ocupação das vagas de uma oferta.</summary>
public abstract record ResultadoDaOcupacao;

/// <summary>Todas as vagas da oferta foram calculadas.</summary>
/// <param name="SemCandidato">Por modalidade da oferta, as vagas que ninguém ocupou, depois de tentados todos os destinos.</param>
public sealed record OcupacaoConcluida(
    IReadOnlyList<VagaPreenchida> Preenchidas,
    IReadOnlyDictionary<string, int> SemCandidato) : ResultadoDaOcupacao;

/// <summary>
/// O cálculo parou porque há mais pessoas empatadas, sem critério que as separe, do que vagas. Ninguém é escolhido entre elas.
/// </summary>
/// <param name="Preenchidas">As vagas preenchidas antes da disputa. São definitivas, porque não dependem dela.</param>
/// <param name="SemCandidato">As vagas sem candidato das modalidades já concluídas.</param>
/// <param name="NaoCalculadas">
/// As vagas das modalidades seguintes. Não foram calculadas porque quem ficar sem a vaga disputada ainda concorre a elas.
/// </param>
public sealed record OcupacaoInterrompidaPorEmpate(
    IReadOnlyList<VagaPreenchida> Preenchidas,
    IReadOnlyDictionary<string, int> SemCandidato,
    VagasEmDisputa Disputa,
    IReadOnlyDictionary<string, int> NaoCalculadas) : ResultadoDaOcupacao;

/// <summary>A versão publicada não declara o que a ocupação precisa.</summary>
public sealed record OcupacaoImpedidaPelaVersao(FaltaNaVersaoPublicada Falta) : ResultadoDaOcupacao;
