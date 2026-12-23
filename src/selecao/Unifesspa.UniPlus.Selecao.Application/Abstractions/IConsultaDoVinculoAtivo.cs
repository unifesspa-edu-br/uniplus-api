namespace Unifesspa.UniPlus.Selecao.Application.Abstractions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

/// <summary>
/// Consulta, no sistema acadêmico, quem tem vínculo ativo de graduação na universidade. Só consulta e devolve: nada é
/// gravado.
/// </summary>
public interface IConsultaDoVinculoAtivo
{
    /// <summary>Quantos CPFs cabem numa consulta.</summary>
    const int MaximoDeCpfs = 500;

    /// <summary>
    /// Consulta o grupo inteiro de uma vez. Qualquer falha deixa o grupo inteiro sem resposta, com o motivo: nunca se
    /// devolve resposta de parte das pessoas nem se supõe a falta de vínculo.
    /// </summary>
    /// <exception cref="ArgumentException">Nenhum CPF, ou mais de <see cref="MaximoDeCpfs"/>.</exception>
    /// <exception cref="OperationCanceledException">Quem chamou cancelou a consulta.</exception>
    Task<ResultadoDaConsultaDoVinculo> ConsultarAsync(IReadOnlyCollection<Cpf> cpfs, CancellationToken cancellationToken);
}
