namespace Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;

using Kernel.Results;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Regras.Formularios;

/// <summary>O instante atual e o fuso institucional, juntos, como o envio das respostas os usa.</summary>
public sealed class RelogioDoEnvio(TimeProvider timeProvider, IResolvedorFusoInstitucional resolvedorFuso)
{
    public Result<EnvioDasRespostas> Agora()
    {
        Result<TimeZoneInfo> fuso = resolvedorFuso.Resolver();
        return fuso.IsFailure
            ? Result<EnvioDasRespostas>.Failure(fuso.Error!)
            : Result<EnvioDasRespostas>.Success(new EnvioDasRespostas(timeProvider.GetUtcNow(), fuso.Value!));
    }
}
