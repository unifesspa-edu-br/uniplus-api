namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

/// <summary>Lê fatos sobre os atos das bancas, sem tomar decisões e sem dados pessoais.</summary>
public interface IAtosPraticadosPelasBancas
{
    Task<AtosDasBancas> LerAsync(Guid processoId, IReadOnlyCollection<Guid> bancas, CancellationToken cancellationToken);
}
