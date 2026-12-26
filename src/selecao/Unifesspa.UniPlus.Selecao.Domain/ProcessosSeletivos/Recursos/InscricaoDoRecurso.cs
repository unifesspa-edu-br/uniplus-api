namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

/// <summary>A inscrição de quem recorre.</summary>
/// <param name="Id">O identificador da inscrição.</param>
/// <param name="Numero">O número da inscrição, que o código de verificação do recurso cobre.</param>
/// <param name="ComprovanteId">O último comprovante no momento da apresentação, que guarda os dados da inscrição (UNI-REQ-0132).</param>
public sealed record InscricaoDoRecurso(Guid Id, string Numero, Guid ComprovanteId);
