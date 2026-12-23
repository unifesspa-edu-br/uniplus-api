namespace Unifesspa.UniPlus.Selecao.Infrastructure.ApiAcademica;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;

/// <summary>
/// Quantos CPFs uma consulta aceita. Vale também com a consulta desligada, para o erro de quem chama aparecer em qualquer
/// ambiente.
/// </summary>
internal static class QuantidadeDeCpfs
{
    /// <exception cref="ArgumentException">Nenhum CPF, ou mais do que cabe numa consulta.</exception>
    public static void Conferir(IReadOnlyCollection<Cpf> cpfs)
    {
        ArgumentNullException.ThrowIfNull(cpfs);

        if (cpfs.Count is 0 or > IConsultaDoVinculoAtivo.MaximoDeCpfs)
        {
            throw new ArgumentException($"Informe de 1 a {IConsultaDoVinculoAtivo.MaximoDeCpfs} CPFs.", nameof(cpfs));
        }
    }
}
