namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;

/// <summary>A vaga que a pessoa ocupou, com o código e o nome de cada modalidade.</summary>
/// <param name="ModalidadeDaVaga">A modalidade a que a vaga pertence no quadro de vagas.</param>
/// <param name="ModalidadeUtilizada">A modalidade pela qual a pessoa ocupou a vaga.</param>
public sealed record VagaNoDocumento(string ModalidadeDaVaga, string ModalidadeUtilizada);
