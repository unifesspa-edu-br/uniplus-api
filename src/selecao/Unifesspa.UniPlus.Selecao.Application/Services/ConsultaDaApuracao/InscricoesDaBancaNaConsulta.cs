namespace Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDaApuracao;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class InscricoesDaBancaNaConsulta(InscricoesDaApuracao inscricoes)
{
    // A banca vê somente inscrições do seu alcance; o recorte cabe à decisão da banca.
    internal Task<Result<IReadOnlyList<ResumoDaInscricaoDoProcesso>>> ListarAsync(Guid processoId, CancellationToken cancellationToken) =>
        inscricoes.SelecionarAsync(processoId, null, cancellationToken);
}
