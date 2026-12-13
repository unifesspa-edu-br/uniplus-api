namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Características do tipo de etapa copiadas do cadastro.
/// A conferência do caráter da etapa não é a conferência do procedimento do recurso.
/// </summary>
public sealed record CaracteristicasDoTipoDeEtapa(
    bool AdmitePontuacao,
    bool AdmiteEliminacao,
    bool NotaDeOrigemNoEnem,
    bool ExigeCorrecaoIndependente,
    bool AdmiteConferencia);
