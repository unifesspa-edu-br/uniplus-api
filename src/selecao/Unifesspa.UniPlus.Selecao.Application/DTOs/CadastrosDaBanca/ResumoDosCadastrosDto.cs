namespace Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;

/// <summary>O que a tela da banca precisa antes de listar os cadastros, sem depender de filtro nem de página.</summary>
/// <param name="MinhasEmAnalise">Quantos cadastros em análise estão com quem consulta.</param>
/// <param name="PodeConduzir">Se quem consulta conduz o trabalho da banca.</param>
/// <param name="Modalidades">As modalidades dos cadastros que a banca recebeu.</param>
/// <param name="Chamadas">As chamadas dos cadastros que a banca recebeu.</param>
public sealed record ResumoDosCadastrosDto(int MinhasEmAnalise, bool PodeConduzir,
    IReadOnlyList<ModalidadeDoCadastroDto> Modalidades, IReadOnlyList<ChamadaNoResumoDto> Chamadas);

/// <param name="Id">O identificador da chamada.</param>
/// <param name="Numero">O número da chamada no processo, a partir de 1. A lista vem em ordem de número.</param>
/// <param name="PermiteAssumir">Se quem avalia pode assumir os cadastros disponíveis da chamada, o que só ocorre depois do período de envio dela; o limite por pessoa não entra nesta resposta.</param>
/// <param name="Limite">Quantos cadastros em análise cada pessoa pode ter; nulo quando a banca não limita.</param>
/// <param name="AnaliseComecaEm">
/// O primeiro dia em que a banca analisa os cadastros da chamada, o seguinte ao fim do período de envio dela e dos formulários
/// dela; continua informado depois que chega. Nulo na banca de pré-análise, que não espera o fim do período, e na que não analisa cadastros na
/// versão da chamada.
/// </param>
public sealed record ChamadaNoResumoDto(Guid Id, int Numero, bool PermiteAssumir, int? Limite, DateOnly? AnaliseComecaEm);

/// <summary>Uma pessoa em exercício na banca, que pode receber cadastros.</summary>
/// <param name="DesignacaoId">A designação da pessoa na banca.</param>
/// <param name="Nome">O nome informado pela unidade; nulo quando ela não o informou.</param>
/// <param name="EmAnalise">Quantos cadastros em análise estão com ela.</param>
public sealed record DesignacaoEmExercicioDto(Guid DesignacaoId, string? Nome, int EmAnalise);
