namespace Unifesspa.UniPlus.Configuracao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// O resultado das conferências de campo de uma turma: recusas na ordem de número, nome, ano, período, total de vagas e
/// identificador do currículo; o que foi aceito; e, quando nada foi recusado, os campos completos.
/// </summary>
internal sealed record ConferenciaDosCamposDaTurmaDeIngresso(
    IReadOnlyList<FieldError> Recusas,
    AceitosDaTurmaDeIngresso Aceitos,
    CamposDaTurmaDeIngresso? Campos);
