namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Características do tipo de etapa copiadas do cadastro.</summary>
public sealed record CaracteristicasDoTipoDeEtapa(
    bool AdmitePontuacao,
    bool AdmiteEliminacao,
    bool NotaDeOrigemNoEnem,
    bool ExigeCorrecaoIndependente,
    bool AdmiteConferencia);
