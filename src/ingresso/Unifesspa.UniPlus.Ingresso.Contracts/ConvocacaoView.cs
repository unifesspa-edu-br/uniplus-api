namespace Unifesspa.UniPlus.Ingresso.Contracts;

/// <summary>Uma convocação e o que a chamada dela define.</summary>
public sealed record ConvocacaoView(
    Guid Id,
    Guid ChamadaId,
    Guid InscricaoId,
    int NumeroDaChamada,
    Guid ProcessoSeletivoId,
    string FaseChave,
    Guid VersaoConfiguracaoId,
    PeriodoDeEnvioView PeriodoDeEnvio,
    GrupoDeVagasDeOrigemView GrupoDeVagasDeOrigem);
