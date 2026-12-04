namespace Unifesspa.UniPlus.Portal.Infrastructure.Origens;

using Unifesspa.UniPlus.Kernel.Domain.DivulgacaoProvisoria;
using Unifesspa.UniPlus.Portal.Application.Certames.Origens;

internal sealed class RegistroDeAtosComEditalProvisorio(IRegistroDeAtosDoCertame origem) : IRegistroDeAtosDoCertame
{
    public Task<LeituraDosAtos> LerAtosAsync(Guid processoSeletivoId, CancellationToken cancellationToken)
    {
        ProcessoDivulgadoProvisoriamente? processo = ProcessosDivulgadosProvisoriamente.PorProcessoSeletivoId(processoSeletivoId);
        if (processo is null)
        {
            return origem.LerAtosAsync(processoSeletivoId, cancellationToken);
        }

        AtoDaOrigem ato = new(processo.AtoDoEditalId, ProcessosDivulgadosProvisoriamente.TipoDoAtoCodigo,
            ProcessosDivulgadosProvisoriamente.TipoDoAtoNome, processo.AnoDoEdital, processo.NumeroDoEdital,
            processo.DataDoEdital, true, null);
        return Task.FromResult(new LeituraDosAtos([ato], null));
    }
}
