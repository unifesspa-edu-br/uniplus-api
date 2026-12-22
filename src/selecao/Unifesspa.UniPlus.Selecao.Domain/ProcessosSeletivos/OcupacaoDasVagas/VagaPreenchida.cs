namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.OcupacaoDasVagas;

/// <summary>Uma vaga ocupada por uma pessoa.</summary>
/// <param name="OrdemDePreenchimento">A ordem em que a vaga foi preenchida na oferta, a partir de 1.</param>
/// <param name="ModalidadeDaVaga">A modalidade a que a vaga pertence no quadro de vagas.</param>
/// <param name="ModalidadeUtilizada">A modalidade pela qual a pessoa ocupou a vaga; difere da anterior quando a vaga foi remanejada.</param>
public sealed record VagaPreenchida(int OrdemDePreenchimento, Guid InscricaoId, string ModalidadeDaVaga, string ModalidadeUtilizada);
