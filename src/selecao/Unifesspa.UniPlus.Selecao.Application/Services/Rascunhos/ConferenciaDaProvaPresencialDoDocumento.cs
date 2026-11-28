namespace Unifesspa.UniPlus.Selecao.Application.Services.Rascunhos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ProvaPresencial;

/// <summary>
/// A prova presencial que a leitura do documento entregou, conferida no Geo, uma só vez por salvamento. O Geo só é consultado quando
/// a leitura aceitou a declaração: a declaração recusada na forma não tem município confiável para consultar, e a lista acima do
/// limite é recusada na leitura, sem nenhuma consulta.
/// </summary>
public sealed class ConferenciaDaProvaPresencialDoDocumento(ConferenciaDosMunicipiosNoGeo municipios)
{
    public async Task<ProvaPresencialConferida> ConferirAsync(ProvaPresencialLida lida, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(lida);

        Result<MunicipiosConferidosNoGeo> noGeo = await municipios.ConferirAsync(lida.Declaracao, cancellationToken).ConfigureAwait(false);

        return new ProvaPresencialConferida(lida, noGeo);
    }
}
